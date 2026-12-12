/*
 * The PicoCalc's pins and peripherals as the hardware words reach them:
 * UARTs (the chip's own and ones made with PIO on any free pin, one-wire
 * ones for Icom's CI-V included), I2C, SPI, PWM, counting edges and timing
 * pulses, and the rest: the board's ID, hardware randomness, the watchdog,
 * the PSRAM's pins, the screen controller and the keyboard controller's
 * registers.  words_hw.c has the words; hw_pico.c and hw_host.c do the work.
 *
 * SPDX-License-Identifier: MIT
 */
#ifndef CALCFORTH_HW_H
#define CALCFORTH_HW_H
#include <stdbool.h>
#include <stdint.h>

#define ERR_HW_NOANSWER (-350) /* no answer from the I2C device */
#define ERR_HW_TIMEOUT (-351)  /* timed out */
#define ERR_HW_BUSY (-352)     /* in use already */
#define ERR_HW_PINS (-353)     /* those pins cannot do that */
#define ERR_HW_PIOASM (-354)   /* error in a PIO program */

/* ---- UARTs: handles 0 .. HW_UARTS-1 */
#define HW_UARTS 4
int hw_uart_open(int tx, int rx, uint32_t baud, int *u); /* 0, or an error (message in hw_why) */
void hw_uart_close(int u);
uint32_t hw_uart_baud(int u, uint32_t baud);              /* the rate actually set */
int hw_uart_format(int u, int bits, int parity, int stop); /* parity 0 none, 1 odd, 2 even */
int hw_uart_avail(int u);                                 /* bytes received and waiting */
int hw_uart_getc(int u);                                  /* the next one, or -1 */
bool hw_uart_room(int u);                                 /* can a byte be queued now? */
void hw_uart_putc(int u, uint8_t c);                      /* queue one (after hw_uart_room) */
bool hw_uart_sending(int u);                              /* still sending? */
void hw_uart_clear(int u);                                /* forget what has been received */
const char *hw_uart_kind(int u);                          /* "UART0", "PIO one-wire" ... */

/* ---- I2C master (one bus at a time) */
int hw_i2c_open(int sda, int scl, uint32_t khz);
void hw_i2c_close(void);
bool hw_i2c_is_open(void);
int hw_i2c_write(int addr, const uint8_t *p, int n, bool nostop); /* 0 or an error */
int hw_i2c_read(int addr, uint8_t *p, int n);

/* ---- SPI master (one at a time); miso or mosi may be -1 */
int hw_spi_open(int sck, int mosi, int miso, uint32_t hz, int mode);
void hw_spi_close(void);
bool hw_spi_is_open(void);
void hw_spi_xfer(const uint8_t *out, uint8_t *in, int n, uint8_t fill);

/* ---- PWM: the counter counts the system clock / (div16 / 16), from 0 to top */
uint32_t hw_pwm_clock(void);
int hw_pwm_set(int pin, uint32_t div16, uint32_t top, uint32_t level);
void hw_pwm_off(int pin);

/* ---- pin events */
int hw_edges(int pin, int mode); /* mode 0 stops, 1 rising, 2 falling, 3 both */
uint32_t hw_edges_count(int pin);
int32_t hw_pulse(int pin, bool level, uint32_t timeout_us); /* the pulse's length in us, or -1 */

/* ---- pins: what the PicoCalc itself uses a pin for (NULL if it is free),
 * and what a hardware word has it for now (NULL if nothing) */
const char *hw_pin_user(int pin);
const char *hw_pin_taken(int pin);
const char *hw_pin_note(int pin); /* where to find a pin, or what the Pico does with it */
extern const char *hw_why; /* why the last open failed, for the message */
/* throw unless a word may set the pin up or drive it: free, and not taken */
void hw_pin_check(long pin);

/* ---- PIO: state machines for Forth's own programs; a handle is
 * block * 4 + state machine (0-7 on an RP2040, 0-11 on an RP2350) */
#include "pioasm.h"
#define HW_PIO_SMS 12
enum { HW_PIO_OUT, HW_PIO_SET, HW_PIO_IN, HW_PIO_SIDE, HW_PIO_JMP };
int hw_pio_claim(const pio_prog_t *p, int *sm); /* load it (or find it loaded) and take a state machine */
void hw_pio_free(int sm);
bool hw_pio_mine(int sm);
const pio_prog_t *hw_pio_prog(int sm);          /* its program */
int hw_pio_pins(int sm, int role, int base, int count);
int hw_pio_clock(int sm, uint32_t hz);
void hw_pio_shift(int sm, bool in, bool right, bool autoshift, int bits);
int hw_pio_join(int sm, int how); /* PIO_FIFO_...: 0 none, 1 TX, 2 RX; 3-5 an RP2350's txput, txget, putget */
int hw_pio_status(int sm, int type, int n); /* mov x, status: 0 TX FIFO below n, 1 RX FIFO below n, 2 IRQ n set */
int hw_pio_rxf(int sm, int n, bool write, uint32_t *x); /* RX FIFO entry n as a register (.fifo txput, txget) */
int hw_pio_version(void); /* the PIO's version: 0 on an RP2040, 1 on an RP2350 */
void hw_pio_run(int sm, int how);  /* 0 stop, 1 start from the beginning, 2 go on */
bool hw_pio_room(int sm);
void hw_pio_put(int sm, uint32_t x);
int hw_pio_waiting(int sm); /* words in the RX FIFO */
uint32_t hw_pio_get(int sm);
void hw_pio_exec(int sm, uint16_t op); /* a jmp's address is from the program's start */
int hw_pio_pindirs(int sm, int base, int count, bool out);
int hw_pio_levels(int sm, int base, int count, uint32_t value);
int hw_pio_pc(int sm); /* from the program's start */
uint32_t hw_pio_irq(int sm);
void hw_pio_irq_clear(int sm, uint32_t mask);
void hw_pio_show(void (*line)(const char *));
/* ---- the rest */
void hw_board_id(uint8_t id[8]);
uint32_t hw_entropy(void);
int hw_watchdog(uint32_t ms); /* 0 stops it */
void hw_watchdog_feed(void);
bool hw_watchdog_reset(void); /* did the watchdog restart the PicoCalc? */
int hw_psram_off(void);
void hw_lcd_command(uint8_t cmd, const uint8_t *data, int n);
int hw_kbd_reg(int reg, int value); /* value < 0 reads; the answer, or -1 */
/* ADC-CAPTURE: n samples of an ADC channel (0-3: GP26-29, 4: the temperature)
 * at rate a second, 12 bits each in 16, by DMA; 0 or an ior */
int hw_adc_capture(uint16_t *buf, uint32_t n, int ch, uint32_t rate);
int hw_bios_type(void);             /* 0 ClockworkPi's keyboard BIOS, 0xCA JackCarterSmith's, -1 none */
bool hw_bios_clock(int64_t *utc);   /* the custom BIOS's clock, UTC seconds; false if none */
int hw_bios_clock_set(int64_t utc); /* 0, or an ior */
void hw_idle(void);                 /* a moment's rest while a word waits */
#endif
