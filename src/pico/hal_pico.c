/*
 * CalcForth HAL for the ClockworkPi PicoCalc: time, serial console
 * (UART0 on the PicoCalc USB-C port plus USB CDC on the Pico's own
 * port), GPIO/ADC, real-time clock and console hooks.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include <time.h>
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

/* ---------------- time ---------------- */
uint64_t hal_us(void) { return time_us_64(); }
void hal_delay_us(uint32_t us) { busy_wait_us_32(us); }

/* The clock runs in UTC; TIME&DATE and SET-TIME work in local time,
 * TIMEZONE minutes away from UTC. */
static int64_t utc_at_boot; /* unix seconds when time_us_64() was 0 */
static bool time_set;
static int tz_minutes;

static int64_t uptime_s(void) { return (int64_t)(time_us_64() / 1000000u); }

int64_t hal_utc_now(void) { return (time_set ? utc_at_boot : 946684800) + uptime_s(); }
bool hal_time_valid(void) { return time_set; }
int hal_timezone(void) { return tz_minutes; }

void hal_get_time(int *sec, int *min, int *hour, int *day, int *mon, int *year) {
    time_t t = (time_t)(hal_utc_now() + (int64_t)tz_minutes * 60);
    struct tm tm;
    gmtime_r(&t, &tm);
    *sec = tm.tm_sec;
    *min = tm.tm_min;
    *hour = tm.tm_hour;
    *day = tm.tm_mday;
    *mon = tm.tm_mon + 1;
    *year = tm.tm_year + 1900;
}

static int64_t days_from_civil(int y, int m, int d) {
    y -= m <= 2;
    int64_t era = (y >= 0 ? y : y - 399) / 400;
    int64_t yoe = y - era * 400;
    int64_t doy = (153 * (m + (m > 2 ? -3 : 9)) + 2) / 5 + d - 1;
    int64_t doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
    return era * 146097 + doe - 719468;
}

/* keep the clock across REBOOT in the watchdog scratch registers */
#define TIME_MAGIC 0xC1C0F048u
static void save_time(void) {
    if (!time_set) return;
    int64_t t = hal_utc_now();
    watchdog_hw->scratch[0] = TIME_MAGIC;
    watchdog_hw->scratch[1] = (uint32_t)((uint64_t)t >> 32);
    watchdog_hw->scratch[2] = (uint32_t)t;
    watchdog_hw->scratch[3] = (uint32_t)tz_minutes;
}

void hal_set_utc(int64_t t) {
    utc_at_boot = t - uptime_s();
    time_set = true;
    save_time();
}

void hal_set_timezone(int minutes) {
    tz_minutes = minutes;
    save_time();
}

void hal_set_time(int sec, int min, int hour, int day, int mon, int year) {
    int64_t t = days_from_civil(year, mon, day) * 86400 + hour * 3600 + min * 60 + sec;
    hal_set_utc(t - (int64_t)tz_minutes * 60);
}

static void restore_time(void) {
    if (watchdog_hw->scratch[0] == TIME_MAGIC && watchdog_caused_reboot()) {
        /* saved by REBOOT a moment ago; a second covers the restart */
        int64_t t = (int64_t)(((uint64_t)watchdog_hw->scratch[1] << 32) | watchdog_hw->scratch[2]);
        tz_minutes = (int)watchdog_hw->scratch[3];
        utc_at_boot = t + 1 - uptime_s();
        time_set = true;
    }
}

/* ---------------- serial: UART0 with ring buffers ---------------- */
#define UART_ID uart0
#define UART_TX_PIN 0
#define UART_RX_PIN 1
#define TXQ 4096
#define RXQ 2048
static uint8_t txq[TXQ], rxq[RXQ];
static volatile uint32_t tx_head, tx_tail, rx_head, rx_tail;
bool usb_echo = true;

static void uart_irq(void) {
    while (uart_is_readable(UART_ID)) {
        uint8_t c = (uint8_t)uart_get_hw(UART_ID)->dr;
        uint32_t n = (rx_head + 1) % RXQ;
        if (n != rx_tail) {
            rxq[rx_head] = c;
            rx_head = n;
        }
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

static void out_byte(uint8_t b) {
    if (serial_echo) {
        uart_queue(b);
        if (usb_echo && stdio_usb_connected()) putchar_raw(b);
    }
#ifdef CALCFORTH_NET
    if (remote_console) telnet_console_byte(b);
#endif
}

void hal_serial_putc(int c) {
    c &= 0xFF;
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

void serial_service(void) {
    while (rx_tail != rx_head) {
        uint8_t c = rxq[rx_tail];
        rx_tail = (rx_tail + 1) % RXQ;
        io_serial_rx(c);
    }
    int c;
    while ((c = getchar_timeout_us(0)) >= 0) io_serial_rx(c);
}

/* ---------------- system ---------------- */
#ifdef CALCFORTH_NET
void net_poll(void);
#endif

void hal_poll(void) {
    kbd_service();
    serial_service();
    music_service();
    io_tick();
#ifdef CALCFORTH_NET
    net_poll();
#endif
}

void hal_idle(void) {}

void hal_reboot(bool to_bootsel) {
    save_time();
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

/* ---------------- platform words ---------------- */
static void w_baud(void) { uart_set_baudrate(UART_ID, (uint)pop()); }
static void w_usb_on(void) { usb_echo = true; }
static void w_usb_off(void) { usb_echo = false; }
static void w_usb_q(void) { push(FLAG(stdio_usb_connected())); }
static void w_sd_q(void) { push(FLAG(sd_present())); }
static void w_kbd_q(void) { push(FLAG(kbd_present())); }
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
    {"CPU-TEMP", w_cpu_temp, 0},
    {"CPU-MHZ", w_clock_mhz, 0},
    {"LCD-MHZ", w_lcd_mhz, 0},
    {"LCD-KHZ@", w_lcd_mhz_fetch, 0},
    {0, 0, 0}};
