/*
 * PicoCalc keyboard / battery / backlight controller (STM32 "south
 * bridge") on I2C1 at address 0x1F, GP6 SDA, GP7 SCL, 10 kHz.
 *
 * At 10 kHz a register read takes about 5 ms, so transactions are queued
 * in the I2C controller's FIFO and completed in the background: the CPU
 * only starts a transfer and later collects the two reply bytes.
 *
 * Protocol: write [reg] (reg|0x80 plus a value for writes), then read
 * two bytes.  Register 0x09 (FIFO) returns [state, key]; state 1 =
 * pressed, 2 = held, 3 = released.  Modifiers arrive as their own
 * key events (0xA1 Alt, 0xA2/0xA3 Shift, 0xA5 Ctrl).
 *
 * SPDX-License-Identifier: MIT
 */
#include "pico/stdlib.h"
#include "hardware/i2c.h"
#include "hardware/gpio.h"
#include "forth.h"
#include "hal.h"
#include "picocalc.h"

#define SB_I2C i2c1
#define SB_SDA 6
#define SB_SCL 7
#define SB_ADDR 0x1F
#define SB_BAUD 10000

#define REG_VER 0x01
#define REG_KEY 0x04
#define REG_BKL 0x05
#define REG_FIF 0x09
#define REG_BK2 0x0A
#define REG_BAT 0x0B
#define REG_OFF 0x0E
#define WRITE 0x80

static enum { SB_IDLE, SB_BUSY } state;
static uint8_t busy_reg;
static uint32_t t_start, t_last_poll, t_last_bat;
static int fails;
static bool present;
static bool ctrl, alt, shl, shr;
static uint32_t down[8];
static int battery = -1;

bool kbd_present(void) { return present; }

bool kbd_any_down(void) {
    for (int i = 0; i < 8; i++)
        if (down[i]) return true;
    return ctrl || alt || shl || shr;
}

static void sb_reset_bus(void) {
    i2c_init(SB_I2C, SB_BAUD);
    i2c_get_hw(SB_I2C)->enable = 0;
    i2c_get_hw(SB_I2C)->tar = SB_ADDR;
    i2c_get_hw(SB_I2C)->enable = 1;
}

void kbd_init(void) {
    gpio_set_function(SB_SDA, GPIO_FUNC_I2C);
    gpio_set_function(SB_SCL, GPIO_FUNC_I2C);
    gpio_pull_up(SB_SDA);
    gpio_pull_up(SB_SCL);
    sb_reset_bus();
    state = SB_IDLE;
    present = true;
    battery = sb_read_reg(REG_BAT);
    if (battery < 0) present = false;
    t_last_bat = time_us_32();
}

static void sb_start(uint8_t reg, bool has_val, uint8_t val) {
    i2c_hw_t *hw = i2c_get_hw(SB_I2C);
    (void)hw->clr_tx_abrt;
    while (hw->rxflr) (void)hw->data_cmd;
    if (has_val) {
        hw->data_cmd = reg;
        hw->data_cmd = val | I2C_IC_DATA_CMD_STOP_BITS;
    } else
        hw->data_cmd = reg | I2C_IC_DATA_CMD_STOP_BITS;
    hw->data_cmd = I2C_IC_DATA_CMD_CMD_BITS;
    hw->data_cmd = I2C_IC_DATA_CMD_CMD_BITS | I2C_IC_DATA_CMD_STOP_BITS;
    busy_reg = reg & 0x7F;
    state = SB_BUSY;
    t_start = time_us_32();
}

/* 0 = still busy, 1 = done (out filled), -1 = failed */
static int sb_check(uint8_t out[2]) {
    i2c_hw_t *hw = i2c_get_hw(SB_I2C);
    if (hw->raw_intr_stat & I2C_IC_RAW_INTR_STAT_TX_ABRT_BITS) {
        (void)hw->clr_tx_abrt;
        state = SB_IDLE;
        return -1;
    }
    if (hw->rxflr >= 2) {
        out[0] = (uint8_t)hw->data_cmd;
        out[1] = (uint8_t)hw->data_cmd;
        state = SB_IDLE;
        return 1;
    }
    if (time_us_32() - t_start > 30000) {
        sb_reset_bus();
        state = SB_IDLE;
        return -1;
    }
    return 0;
}

static void set_down(int code, bool d) {
    if (d)
        down[(code >> 5) & 7] |= 1u << (code & 31);
    else
        down[(code >> 5) & 7] &= ~(1u << (code & 31));
}

/* shifted / unshifted pairs reported by the keyboard firmware */
static const char pairs[][2] = {{'`', '~'}, {'1', '!'}, {'2', '@'}, {'3', '#'}, {'4', '$'}, {'5', '%'},
                                {'6', '^'}, {'7', '&'}, {'8', '*'}, {'9', '('}, {'0', ')'}, {'-', '_'},
                                {'=', '+'}, {'[', '{'}, {']', '}'}, {'\\', '|'}, {';', ':'}, {'\'', '"'},
                                {',', '<'}, {'.', '>'}, {'/', '?'}};

static void release(int code) {
    set_down(code, false);
    if (code >= 'a' && code <= 'z') set_down(code - 32, false);
    if (code >= 'A' && code <= 'Z') set_down(code + 32, false);
    for (unsigned i = 0; i < sizeof pairs / sizeof pairs[0]; i++)
        if (pairs[i][0] == code || pairs[i][1] == code) {
            set_down(pairs[i][0], false);
            set_down(pairs[i][1], false);
        }
}

static void key_event(uint8_t st, uint8_t code) {
    if (st == 0 || code == 0) return;
    bool pressed = (st == 1 || st == 2);
    switch (code) {
    case 0xA5: ctrl = pressed; return;
    case 0xA1: alt = pressed; return;
    case 0xA2: shl = pressed; return;
    case 0xA3: shr = pressed; return;
    case 0xA4: return;
    }
    if (st == 3) {
        release(code);
        return;
    }
    if (st == 1) set_down(code, true);
    int k = code;
    if (k == 0x0A) k = K_ENTER;
    else if (k == 0xB1) k = K_ESC;
    int mods = (ctrl ? KMOD_CTRL : 0) | (alt ? KMOD_ALT : 0) | ((shl || shr) ? KMOD_SHIFT : 0);
    if (ctrl) {
        if ((k >= 'a' && k <= 'z') || (k >= 'A' && k <= 'Z'))
            k &= 0x1F;
        else if (k >= '@' && k <= '_')
            k &= 0x1F;
    }
    if (st == 2 && k >= 0x80 && k != K_LEFT && k != K_RIGHT && k != K_UP && k != K_DOWN && k != K_DELETE &&
        k != K_PGUP && k != K_PGDN)
        return; /* only some keys auto-repeat */
    io_key_push(k | mods);
}

void kbd_service(void) {
    uint8_t r[2];
    if (state == SB_BUSY) {
        int res = sb_check(r);
        if (res == 0) return;
        if (res < 0) {
            if (++fails > 5) present = false;
            return;
        }
        fails = 0;
        present = true;
        if (busy_reg == REG_FIF) {
            key_event(r[0], r[1]);
            if (r[0]) { /* more events may be waiting: read again now */
                sb_start(REG_FIF, false, 0);
                return;
            }
        } else if (busy_reg == REG_BAT)
            battery = r[1];
        t_last_poll = time_us_32();
        return;
    }
    uint32_t now = time_us_32();
    uint32_t interval = present ? 12000 : 500000;
    if (now - t_last_bat > 30000000) {
        t_last_bat = now;
        sb_start(REG_BAT, false, 0);
        return;
    }
    if (now - t_last_poll >= interval) sb_start(REG_FIF, false, 0);
}

/* finish whatever is in flight, processing its result */
static void sb_drain(void) {
    uint8_t r[2];
    while (state == SB_BUSY) {
        int res = sb_check(r);
        if (res == 1) {
            if (busy_reg == REG_FIF)
                key_event(r[0], r[1]);
            else if (busy_reg == REG_BAT)
                battery = r[1];
        }
    }
}

static int sb_blocking(uint8_t reg, bool has_val, uint8_t val) {
    uint8_t r[2];
    int res;
    sb_drain();
    sb_start(reg, has_val, val);
    while ((res = sb_check(r)) == 0) tight_loop_contents();
    t_last_poll = time_us_32();
    return res == 1 ? r[1] : -1;
}

int sb_read_reg(uint8_t reg) { return sb_blocking(reg, false, 0); }
int sb_write_reg(uint8_t reg, uint8_t v) { return sb_blocking(reg | WRITE, true, v); }

/* ---------------- HAL ---------------- */
int hal_battery(void) {
    if (!present) return -1;
    if (battery < 0) battery = sb_read_reg(REG_BAT);
    return battery;
}

int hal_backlight(int level) {
    if (!present) return -1;
    if (level >= 0) return sb_write_reg(REG_BKL, (uint8_t)level);
    return sb_read_reg(REG_BKL);
}

int hal_kbd_backlight(int level) {
    if (!present) return -1;
    if (level >= 0) return sb_write_reg(REG_BK2, (uint8_t)level);
    return sb_read_reg(REG_BK2);
}

bool hal_power_off(int delay_s) {
    if (!present) return false;
    int ok = sb_read_reg(REG_OFF);
    if (ok <= 0) return false; /* firmware without the power-off register */
    sb_write_reg(REG_OFF, (uint8_t)(delay_s < 1 ? 1 : delay_s));
    return true;
}

int hal_bios_version(void) { return present ? sb_read_reg(REG_VER) : -1; }

bool hal_key_down(int code) {
    if (code == K_ENTER) code = 0x0A;
    if (code == K_ESC) code = 0xB1;
    return (down[(code >> 5) & 7] >> (code & 31)) & 1;
}
