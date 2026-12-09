/*
 * PicoCalc keyboard / battery / backlight controller (STM32 "south
 * bridge") on I2C1 at address 0x1F, GP6 SDA, GP7 SCL, 10 kHz.
 *
 * Protocol: write [reg] (reg|0x80 plus a value for writes), then read
 * two bytes.  Register 0x09 (FIFO) returns [state, key]; state 1 =
 * pressed, 2 = held, 3 = released.  Modifiers arrive as their own key
 * events (0xA1 Alt, 0xA2/0xA3 Shift, 0xA5 Ctrl).  Other registers
 * answer [reg, value]; 0x01 answers [0, version] from BIOS 1.6 on and
 * [0, 0] before.
 *
 * The controller needs time between a request and the read of its
 * answer: ClockworkPi's own drivers and PicoMite wait 16 ms, and reading
 * at once can fail or return the previous answer.  At 10 kHz each half
 * takes 2-3 ms more, so transfers run in the background: the CPU starts
 * each step and later collects the reply.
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

#define SB_GAP_US 16000   /* between a request and reading its answer */
#define SB_STEP_US 60000  /* a write or read taking longer than this has failed */

static enum { SB_IDLE, SB_WRITING, SB_GAP, SB_READING } state;
static uint8_t busy_reg;
static uint32_t t_step, t_last_poll, t_last_bat;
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

/* A reset in the middle of a read (REBOOT, BOOTSEL, a crash) can leave the
 * controller holding SDA low, waiting for clock pulses that never came, and
 * then every transfer fails.  Clock its byte out by hand and finish with a
 * STOP before the I2C block takes the pins back.  The pins only ever pull
 * low; letting go of them lets the pull-ups take the line high. */
static void sb_bus_recover(void) {
    gpio_init(SB_SDA);
    gpio_init(SB_SCL);
    gpio_pull_up(SB_SDA);
    gpio_pull_up(SB_SCL);
    sleep_us(20);
    for (int i = 0; i < 9 && !gpio_get(SB_SDA); i++) {
        gpio_set_dir(SB_SCL, GPIO_OUT); /* output level is 0: SCL low */
        sleep_us(50);
        gpio_set_dir(SB_SCL, GPIO_IN); /* SCL released */
        for (int t = 0; t < 100 && !gpio_get(SB_SCL); t++) sleep_us(10); /* clock stretching */
        sleep_us(50);
    }
    gpio_set_dir(SB_SDA, GPIO_OUT); /* SDA low while SCL is high, */
    sleep_us(50);
    gpio_set_dir(SB_SDA, GPIO_IN); /* then high: a STOP */
    sleep_us(50);
}

static void sb_reset_bus(void) {
    if (!gpio_get(SB_SDA) || !gpio_get(SB_SCL)) sb_bus_recover(); /* only if something holds the bus */
    gpio_set_function(SB_SDA, GPIO_FUNC_I2C);
    gpio_set_function(SB_SCL, GPIO_FUNC_I2C);
    i2c_init(SB_I2C, SB_BAUD);
    i2c_get_hw(SB_I2C)->enable = 0;
    i2c_get_hw(SB_I2C)->tar = SB_ADDR;
    i2c_get_hw(SB_I2C)->enable = 1;
}

void kbd_init(void) {
    sb_reset_bus();
    state = SB_IDLE;
    int b = sb_read_reg(REG_BAT);
    present = b >= 0;
    if (present) battery = b;
    t_last_bat = time_us_32();
}

/* The controller may still be starting when CalcForth is: it can be slower
 * to come up than the Pico, and it is not running at all while the Pico is
 * powered from USB with the PicoCalc switched off.  Keep asking for up to
 * ms milliseconds before giving up; kbd_service() goes on asking after
 * that, every half second, and picks the controller up when it answers. */
bool kbd_wait(uint32_t ms) {
    uint64_t end = time_us_64() + (uint64_t)ms * 1000u;
    while (!present && time_us_64() < end) {
        int b = sb_read_reg(REG_BAT);
        if (b >= 0) {
            fails = 0;
            present = true;
            battery = b;
        } else
            sleep_ms(20);
    }
    return present;
}

static void sb_clear(i2c_hw_t *hw) {
    (void)hw->clr_tx_abrt;
    (void)hw->clr_stop_det;
    while (hw->rxflr) (void)hw->data_cmd;
}

/* step 1: send the register (and a value) */
static void sb_start(uint8_t reg, bool has_val, uint8_t val) {
    i2c_hw_t *hw = i2c_get_hw(SB_I2C);
    sb_clear(hw);
    if (has_val) {
        hw->data_cmd = reg;
        hw->data_cmd = val | I2C_IC_DATA_CMD_STOP_BITS;
    } else
        hw->data_cmd = reg | I2C_IC_DATA_CMD_STOP_BITS;
    busy_reg = reg & 0x7F;
    state = SB_WRITING;
    t_step = time_us_32();
}

/* step 3: read the two-byte answer */
static void sb_start_read(void) {
    i2c_hw_t *hw = i2c_get_hw(SB_I2C);
    sb_clear(hw);
    hw->data_cmd = I2C_IC_DATA_CMD_CMD_BITS;
    hw->data_cmd = I2C_IC_DATA_CMD_CMD_BITS | I2C_IC_DATA_CMD_STOP_BITS;
    state = SB_READING;
    t_step = time_us_32();
}

/* move the transfer on: 0 = still busy, 1 = done (out filled), -1 = failed */
static int sb_check(uint8_t out[2]) {
    i2c_hw_t *hw = i2c_get_hw(SB_I2C);
    uint32_t now = time_us_32();
    if (hw->raw_intr_stat & I2C_IC_RAW_INTR_STAT_TX_ABRT_BITS) { /* no acknowledge */
        (void)hw->clr_tx_abrt;
        state = SB_IDLE;
        return -1;
    }
    switch (state) {
    case SB_WRITING:
        if (hw->raw_intr_stat & I2C_IC_RAW_INTR_STAT_STOP_DET_BITS) {
            (void)hw->clr_stop_det;
            state = SB_GAP; /* step 2: let the controller prepare its answer */
            t_step = now;
            return 0;
        }
        break;
    case SB_GAP:
        if (now - t_step >= SB_GAP_US) sb_start_read();
        return 0;
    case SB_READING:
        if (hw->rxflr >= 2) {
            out[0] = (uint8_t)hw->data_cmd;
            out[1] = (uint8_t)hw->data_cmd;
            state = SB_IDLE;
            return 1;
        }
        break;
    default:
        return -1;
    }
    if (now - t_step > SB_STEP_US) {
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

/* the codes the keyboard BIOS sends; anything else is a garbled reply */
static bool known_code(uint8_t c) {
    return c == 0x08 || c == 0x09 || c == 0x0A || (c >= 0x20 && c <= 0x7E) || (c >= 0x81 && c <= 0x89) ||
           c == 0x90 || c == 0x91 || (c >= 0xA1 && c <= 0xA5) || c == 0xB1 || (c >= 0xB4 && c <= 0xB7) ||
           c == 0xC1 || (c >= 0xD0 && c <= 0xD7 && c != 0xD3);
}

/* true for a real key event (more may be waiting) */
static bool key_event(uint8_t st, uint8_t code) {
    if (st < 1 || st > 3 || !known_code(code)) return false;
    bool pressed = (st == 1 || st == 2);
    switch (code) {
    case 0xA5: ctrl = pressed; return true;
    case 0xA1: alt = pressed; return true;
    case 0xA2: shl = pressed; return true;
    case 0xA3: shr = pressed; return true;
    case 0xA4: return true;
    }
    if (st == 3) {
        release(code);
        return true;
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
        return true; /* only some keys auto-repeat */
    io_key_push(k | mods);
    return true;
}

void kbd_service(void) {
    uint8_t r[2];
    if (state != SB_IDLE) {
        int res = sb_check(r);
        if (res == 0) return;
        if (res < 0) {
            if (++fails > 5) present = false;
            t_last_poll = time_us_32(); /* wait the full interval before asking again */
            return;
        }
        fails = 0;
        present = true;
        if (busy_reg == REG_FIF) {
            if (key_event(r[0], r[1])) { /* more events may be waiting: ask again now */
                sb_start(REG_FIF, false, 0);
                return;
            }
        } else if (busy_reg == REG_BAT && r[0] == REG_BAT)
            battery = r[1];
        t_last_poll = time_us_32();
        return;
    }
    uint32_t now = time_us_32();
    uint32_t interval = present ? 10000 : 500000;
    if (present && now - t_last_bat > 30000000) {
        t_last_bat = now;
        sb_start(REG_BAT, false, 0);
        return;
    }
    if (now - t_last_poll >= interval) sb_start(REG_FIF, false, 0);
}

/* finish whatever is in flight, processing its result */
static void sb_drain(void) {
    uint8_t r[2];
    while (state != SB_IDLE) {
        int res = sb_check(r);
        if (res == 1) {
            if (busy_reg == REG_FIF)
                key_event(r[0], r[1]);
            else if (busy_reg == REG_BAT && r[0] == REG_BAT)
                battery = r[1];
        }
    }
}

/* one request and its answer; the reply's first byte is checked when the
 * register echoes it, and a stale or garbled reply is asked for again */
static int sb_blocking(uint8_t reg, bool has_val, uint8_t val) {
    uint8_t r[2];
    int res = -1, got = -1;
    for (int tries = 0; tries < 3; tries++) {
        sb_drain();
        sb_start(reg, has_val, val);
        while ((res = sb_check(r)) == 0) tight_loop_contents();
        t_last_poll = time_us_32();
        if (res < 0) continue;
        fails = 0;
        present = true;
        uint8_t want = (reg & 0x7F) == REG_VER ? 0 : (reg & 0x7F);
        got = r[1];
        if (r[0] == want) return got;
    }
    return got;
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

/* 16 for BIOS 1.6, 17 for 1.7 ...; 0 from BIOS versions before 1.6, which do not say */
int hal_bios_version(void) {
    if (!present) return -1;
    int v = sb_read_reg(REG_VER);
    return v < 0 ? -1 : (v >> 4) * 10 + (v & 15);
}

bool hal_key_down(int code) {
    if (code == K_ENTER) code = 0x0A;
    if (code == K_ESC) code = 0xB1;
    return (down[(code >> 5) & 7] >> (code & 31)) & 1;
}
