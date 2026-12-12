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
 * STOP arrives.
 *
 * Pace.  The controller refuses (does not acknowledge its address) a
 * request that comes too soon after the last transfer.  ClockworkPi's
 * drivers leave 16 ms between transfers -- PicoMite alternates request and
 * read every 16 ms -- and so does CalcForth, between any two transfers;
 * after a refused request it waits longer, up to 48 ms, and comes back to
 * 16 ms as transfers succeed.  The controller also refuses a read now and
 * then (about one in thirty on a PicoCalc with BIOS 1.4), however long the
 * pause before it.  Such a read is tried again on its own, up to six times,
 * without slowing the pace: the answer stays prepared -- the STM32 Arduino
 * core hands any request not yet processed to the BIOS before it prepares
 * the answer -- so a key event already taken from the queue is not lost.
 *
 * Bus errors.  The controller's I2C runs on ST's HAL for the STM32F1.
 * After a bus error -- a START or STOP where the protocol does not allow
 * one, such as a START followed at once by a STOP, or a STOP in the middle
 * of a byte -- the HAL holds its I2C block in reset, and the controller
 * stops answering.  BIOS 1.6 and later restart their I2C after 2.5 s
 * without traffic; earlier BIOS versions only when the PicoCalc is switched
 * off.  So CalcForth uses the bus only through the I2C block, a whole
 * transfer at a time, exactly as the SDK's i2c_write/i2c_read do; drives
 * the pins itself only to free a bus that it finds held low; and lets a
 * transfer finish before a reset.
 *
 * Transfers run in the background: the CPU starts each step and later
 * collects the reply, so polling the keyboard costs almost nothing.
 *
 * The custom BIOS.  JackCarterSmith's firmware for the STM32 answers 0xCA
 * from register 0x00 (ClockworkPi's answers 0) and keeps the STM32's own
 * clock: register 0x14 is the date, [0x14, weekday 1-7, month, day, year
 * 0-99], and 0x15 the time, [0x15, hours, minutes, seconds], in binary, as
 * its source of 2025 has them (its author has said the map may change at
 * its version 1).  Those take longer answers and writes than the other
 * registers; CalcForth reads them only from a BIOS that says it is that
 * one, keeps the clock there in UTC, and takes nothing it reads that is
 * not a real date and time.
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
#include "clock.h"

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

#define SB_GAP_US 16000    /* from the end of a request to the read of its answer */
#define SB_QUIET_US 16000  /* the least time from the end of one transfer to the start of the next */
#define SB_QUIET_MAX 48000 /* the most, after refused requests */
#define SB_READ_TRIES 6    /* attempts at reading one answer */
#define SB_XFER_US 40000   /* a request or a read takes 2-4 ms at 10 kHz */

/* SB_SEND: waiting to send the request; SB_GAP: waiting to read the answer */
enum { SB_IDLE, SB_SEND, SB_WRITING, SB_GAP, SB_READING, SB_ABORTING };
static int state = SB_IDLE;
static uint8_t x_reg; /* the exchange under way: the request, */
static bool x_has_val;
static uint8_t x_wbuf[8]; /* the bytes after the register in a write, */
static int x_wlen;
static uint8_t x_rbuf[8]; /* and the answer: 2 bytes, or more for the custom BIOS's clock */
static int x_rlen = 2;
static int x_sends, x_reads, x_max; /* attempts so far, and requests allowed */
static uint32_t t_step;             /* when the transfer on the wire started */
static uint32_t t_end;              /* when the last transfer ended */
static bool any_end;
static uint32_t x_quiet; /* the quiet time before the transfer on the wire */
static uint32_t quiet_us = SB_QUIET_US;
static uint32_t t_last_poll, t_last_bat;
static int fails;
static bool present;
static bool ctrl, alt, shl, shr;
static uint32_t down[8];
static int battery = -1;

/* for .KBD */
enum { P_NONE, P_REFUSED, P_READ_REFUSED, P_NACKED, P_TIMEOUT, P_BAD, P_HELD };
static struct {
    uint32_t sent, sent_refused, reads, read_refused, answers, nacked, timeouts, bad, freed;
    uint32_t ref_min, ref_max, ok_min, ok_max; /* quiet before refused / accepted transfers, us */
    uint32_t t_problem;
    int problem;
} ks = {.ref_min = UINT32_MAX, .ok_min = UINT32_MAX};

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
    uint32_t now = time_us_32();
    x_quiet = any_end ? now - t_end : UINT32_MAX;
    t_step = now;
}

/* a transfer has ended, accepted or refused: note the time, adjust the pace */
static void sb_finished(uint32_t now, bool accepted, bool request) {
    t_end = now;
    any_end = true;
    if (x_quiet != UINT32_MAX) {
        if (accepted) {
            if (x_quiet < ks.ok_min) ks.ok_min = x_quiet;
            if (x_quiet > ks.ok_max) ks.ok_max = x_quiet;
        } else {
            if (x_quiet < ks.ref_min) ks.ref_min = x_quiet;
            if (x_quiet > ks.ref_max) ks.ref_max = x_quiet;
        }
    }
    if (!accepted && request)
        quiet_us = quiet_us * 3 / 2 > SB_QUIET_MAX ? SB_QUIET_MAX : quiet_us * 3 / 2;
    else if (accepted && quiet_us > SB_QUIET_US)
        quiet_us = SB_QUIET_US + (quiet_us - SB_QUIET_US) / 2;
}

/* begin an exchange: the request (tried up to tries times), then its answer */
static void sb_exchange(uint8_t reg, bool has_val, uint8_t val, int tries) {
    x_reg = reg;
    x_has_val = has_val;
    x_wbuf[0] = val;
    x_wlen = 1;
    x_rlen = 2;
    x_sends = x_reads = 0;
    x_max = tries;
    state = SB_SEND;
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

/* Move the exchange on: 0 = still busy, 1 = done (out filled), -1 = failed. */
static int sb_step(uint8_t out[2]) {
    i2c_hw_t *hw = i2c_get_hw(SB_I2C);
    uint32_t now = time_us_32();
    switch (state) {
    case SB_SEND:
        if (any_end && now - t_end < quiet_us) return 0;
        sb_begin();
        if (x_has_val) {
            hw->data_cmd = x_reg;
            for (int i = 0; i < x_wlen - 1; i++) hw->data_cmd = x_wbuf[i];
            hw->data_cmd = x_wbuf[x_wlen - 1] | I2C_IC_DATA_CMD_STOP_BITS;
        } else
            hw->data_cmd = x_reg | I2C_IC_DATA_CMD_STOP_BITS;
        x_sends++;
        ks.sent++;
        state = SB_WRITING;
        return 0;
    case SB_GAP: /* give the controller time to prepare its answer */
        if (now - t_end < (quiet_us > SB_GAP_US ? quiet_us : SB_GAP_US)) return 0;
        sb_begin();
        for (int i = 0; i < x_rlen - 1; i++) hw->data_cmd = I2C_IC_DATA_CMD_CMD_BITS;
        hw->data_cmd = I2C_IC_DATA_CMD_CMD_BITS | I2C_IC_DATA_CMD_STOP_BITS;
        x_reads++;
        ks.reads++;
        state = SB_READING;
        return 0;
    case SB_WRITING:
    case SB_READING:
        if (sb_ended(hw, now)) {
            bool writing = state == SB_WRITING;
            if (hw->raw_intr_stat & I2C_IC_RAW_INTR_STAT_TX_ABRT_BITS) {
                uint32_t why = hw->tx_abrt_source;
                (void)hw->clr_intr;
                sb_finished(now, false, writing);
                if (!(why & I2C_IC_TX_ABRT_SOURCE_ABRT_7B_ADDR_NOACK_BITS)) {
                    ks.nacked++;
                    problem(P_NACKED);
                } else if (writing) {
                    ks.sent_refused++;
                    problem(P_REFUSED);
                } else {
                    ks.read_refused++;
                    problem(P_READ_REFUSED);
                }
                if (writing ? x_sends < x_max : x_reads < SB_READ_TRIES) { /* again, after a pause */
                    state = writing ? SB_SEND : SB_GAP;
                    return 0;
                }
                state = SB_IDLE;
                return -1;
            }
            sb_finished(now, true, writing);
            if (writing) {
                state = SB_GAP;
                return 0;
            }
            state = SB_IDLE;
            if ((int)hw->rxflr < x_rlen) {
                ks.bad++;
                problem(P_BAD);
                return -1;
            }
            for (int i = 0; i < x_rlen; i++) x_rbuf[i] = (uint8_t)hw->data_cmd;
            out[0] = x_rbuf[0];
            out[1] = x_rbuf[1];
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
            sb_finished(time_us_32(), false, true);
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

/* 1 = a key event, 0 = the queue is empty, -1 = garbled */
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

/* what a background exchange brought back */
static void sb_result(int res, const uint8_t r[2]) {
    t_last_poll = time_us_32();
    if (res < 0) {
        if (++fails > 5) present = false;
        return;
    }
    fails = 0;
    present = true;
    if (x_reg == REG_FIF) {
        if (key_event(r[0], r[1]) < 0) {
            ks.bad++;
            problem(P_BAD);
        }
    } else if (x_reg == REG_BAT) {
        if (r[0] == REG_BAT)
            battery = r[1];
        else {
            ks.bad++;
            problem(P_BAD);
        }
    }
}

/* Keep one exchange going: the next starts as soon as the pace allows, so
 * the key queue is read about 27 times a second; every half second while
 * the controller does not answer. */
void kbd_service(void) {
    uint8_t r[2];
    if (state != SB_IDLE) {
        int res = sb_step(r);
        if (res != 0) sb_result(res, r);
        return;
    }
    uint32_t now = time_us_32();
    if (!present && now - t_last_poll < 500000) return;
    if (present && now - t_last_bat > 30000000) {
        t_last_bat = now;
        sb_exchange(REG_BAT, false, 0, 2);
    } else
        sb_exchange(REG_FIF, false, 0, 2);
}

/* finish whatever is under way, processing its result */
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
        sb_exchange(reg, has_val, val, 3);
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

/* KBD-REG@ and KBD-REG!: one request and its two-byte answer as it comes,
 * whatever the register (some answer [reg, value], the key count comes in
 * the first byte, a register the BIOS does not have answers [0, 0]). */
int sb_raw(uint8_t reg, bool has_val, uint8_t val, uint8_t out[2]) {
    int res = -1;
    for (int tries = 0; tries < 3 && res < 0; tries++) {
        sb_drain();
        sb_exchange(has_val ? (uint8_t)(reg | WRITE) : reg, has_val, val, 3);
        while ((res = sb_step(out)) == 0) tight_loop_contents();
        t_last_poll = time_us_32();
    }
    if (res < 0) {
        if (++fails > 5) present = false;
        return -1;
    }
    fails = 0;
    present = true;
    return 0;
}

/* ---------------- the custom BIOS's clock ---------------- */
#define REG_TYPE 0x00
#define REG_RTC_DATE 0x14
#define REG_RTC_TIME 0x15
#define BIOS_CUSTOM 0xCA

/* A request with n bytes after the register (a write when n > 0), and an
 * answer of rlen bytes into r, whose first byte names the register. */
static bool sb_long(uint8_t reg, const uint8_t *w, int n, int rlen, uint8_t *r) {
    uint8_t two[2];
    for (int tries = 0; tries < 3; tries++) {
        sb_drain();
        sb_exchange(n ? (uint8_t)(reg | WRITE) : reg, n > 0, n ? w[0] : 0, 3);
        for (int i = 0; i < n; i++) x_wbuf[i] = w[i];
        x_wlen = n ? n : 1;
        x_rlen = rlen;
        int res;
        while ((res = sb_step(two)) == 0) tight_loop_contents();
        t_last_poll = time_us_32();
        x_rlen = 2;
        if (res < 0) continue;
        for (int i = 0; i < rlen; i++) r[i] = x_rbuf[i];
        if (r[0] == reg) return true;
    }
    return false;
}

int kbd_bios_type(void) { return present ? sb_read_reg(REG_TYPE) : -1; }

/* the custom BIOS's clock, as seconds since 1970 (UTC); false if there is none or it makes no sense */
bool kbd_rtc_get(int64_t *utc) {
    uint8_t d[5], t[4];
    if (kbd_bios_type() != BIOS_CUSTOM) return false;
    if (!sb_long(REG_RTC_DATE, NULL, 0, 5, d) || !sb_long(REG_RTC_TIME, NULL, 0, 4, t)) return false;
    int wd = d[1], mo = d[2], day = d[3], y = 2000 + d[4], h = t[1], mi = t[2], s = t[3];
    if (wd < 1 || wd > 7 || mo < 1 || mo > 12 || day < 1 || day > 31 || d[4] > 99 || h > 23 || mi > 59 || s > 59)
        return false;
    if (y < 2024) return false; /* a clock never set */
    *utc = clock_days_from_civil(y, mo, day) * 86400 + h * 3600 + mi * 60 + s;
    return true;
}

/* set the custom BIOS's clock: 0, or -21 where there is no such clock */
int kbd_rtc_set(int64_t utc) {
    if (kbd_bios_type() != BIOS_CUSTOM) return -21;
    clock_tm_t tm;
    clock_civil(utc, &tm);
    if (tm.year < 2000 || tm.year > 2099) return -24;
    int wd = tm.wday ? tm.wday : 7; /* the STM32's: 1 Monday to 7 Sunday */
    uint8_t d[4] = {(uint8_t)wd, (uint8_t)tm.mon, (uint8_t)tm.day, (uint8_t)(tm.year - 2000)};
    uint8_t t[3] = {(uint8_t)tm.hour, (uint8_t)tm.min, (uint8_t)tm.sec};
    uint8_t r[2];
    if (!sb_long(REG_RTC_DATE, d, 4, 2, r) || !sb_long(REG_RTC_TIME, t, 3, 2, r)) return -21;
    return 0;
}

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
        }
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

/* 16 for BIOS 1.6, 17 for 1.7 ...; 0 from BIOS versions before 1.6, which
 * do not say.  The battery is asked for first, so that an answer left over
 * from an earlier request ([0x0B, level]) cannot pass for "before 1.6"
 * ([0, 0]): it would be taken as garbled and asked for again. */
int hal_bios_version(void) {
    if (!present) return -1;
    sb_read_reg(REG_BAT);
    int v = sb_read_reg(REG_VER);
    return v < 0 ? -1 : (v >> 4) * 10 + (v & 15);
}

bool hal_key_down(int code) {
    if (code == K_ENTER) code = 0x0A;
    if (code == K_ESC) code = 0xB1;
    return (down[(code >> 5) & 7] >> (code & 31)) & 1;
}

static void line(const char *s) {
    forth_puts(s);
    forth_cr();
}

/* .KBD: how the conversation with the controller is going */
void kbd_report(void) {
    static const char *const what[] = {"none", "request refused", "read refused", "byte not acknowledged",
                                       "no answer in time", "garbled answer", "bus held low"};
    char b[100];
    if (vm.out_col) forth_cr();
    int v = present ? hal_bios_version() : -1;
    if (!present)
        line("Keyboard controller: not answering");
    else if (v > 0) {
        snprintf(b, sizeof b, "Keyboard controller: answering, BIOS %d.%d", v / 10, v % 10);
        line(b);
    } else
        line("Keyboard controller: answering, BIOS before 1.6");
    snprintf(b, sizeof b, "Requests: %lu sent, %lu refused", (unsigned long)ks.sent, (unsigned long)ks.sent_refused);
    line(b);
    snprintf(b, sizeof b, "Reads: %lu made, %lu refused, %lu answers", (unsigned long)ks.reads,
             (unsigned long)ks.read_refused, (unsigned long)ks.answers);
    line(b);
    if (ks.ref_min != UINT32_MAX) {
        snprintf(b, sizeof b, "Refused after %lu-%lu ms of quiet", (unsigned long)(ks.ref_min / 1000),
                 (unsigned long)(ks.ref_max / 1000));
        line(b);
    }
    if (ks.ok_min != UINT32_MAX) {
        snprintf(b, sizeof b, "Accepted after %lu-%lu ms of quiet", (unsigned long)(ks.ok_min / 1000),
                 (unsigned long)(ks.ok_max / 1000));
        line(b);
    }
    snprintf(b, sizeof b, "Now %lu ms between transfers", (unsigned long)(quiet_us / 1000));
    line(b);
    snprintf(b, sizeof b, "%lu unacknowledged, %lu timeouts, %lu garbled", (unsigned long)ks.nacked,
             (unsigned long)ks.timeouts, (unsigned long)ks.bad);
    line(b);
    snprintf(b, sizeof b, "Bus freed %lu times; SDA %s, SCL %s", (unsigned long)ks.freed,
             gpio_get(SB_SDA) ? "high" : "low", gpio_get(SB_SCL) ? "high" : "low");
    line(b);
    if (ks.problem) {
        snprintf(b, sizeof b, "Last problem: %s, %lu s ago", what[ks.problem],
                 (unsigned long)((time_us_32() - ks.t_problem) / 1000000u));
        line(b);
    }
    if (!present) line("Switch the PicoCalc off and on to restart it.");
}
