/*
 * CalcForth HAL for the ClockworkPi PicoCalc: time, serial console
 * (UART0 on the PicoCalc USB-C port plus USB CDC on the Pico's own
 * port), GPIO/ADC, real-time clock and console hooks.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include <string.h>
#include "pico/stdlib.h"
#include "pico/bootrom.h"
#include "hardware/uart.h"
#include "hardware/irq.h"
#include "hardware/adc.h"
#include "hardware/watchdog.h"
#include "hardware/gpio.h"
#include "hardware/clocks.h"
#include "hardware/sync.h"
#include "forth.h"
#include "hal.h"
#include "console.h"
#include "gfx.h"
#include "picocalc.h"
#include "clock.h"

/* ---------------- time ---------------- */
uint64_t hal_us(void) { return time_us_64(); }
void hal_delay_us(uint32_t us) { busy_wait_us_32(us); }

/* The clock runs in UTC as an offset from the microsecond timer, and
 * clock.c turns it into local time.  There is no battery-backed clock:
 * until NTP or SET-TIME set it, the time counts up from 2000-01-01. */
static int64_t utc_us_at_boot = 946684800LL * 1000000; /* unix time when time_us_64() was 0 */
static bool time_set;

int64_t hal_utc_us(void) { return utc_us_at_boot + (int64_t)time_us_64(); }
bool hal_time_valid(void) { return time_set; }
int hal_tz_default(int64_t utc) { return 0; }
void hal_tz_changed(void) {}

int usb_drive_on(void);
void usb_drive_off(void);
int usb_drive_state(void);
int hal_usb_drive(bool on) {
    if (on) return usb_drive_on();
    usb_drive_off();
    return 0;
}
int hal_usb_drive_state(void) { return usb_drive_state(); }

void hal_set_utc_us(int64_t us) {
    utc_us_at_boot = us - (int64_t)time_us_64();
    time_set = true;
}

/* REBOOT keeps the clock: the time goes in the watchdog scratch
 * registers and a TZ rule in RAM that a reset leaves alone.  The timer
 * restarts at the reset, so it also counts the time the boot loader takes. */
#define TIME_MAGIC_S 0xC1C0F048u /* CalcForth 1.1: whole seconds */
#define TIME_MAGIC 0xC1C0F049u   /* microseconds */
#define ZONE_MAGIC 0xC1C0F04Au   /* the clock was not set: only the time zone */
#define TZ_MAGIC 0x547A5275u
typedef struct {
    uint32_t magic, sum;
    char text[64];
} tz_keep_t;
static tz_keep_t __uninitialized_ram(tz_keep);

static uint32_t text_sum(const char *s) {
    uint32_t h = 2166136261u;
    while (*s) h = (h ^ (uint8_t)*s++) * 16777619u;
    return h ^ TZ_MAGIC;
}

void pico_save_time(void) {
    const char *r = clock_rule();
    size_t n = strlen(r);
    tz_keep.magic = 0;
    if (n && n < sizeof tz_keep.text) {
        memcpy(tz_keep.text, r, n + 1);
        tz_keep.sum = text_sum(tz_keep.text);
        tz_keep.magic = TZ_MAGIC;
    }
    uint64_t t = (uint64_t)hal_utc_us();
    watchdog_hw->scratch[0] = time_set ? TIME_MAGIC : ZONE_MAGIC;
    watchdog_hw->scratch[1] = (uint32_t)(t >> 32);
    watchdog_hw->scratch[2] = (uint32_t)t;
    watchdog_hw->scratch[3] = (uint32_t)clock_minutes();
}

static void restore_time(void) {
    bool warm = watchdog_caused_reboot();
    uint32_t magic = watchdog_hw->scratch[0];
    if (warm && (magic == TIME_MAGIC || magic == TIME_MAGIC_S)) {
        uint64_t t = ((uint64_t)watchdog_hw->scratch[1] << 32) | watchdog_hw->scratch[2];
        if (magic == TIME_MAGIC_S) t *= 1000000u;
        utc_us_at_boot = (int64_t)t + 20000; /* REBOOT waits 20 ms before the reset */
        time_set = true;
    }
    if (warm && (magic == TIME_MAGIC || magic == TIME_MAGIC_S || magic == ZONE_MAGIC))
        clock_set_fixed((int)watchdog_hw->scratch[3]);
    if (warm && tz_keep.magic == TZ_MAGIC && memchr(tz_keep.text, 0, sizeof tz_keep.text) &&
        tz_keep.sum == text_sum(tz_keep.text))
        clock_set_rule(tz_keep.text, strlen(tz_keep.text));
    /* used once: a later reset that did not save must not bring back old values */
    watchdog_hw->scratch[0] = 0;
    tz_keep.magic = 0;
}

/* ---------------- serial: UART0 with ring buffers ---------------- */
#define UART_ID uart0
#define UART_TX_PIN 0
#define UART_RX_PIN 1
#define TXQ 4096
#define RXQ 1024 /* with the console's own 1 KB (io.c) and its key queue */
static uint8_t txq[TXQ], rxq[RXQ];
static volatile uint32_t tx_head, tx_tail, rx_head, rx_tail;
static volatile bool rx_break; /* a Ctrl+C came while the ring was full */
static bool uart0_owned;       /* UART-OPEN has UART0: no console on it meanwhile */
static uint32_t console_baud = 115200, uart0_rate;
bool usb_echo = true;

static void uart_irq(void) {
    while (uart_is_readable(UART_ID)) {
        uint32_t dr = uart_get_hw(UART_ID)->dr;
        /* a framing, parity or break error means noise, not a character:
         * the PicoCalc's USB-C serial chip is unpowered without a cable */
        if (dr & (UART_UARTDR_FE_BITS | UART_UARTDR_PE_BITS | UART_UARTDR_BE_BITS)) continue;
        uint8_t c = (uint8_t)dr;
        uint32_t n = (rx_head + 1) % RXQ;
        if (n != rx_tail) {
            rxq[rx_head] = c;
            rx_head = n;
        } else if (c == 3)
            rx_break = true; /* no room for it, but it must still stop a program */
    }
    while (tx_tail != tx_head && uart_is_writable(UART_ID)) {
        uart_get_hw(UART_ID)->dr = txq[tx_tail];
        tx_tail = (tx_tail + 1) % TXQ;
    }
    if (tx_tail == tx_head) uart_set_irq_enables(UART_ID, true, false);
}

void serial_init(void) {
    uart_init(UART_ID, 115200);
    gpio_set_function(UART_TX_PIN, GPIO_FUNC_UART);
    gpio_set_function(UART_RX_PIN, GPIO_FUNC_UART);
    gpio_pull_up(UART_RX_PIN); /* idle (high) when nothing drives the line */
    uart_set_format(UART_ID, 8, 1, UART_PARITY_NONE);
    uart_set_fifo_enabled(UART_ID, true);
    irq_set_exclusive_handler(UART0_IRQ, uart_irq);
    irq_set_enabled(UART0_IRQ, true);
    uart_set_irq_enables(UART_ID, true, false);
}

static void uart_queue(uint8_t c) {
    for (;;) {
        uint32_t irq = save_and_disable_interrupts();
        /* The PL011 only raises its TX interrupt when the FIFO drains past
         * the trigger level, so bytes go straight into the hardware FIFO
         * while it has room and the ring is used only once it is full. */
        if (tx_head == tx_tail && uart_is_writable(UART_ID)) {
            uart_get_hw(UART_ID)->dr = c;
            restore_interrupts(irq);
            return;
        }
        uint32_t n = (tx_head + 1) % TXQ;
        if (n != tx_tail) {
            txq[tx_head] = c;
            tx_head = n;
            uart_set_irq_enables(UART_ID, true, true);
            restore_interrupts(irq);
            return;
        }
        restore_interrupts(irq);
        tight_loop_contents(); /* ring full: let the interrupt drain it */
    }
}

static const uint16_t gfx_unicode[32] = {0x2500, 0x2502, 0x250C, 0x2510, 0x2514, 0x2518, 0x251C, 0x2524,
                                         0x252C, 0x2534, 0x253C, 0x2588, 0x2580, 0x2584, 0x258C, 0x2590,
                                         0x2591, 0x2592, 0x2593, 0x2190, 0x2191, 0x2192, 0x2193, 0x25A0,
                                         0x25CF, 0x2665, 0x2666, 0x2663, 0x2660, 0x2713, 0x25B2, 0x25BC};

extern bool serial_echo, remote_console;
#ifdef CALCFORTH_NET
void telnet_console_byte(uint8_t b);
#endif
#if CALCFORTH_BT
void bt_console_byte(uint8_t b);
void bt_notes(void);
#endif

static void out_byte(uint8_t b) {
    if (serial_echo) {
        if (!uart0_owned) uart_queue(b);
        if (usb_echo && stdio_usb_connected()) putchar_raw(b);
    }
#ifdef CALCFORTH_NET
    if (remote_console) telnet_console_byte(b);
#endif
#if CALCFORTH_BT
    if (remote_console) bt_console_byte(b);
#endif
}

void hal_serial_putc(int c) {
    c &= 0xFF;
    if (serial_raw) { /* TERMINAL-MODE: another computer's bytes, as they came */
        out_byte((uint8_t)c);
        return;
    }
    if (c == '\n') {
        out_byte('\r');
        out_byte('\n');
        return;
    }
    if (c < 0x80) {
        out_byte((uint8_t)c);
        return;
    }
    unsigned u = (c < 0xA0) ? gfx_unicode[c - 0x80] : (unsigned)c;
    if (u < 0x800) {
        out_byte((uint8_t)(0xC0 | (u >> 6)));
        out_byte((uint8_t)(0x80 | (u & 0x3F)));
    } else {
        out_byte((uint8_t)(0xE0 | (u >> 12)));
        out_byte((uint8_t)(0x80 | ((u >> 6) & 0x3F)));
        out_byte((uint8_t)(0x80 | (u & 0x3F)));
    }
}

void hal_serial_flush(void) {
    if (stdio_usb_connected()) stdio_flush();
}

void serial_service(void);
void hal_serial_raw(const uint8_t *p, int n) {
    for (int i = 0; i < n; i++) {
        out_byte(p[i]);
        if ((i & 255) == 255) serial_service();   /* keep reading while a long block goes out */
    }
}
void hal_port_mode(bool on) { (void)on; }
void hal_port_wait(void) { tight_loop_contents(); }

/* A terminal opening the Pico's USB serial port gets a greeting, so it
 * does not sit there blank until a key is pressed. */
static bool usb_was_connected;
static void usb_greet(void) {
    static const char msg[] = "\r\nCalcForth " CALCFORTH_VERSION " serial console: type here as on the keyboard.\r\n";
    for (const char *p = msg; *p; p++) putchar_raw(*p);
    stdio_flush();
}

void serial_service(void) {
    bool usb = stdio_usb_connected();
    if (usb && !usb_was_connected && usb_echo && serial_echo) usb_greet();
    usb_was_connected = usb;
    /* Only as much as the console can keep: the rest waits in the ring (the
     * USB-C port cannot be asked to wait), or with the USB host, which holds
     * back until there is room. */
    while (!uart0_owned && rx_tail != rx_head && io_serial_room() > 0) {
        uint8_t c = rxq[rx_tail];
        rx_tail = (rx_tail + 1) % RXQ;
        io_serial_rx(c);
    }
    if (rx_break) {
        rx_break = false;
        if (!uart0_owned) io_serial_rx(3);
    }
    int c;
    while (io_serial_room() > 0 && (c = getchar_timeout_us(0)) >= 0) io_serial_rx(c);
}

/* ---------------- system ---------------- */
#ifdef CALCFORTH_NET
void net_poll(void);
#endif

void hal_poll(void) {
    extern void snd_service(void);
    extern void pico_options_feed(void);
    pico_options_feed();
    kbd_service();
    serial_service();
    music_service();
    snd_service();
    io_tick();
#ifdef CALCFORTH_NET
    net_poll();
#endif
}

void hal_idle(void) {}

void hal_reboot(bool to_bootsel) {
    kbd_quiesce();
    pico_save_time();
    hal_serial_flush();
    sleep_ms(20);
    if (to_bootsel) reset_usb_boot(0, 0);
    watchdog_reboot(0, 0, 0);
    for (;;) tight_loop_contents();
}

void hal_bye(void) {
    hal_reboot(false);
    for (;;) tight_loop_contents();
}

void hal_fatal(const char *msg) {
    forth_puts("\nFATAL: ");
    forth_puts(msg);
    forth_flush();
    sleep_ms(3000);
    hal_reboot(false);
    for (;;) tight_loop_contents();
}

const char *hal_platform_name(void) {
#if PICO_RP2350
    return "PicoCalc (RP2350)";
#else
    return "PicoCalc (RP2040)";
#endif
}

/* the name of this build's file in a release, for the updater */
const char *hal_firmware_name(void) {
#if PICO_RP2350 && CALCFORTH_NET
    return "calcforth-pico2w.uf2";
#elif PICO_RP2350
    return "calcforth-pico2.uf2";
#else
    return "calcforth-pico.uf2";
#endif
}

bool hal_interactive(void) { return true; }
bool hal_read_line(char *buf, cell max, cell *len) {
    (void)buf;
    (void)max;
    *len = 0;
    return false;
}

/* ---------------- console hooks ---------------- */
int hal_console_cols(void) { return con_ready() ? con_cols() : 80; }
int hal_console_rows(void) { return con_ready() ? con_rows() : 24; }
void hal_console_error_color(bool on) { forth_puts(on ? "\033[91m" : "\033[0m"); }
void hal_prompt_hook(void) {
    extern void sys_status_update(void);
#if CALCFORTH_BT
    bt_notes(); /* what pairing had to say meanwhile */
#endif
    sys_status_update();
}
void hal_error_hook(cell code) { (void)code; }

/* ---------------- GPIO / ADC ---------------- */
/* On W boards GP23, GP24, GP25 and GP29 belong to the wireless chip. */
static void check_pin(int pin) {
    if (pin < 0 || pin > 29) forth_throw(ERR_RANGE);
#ifdef CYW43_WL_GPIO_LED_PIN
    if (pin == 23 || pin == 24 || pin == 25 || pin == 29)
        forth_throw_msg(ERR_UNSUPPORTED, "that pin belongs to the Wi-Fi chip");
#endif
}

void hal_gpio_mode(int pin, int mode) {
    check_pin(pin);
    gpio_init((uint)pin);
    gpio_set_dir((uint)pin, mode == 1);
    gpio_disable_pulls((uint)pin);
    if (mode == 2) gpio_pull_up((uint)pin);
    if (mode == 3) gpio_pull_down((uint)pin);
}
void hal_gpio_put(int pin, int v) {
    check_pin(pin);
    gpio_put((uint)pin, v != 0);
}
int hal_gpio_get(int pin) {
    check_pin(pin);
    return gpio_get((uint)pin);
}

int hal_adc_read(int ch) {
    static bool init;
    if (ch < 0 || ch > 4) forth_throw(ERR_RANGE);
    if (ch < 4) check_pin(26 + ch);
    if (!init) {
        adc_init();
        init = true;
    }
    if (ch == 4)
        adc_set_temp_sensor_enabled(true);
    else
        adc_gpio_init(26u + (uint)ch);
    adc_select_input((uint)ch);
    return adc_read();
}

void hal_led(int on) {
#if defined(CALCFORTH_NET) && defined(CYW43_WL_GPIO_LED_PIN)
    /* the LED hangs off the wireless chip, which has to be running */
    extern int net_wifi_on(void);
    extern void wifi_hw_led(bool on);
    extern bool wifi_hw_ready(void);
    if (!wifi_hw_ready() && net_wifi_on()) forth_throw(ERR_NO_WIFI);
    wifi_hw_led(on != 0);
#elif defined(PICO_DEFAULT_LED_PIN)
    static bool init;
    if (!init) {
        gpio_init(PICO_DEFAULT_LED_PIN);
        gpio_set_dir(PICO_DEFAULT_LED_PIN, GPIO_OUT);
        init = true;
    }
    gpio_put(PICO_DEFAULT_LED_PIN, on != 0);
#else
    (void)on;
#endif
}

void pico_hal_init(void) { restore_time(); }

/* ---------------- UART0 for a program (UART-OPEN 0 1) ---------------- */
/* While a program has UART0, console output still goes to the Pico's USB
 * port and the screen, and what arrives on UART0 is the program's. */
static void tx_drain(void) {
    uint64_t until = time_us_64() + 200000;
    while ((tx_tail != tx_head || (uart_get_hw(UART_ID)->fr & UART_UARTFR_BUSY_BITS)) && time_us_64() < until)
        tight_loop_contents();
}

bool hal_uart0_claim(uint32_t baud) {
    if (uart0_owned) return false;
    tx_drain();
    uart0_owned = true;
    uart0_rate = uart_set_baudrate(UART_ID, baud);
    uart_set_format(UART_ID, 8, 1, UART_PARITY_NONE);
    uint32_t irq = save_and_disable_interrupts();
    rx_tail = rx_head;
    rx_break = false;
    restore_interrupts(irq);
    return true;
}

void hal_uart0_release(void) {
    if (!uart0_owned) return;
    tx_drain();
    uart_set_baudrate(UART_ID, console_baud);
    uart_set_format(UART_ID, 8, 1, UART_PARITY_NONE);
    uint32_t irq = save_and_disable_interrupts();
    rx_tail = rx_head;
    restore_interrupts(irq);
    uart0_owned = false;
}

bool hal_uart0_owned(void) { return uart0_owned; }
uint32_t hal_uart0_baud(uint32_t baud) {
    if (baud) uart0_rate = uart_set_baudrate(UART_ID, baud);
    return uart0_rate;
}
void hal_uart0_format(int bits, int parity, int stop) {
    uart_set_format(UART_ID, (uint)bits, (uint)stop,
                    parity == 1 ? UART_PARITY_ODD : parity == 2 ? UART_PARITY_EVEN : UART_PARITY_NONE);
}
int hal_uart0_avail(void) { return (int)((rx_head + RXQ - rx_tail) % RXQ); }
int hal_uart0_getc(void) {
    if (rx_tail == rx_head) return -1;
    uint8_t c = rxq[rx_tail];
    rx_tail = (rx_tail + 1) % RXQ;
    return c;
}
bool hal_uart0_room(void) { return (tx_head + 1) % TXQ != tx_tail; }
void hal_uart0_putc(uint8_t c) { uart_queue(c); }
bool hal_uart0_sending(void) { return tx_tail != tx_head || (uart_get_hw(UART_ID)->fr & UART_UARTFR_BUSY_BITS); }
void hal_uart0_clear(void) {
    uint32_t irq = save_and_disable_interrupts();
    rx_tail = rx_head;
    restore_interrupts(irq);
}

/* ---------------- settings that OPTION keeps ---------------- */
void hal_serial_baud(uint32_t baud) {
    console_baud = baud;
    if (!uart0_owned) uart_set_baudrate(UART_ID, baud);
}
void hal_usb_echo(bool on) { usb_echo = on; }
uint lcd_bus_set_khz(uint khz);
void hal_lcd_khz(uint32_t khz) { lcd_bus_set_khz(khz); }

/* ---------------- platform words ---------------- */
static void w_baud(void) { hal_serial_baud((uint32_t)pop()); }
static void w_usb_on(void) { usb_echo = true; }
static void w_usb_off(void) { usb_echo = false; }
static void w_usb_q(void) { push(FLAG(stdio_usb_connected())); }
static void w_sd_q(void) { push(FLAG(sd_present())); }
static void w_kbd_q(void) { push(FLAG(kbd_present())); }
static void w_dot_kbd(void) { kbd_report(); }
static void w_cpu_temp(void) { /* tenths of a degree C */
    int raw = hal_adc_read(4);
    float v = raw * 3.3f / 4096.0f;
    push((cell)((27.0f - (v - 0.706f) / 0.001721f) * 10.0f));
}
static void w_clock_mhz(void) { push((cell)(clock_get_hz(clk_sys) / 1000000u)); }
uint lcd_bus_set_mhz(uint mhz);
uint lcd_bus_get_hz(void);
static void w_lcd_mhz(void) { lcd_bus_set_mhz((uint)pop()); }
static void w_lcd_mhz_fetch(void) { push((cell)(lcd_bus_get_hz() / 1000u)); }

const cword_t platform_words[] = {
    {"BAUD", w_baud, 0},
    {"USB-ON", w_usb_on, 0},
    {"USB-OFF", w_usb_off, 0},
    {"USB?", w_usb_q, 0},
    {"SD?", w_sd_q, 0},
    {"KEYBOARD?", w_kbd_q, 0},
    {".KBD", w_dot_kbd, 0},
    {"CPU-TEMP", w_cpu_temp, 0},
    {"CPU-MHZ", w_clock_mhz, 0},
    {"LCD-MHZ", w_lcd_mhz, 0},
    {"LCD-KHZ@", w_lcd_mhz_fetch, 0},
    {0, 0, 0}};
