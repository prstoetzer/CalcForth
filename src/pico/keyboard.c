/*
 * PicoCalc keyboard / battery / backlight controller: an STM32F103 running
 * ClockworkPi's "BIOS", on I2C1 at address 0x1F, GP6 SDA, GP7 SCL, 10 kHz,
 * with 4.7 kOhm pull-ups on the mainboard.
 *
 * Protocol: write [reg] (reg|0x80 plus a value for writes), then read
 * two bytes.  Register 0x09 (FIFO) returns [state, key]; state 1 =
 * pressed, 2 = held, 3 = released.  Modifiers arrive as their own key
 * events (0xA1 Alt, 0xA2/0xA3 Shift, 0xA5 Ctrl).  Other registers
 * answer [reg, value]; 0x01 answers [0, version] from BIOS 1.6 on and
 * [0, 0] before.  The controller prepares its answer when the request's
 * STOP arrives, and ClockworkPi's own drivers (the SD boot loader,
 * PicoMite) wait 16 ms before reading it; so does CalcForth.
 *
 * The controller's I2C runs on ST's HAL for the STM32F1.  After a bus
 * error -- a START or STOP where the protocol does not allow one, such as a
 * START followed at once by a STOP, or a STOP in the middle of a byte -- the
 * HAL holds its I2C block in reset, and the controller stops answering.
 * BIOS 1.6 and later restart their I2C after 2.5 s without traffic; earlier
 * BIOS versions only when the PicoCalc is switched off.  So CalcForth uses
 * the bus only through the I2C block, a whole transfer at a time, exactly as
 * the SDK's i2c_write/i2c_read do; drives the pins itself only to free a bus
 * that it finds held low; and lets a transfer finish before a reset.
 *
 * Transfers run in the background: the CPU starts each step and later
 * collects the reply, so polling the keyboard costs almost nothing.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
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

#define SB_GAP_US 16000  /* from the end of a request to the read of its answer */
#define SB_XFER_US 40000 /* a request or a read takes 2-4 ms at 10 kHz */

enum { SB_IDLE, SB_WRITING, SB_GAP, SB_READING, SB_ABORTING };
static int state = SB_IDLE;
static uint8_t busy_reg;
static uint32_t t_step, t_last_poll, t_last_bat;
static int fails;
static bool present;
static bool ctrl, alt, shl, shr;
static uint32_t down[8];
static int battery = -1;

/* for .KBD */
enum { P_NONE, P_REFUSED, P_NACKED, P_TIMEOUT, P_BAD, P_HELD };
static struct {
    uint32_t requests, answers, refused, nacked, timeouts, bad, freed;
    uint32_t t_problem;
    int problem;
} ks;

static void problem(int p) {
    ks.problem = p;
    ks.t_problem = time_us_32();
}

bool kbd_present(void) { return present; }

bool kbd_any_down(void) {
    for (int i = 0; i < 8; i++)
        if (down[i]) return true;
    return ctrl || alt || shl || shr;
}

/* The pins to the I2C block, as ClockworkPi's drivers set them up.
 * gpio_set_function also turns on the pads' inputs, which the RP2350 leaves
 * off at reset: until then a pin reads 0 whatever the line is doing. */
static void sb_pins(void) {
    gpio_set_function(SB_SDA, GPIO_FUNC_I2C);
    gpio_set_function(SB_SCL, GPIO_FUNC_I2C);
    gpio_pull_up(SB_SDA);
    gpio_pull_up(SB_SCL);
}

/* Are both lines high?  Asked only while the I2C block is not driving them. */
static bool sb_lines_high(void) {
    for (int i = 0; i < 4; i++) {
        if (gpio_get(SB_SDA) && gpio_get(SB_SCL)) return true;
        busy_wait_us_32(50);
    }
    return false;
}

/* Free a bus that the controller is holding low.  A reset in the middle of
 * a read leaves it part way through sending a byte, holding SDA low for a 0
 * bit.  Nine clock pulses let it finish the byte and see no acknowledge;
 * then a STOP ends the transfer, as the protocol expects at that point.  The
 * STOP is made by pulling SDA low while SCL is low, so no START comes
 * before it.  Done only when a line is found low: on an idle bus it would be
 * the very bus error that silences the controller. */
static void sb_bus_free(void) {
    ks.freed++;
    problem(P_HELD);
    gpio_init(SB_SDA); /* SIO inputs; their output level is 0 */
    gpio_init(SB_SCL);
    gpio_pull_up(SB_SDA);
    gpio_pull_up(SB_SCL);
    busy_wait_us_32(20);
    for (int t = 0; t < 1000 && !gpio_get(SB_SCL); t++) busy_wait_us_32(10); /* clock stretching */
    for (int round = 0; round < 2; round++) {
        for (int i = 0; i < 9; i++) {
            gpio_set_dir(SB_SCL, GPIO_OUT); /* SCL low */
            busy_wait_us_32(50);
            gpio_set_dir(SB_SCL, GPIO_IN); /* SCL released */
            for (int t = 0; t < 100 && !gpio_get(SB_SCL); t++) busy_wait_us_32(10);
            busy_wait_us_32(50);
        }
        if (gpio_get(SB_SDA)) break;
    }
    if (gpio_get(SB_SDA) && gpio_get(SB_SCL)) {
        gpio_set_dir(SB_SCL, GPIO_OUT); /* SCL low, */
        busy_wait_us_32(25);
        gpio_set_dir(SB_SDA, GPIO_OUT); /* SDA low, */
        busy_wait_us_32(25);
        gpio_set_dir(SB_SCL, GPIO_IN); /* SCL high, */
        busy_wait_us_32(50);
        gpio_set_dir(SB_SDA, GPIO_IN); /* SDA high: a STOP */
        busy_wait_us_32(50);
    }
    sb_pins();
}

static void sb_setup(void) {
    i2c_init(SB_I2C, SB_BAUD);
    i2c_get_hw(SB_I2C)->enable = 0;
    i2c_get_hw(SB_I2C)->tar = SB_ADDR;
    i2c_get_hw(SB_I2C)->enable = 1;
}

/* after a transfer that did not end: let go of the bus and start again */
static void sb_restart(void) {
    i2c_get_hw(SB_I2C)->enable = 0;
    busy_wait_us_32(200);
    if (!sb_lines_high()) sb_bus_free();
    sb_setup();
}

/* Each transfer starts the way the SDK's do: block off, target set, block
 * on.  This also empties both FIFOs; reading IC_CLR_INTR clears the flags. */
static void sb_begin(void) {
    i2c_hw_t *hw = i2c_get_hw(SB_I2C);
    hw->enable = 0;
    hw->tar = SB_ADDR;
    hw->enable = 1;
    (void)hw->clr_intr;
    while (hw->rxflr) (void)hw->data_cmd;
}

/* step 1: the request (register, and a value for a write) */
static void sb_send(uint8_t reg, bool has_val, uint8_t val) {
    i2c_hw_t *hw = i2c_get_hw(SB_I2C);
    sb_begin();
    if (has_val) {
        hw->data_cmd = reg;
        hw->data_cmd = val | I2C_IC_DATA_CMD_STOP_BITS;
    } else
        hw->data_cmd = reg | I2C_IC_DATA_CMD_STOP_BITS;
    busy_reg = reg & 0x7F;
    ks.requests++;
    state = SB_WRITING;
    t_step = time_us_32();
}

/* step 3: read the two-byte answer */
static void sb_fetch(void) {
    i2c_hw_t *hw = i2c_get_hw(SB_I2C);
    sb_begin();
    hw->data_cmd = I2C_IC_DATA_CMD_CMD_BITS;
    hw->data_cmd = I2C_IC_DATA_CMD_CMD_BITS | I2C_IC_DATA_CMD_STOP_BITS;
    state = SB_READING;
    t_step = time_us_32();
}

/* Has the step's STOP gone out?  The I2C block sends one itself after a
 * refusal too.  STOP_DET says so; so does an idle block with nothing left to
 * send, once the step has had time to start (a START and an address byte
 * alone take 1 ms at 10 kHz). */
static bool sb_ended(i2c_hw_t *hw, uint32_t now) {
    if (hw->raw_intr_stat & I2C_IC_RAW_INTR_STAT_STOP_DET_BITS) return true;
    uint32_t s = hw->status;
    return now - t_step > 1000 && (s & I2C_IC_STATUS_TFE_BITS) && !(s & I2C_IC_STATUS_MST_ACTIVITY_BITS);
}

/* Move the transfer on: 0 = still busy, 1 = done (out filled), -1 = failed.
 * The next transfer starts only once a step has ended. */
static int sb_step(uint8_t out[2]) {
    i2c_hw_t *hw = i2c_get_hw(SB_I2C);
    uint32_t now = time_us_32();
    switch (state) {
    case SB_GAP: /* step 2: give the controller time to prepare its answer */
        if (now - t_step >= SB_GAP_US) sb_fetch();
        return 0;
    case SB_WRITING:
    case SB_READING:
        if (sb_ended(hw, now)) {
            if (hw->raw_intr_stat & I2C_IC_RAW_INTR_STAT_TX_ABRT_BITS) {
                uint32_t why = hw->tx_abrt_source;
                (void)hw->clr_intr;
                if (why & I2C_IC_TX_ABRT_SOURCE_ABRT_7B_ADDR_NOACK_BITS) {
                    ks.refused++;
                    problem(P_REFUSED);
                } else {
                    ks.nacked++;
                    problem(P_NACKED);
                }
                state = SB_IDLE;
                return -1;
            }
            if (state == SB_WRITING) {
                state = SB_GAP;
                t_step = now;
                return 0;
            }
            state = SB_IDLE;
            if (hw->rxflr < 2) {
                ks.bad++;
                problem(P_BAD);
                return -1;
            }
            out[0] = (uint8_t)hw->data_cmd;
            out[1] = (uint8_t)hw->data_cmd;
            ks.answers++;
            return 1;
        }
        if (now - t_step > SB_XFER_US) { /* the block ends it after the current byte, with a STOP */
            ks.timeouts++;
            problem(P_TIMEOUT);
            hw->enable = I2C_IC_ENABLE_ENABLE_BITS | I2C_IC_ENABLE_ABORT_BITS;
            state = SB_ABORTING;
            t_step = now;
        }
        return 0;
    case SB_ABORTING:
        if ((hw->raw_intr_stat & (I2C_IC_RAW_INTR_STAT_STOP_DET_BITS | I2C_IC_RAW_INTR_STAT_TX_ABRT_BITS)) ||
            now - t_step > SB_XFER_US) {
            sb_restart();
            state = SB_IDLE;
            return -1;
        }
        return 0;
    default:
        return -1;
    }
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

/* 1 = a key event (more may be waiting), 0 = the queue is empty, -1 = garbled */
static int key_event(uint8_t st, uint8_t code) {
    if (st == 0 && code == 0) return 0;
    if (st < 1 || st > 3 || !known_code(code)) return -1;
    bool pressed = (st == 1 || st == 2);
    switch (code) {
    case 0xA5: ctrl = pressed; return 1;
    case 0xA1: alt = pressed; return 1;
    case 0xA2: shl = pressed; return 1;
    case 0xA3: shr = pressed; return 1;
    case 0xA4: return 1;
    }
    if (st == 3) {
        release(code);
        return 1;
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
        return 1; /* only some keys auto-repeat */
    io_key_push(k | mods);
    return 1;
}

/* what a background transfer brought back; true if another should follow at once */
static bool sb_result(int res, const uint8_t r[2]) {
    t_last_poll = time_us_32();
    if (res < 0) {
        if (++fails > 5) present = false;
        return false;
    }
    fails = 0;
    present = true;
    if (busy_reg == REG_FIF) {
        int e = key_event(r[0], r[1]);
        if (e < 0) {
            ks.bad++;
            problem(P_BAD);
        }
        return e > 0; /* more events may be waiting */
    }
    if (busy_reg == REG_BAT) {
        if (r[0] == REG_BAT)
            battery = r[1];
        else {
            ks.bad++;
            problem(P_BAD);
        }
    }
    return false;
}

void kbd_service(void) {
    uint8_t r[2];
    if (state != SB_IDLE) {
        int res = sb_step(r);
        if (res != 0 && sb_result(res, r)) sb_send(REG_FIF, false, 0);
        return;
    }
    uint32_t now = time_us_32();
    uint32_t interval = present ? 10000 : 500000;
    if (present && now - t_last_bat > 30000000) {
        t_last_bat = now;
        sb_send(REG_BAT, false, 0);
        return;
    }
    if (now - t_last_poll >= interval) sb_send(REG_FIF, false, 0);
}

/* finish whatever is in flight, processing its result */
static void sb_drain(void) {
    uint8_t r[2];
    while (state != SB_IDLE) {
        int res = sb_step(r);
        if (res != 0) sb_result(res, r);
    }
}

/* One request and its answer.  The answer's first byte must name the
 * register (0 for the version); a garbled answer is asked for again. */
static int sb_blocking(uint8_t reg, bool has_val, uint8_t val) {
    uint8_t r[2];
    int res = -1, got = -1;
    uint8_t want = (reg & 0x7F) == REG_VER ? 0 : (reg & 0x7F);
    for (int tries = 0; tries < 3; tries++) {
        sb_drain();
        sb_send(reg, has_val, val);
        while ((res = sb_step(r)) == 0) tight_loop_contents();
        t_last_poll = time_us_32();
        if (res < 0) {
            if (++fails > 5) present = false;
            continue;
        }
        fails = 0;
        present = true;
        got = r[1];
        if (r[0] == want) return got;
        ks.bad++;
        problem(P_BAD);
    }
    return got;
}

int sb_read_reg(uint8_t reg) { return sb_blocking(reg, false, 0); }
int sb_write_reg(uint8_t reg, uint8_t v) { return sb_blocking(reg | WRITE, true, v); }

void kbd_init(void) {
    sb_pins();
    busy_wait_us_32(50);
    if (!sb_lines_high()) sb_bus_free(); /* held low by a transfer cut short */
    sb_setup();
    state = SB_IDLE;
    int b = sb_read_reg(REG_BAT);
    present = b >= 0;
    if (present) battery = b;
    t_last_bat = time_us_32();
}

/* The controller may still be starting when CalcForth is.  Keep asking for
 * up to ms milliseconds before giving up; kbd_service() goes on asking after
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

/* Before a reset: let a transfer on the wire finish, so the controller is
 * not left in the middle of a byte.  An answer still waiting to be read is
 * simply never read.  Also called from the fault handler, so it only polls. */
void kbd_quiesce(void) {
    i2c_hw_t *hw = i2c_get_hw(SB_I2C);
    uint32_t t0 = time_us_32();
    if (state == SB_WRITING || state == SB_READING || state == SB_ABORTING)
        while (!sb_ended(hw, time_us_32()) && time_us_32() - t0 < SB_XFER_US) tight_loop_contents();
    state = SB_IDLE;
}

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

/* .KBD: how the conversation with the controller is going */
void kbd_report(void) {
    static const char *const what[] = {"none", "request refused", "byte not acknowledged", "no answer in time",
                                       "garbled answer", "bus held low"};
    char b[96];
    if (vm.out_col) forth_cr();
    int v = present ? hal_bios_version() : -1;
    if (!present)
        forth_puts("Keyboard controller: not answering");
    else if (v > 0) {
        snprintf(b, sizeof b, "Keyboard controller: answering, BIOS %d.%d", v / 10, v % 10);
        forth_puts(b);
    } else
        forth_puts("Keyboard controller: answering, BIOS before 1.6");
    forth_cr();
    snprintf(b, sizeof b, "%lu requests, %lu answers, %lu refused",
             (unsigned long)ks.requests, (unsigned long)ks.answers, (unsigned long)ks.refused);
    forth_puts(b);
    forth_cr();
    snprintf(b, sizeof b, "%lu unacknowledged, %lu timeouts, %lu garbled", (unsigned long)ks.nacked,
             (unsigned long)ks.timeouts, (unsigned long)ks.bad);
    forth_puts(b);
    forth_cr();
    snprintf(b, sizeof b, "Bus freed %lu times; SDA %s, SCL %s", (unsigned long)ks.freed,
             gpio_get(SB_SDA) ? "high" : "low", gpio_get(SB_SCL) ? "high" : "low");
    forth_puts(b);
    forth_cr();
    if (ks.problem) {
        snprintf(b, sizeof b, "Last problem: %s, %lu s ago", what[ks.problem],
                 (unsigned long)((time_us_32() - ks.t_problem) / 1000000u));
        forth_puts(b);
        forth_cr();
    }
    if (!present) {
        forth_puts("Switch the PicoCalc off and on to restart it.");
        forth_cr();
    }
}
