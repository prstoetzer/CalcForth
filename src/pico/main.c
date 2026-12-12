/*
 * CalcForth for the ClockworkPi PicoCalc -- firmware entry point.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include "pico/stdlib.h"
#include "hardware/clocks.h"
#include "hardware/sync.h"
#include "forth.h"
#include "hal.h"
#include "console.h"
#include "lcd.h"
#include "picocalc.h"
#include "options.h"

void forth_init(void);
bool forth_load_core(void);
cell forth_eval_protected(const char *s);
void pico_hal_init(void);
void sys_seed_random(uint32_t s);
extern char __scratch_x_start__, __scratch_x_end__, __HeapLimit;
void pico_options_early(void);
void pico_options_started(void);
#ifdef CALCFORTH_NET
void net_boot(void);
#endif

static void banner(bool psram) {
    char buf[96];
    forth_puts("\033[1;36mCalcForth " CALCFORTH_VERSION "\033[0m for the ClockworkPi PicoCalc");
    forth_cr();
#if PICO_RP2350
    const char *chip = "RP2350";
#else
    const char *chip = "RP2040";
#endif
    snprintf(buf, sizeof buf, "%s %lu MHz, %lu KB dictionary free", chip,
             (unsigned long)(clock_get_hz(clk_sys) / 1000000u), (unsigned long)((vm.dict_end - vm.here) / 1024));
    forth_puts(buf);
    forth_cr();
    if (psram) {
        snprintf(buf, sizeof buf, "PSRAM %lu MB", (unsigned long)(hal_psram_size() >> 20));
        forth_puts(buf);
    } else
        forth_puts("No PSRAM found (.PSRAM says why)");
    forth_cr();
    if (fs_ready()) {
        uint64_t fr, tot;
        const char *lab = fs_label();
        if (!fs_free(&fr, &tot)) {
            snprintf(buf, sizeof buf, "SD card %s%s%lu MB free", lab && *lab ? lab : "", lab && *lab ? ": " : "",
                     (unsigned long)(fr >> 20));
            forth_puts(buf);
            forth_cr();
        }
    } else {
        forth_puts("No SD card");
        forth_cr();
    }
    if (!kbd_wait(2000)) {
        forth_puts("Keyboard controller not answering: switch the");
        forth_cr();
        forth_puts("PicoCalc off and on.  .KBD shows more.");
        forth_cr();
    }
    options_boot(2); /* lights, sound and serial ports, now the keyboard controller answers */
    forth_puts("Type HELP for a quick tour.");
    forth_cr();
}

static void autoexec(void) {
    /* hold any key on the keyboard during start-up to skip autoexec.fs */
    bool skip = false;
    uint64_t end = time_us_64() + 300000;
    while (time_us_64() < end) {
        hal_poll();
        if (kbd_any_down()) skip = true;
    }
    if (skip) {
        io_flush_input();
        forth_puts("autoexec skipped");
        forth_cr();
        return;
    }
    if (!fs_ready()) return;
    fs_stat_t st;
    if (!fs_stat("/forth", &st) && st.exists && st.is_dir) fs_chdir("/forth");
    if (!fs_stat("autoexec.fs", &st) && st.exists && !st.is_dir) forth_eval_protected("INCLUDE autoexec.fs");
}

int main(void) {
    /* boot loaders may hand over with interrupts masked */
    __asm volatile("cpsie i" ::: "memory");
    pico_options_early(); /* OPTION CPU-SPEED: before anything works out its timing from the clock */
    stdio_init_all();
    options_boot(0); /* the saved time zone (REBOOT's, if any, replaces it next) */
    pico_hal_init();
    serial_init();
    lcd_init();
    io_init();
    con_init();
    options_boot(1); /* the screen's options */
    sd_pins_init();
    kbd_init();
    audio_init();
    bool psram = psram_init();
    forth_init();
    /* The C stack starts at the top of SCRATCH_Y and may grow through an
     * empty SCRATCH_X; on the RP2350 the linker also keeps the 16 KB
     * below that free (HEAP_LIMIT in CMakeLists.txt). */
    uintptr_t stack_floor = (uintptr_t)&__scratch_x_end__;
#if PICO_RP2350 || defined(CALCFORTH_NET)
    if (&__scratch_x_end__ == &__scratch_x_start__) stack_floor = (uintptr_t)&__HeapLimit;
#endif
    vm.cstack_limit = (uint8_t *)(stack_floor + 768);
    bool core_ok = forth_load_core(); /* first, so the banner counts what is really free */
    banner(psram);
    if (!core_ok) forth_puts("core.fs failed to load\n");
    sys_seed_random((uint32_t)time_us_64() ^ ((uint32_t)hal_adc_read(4) << 16));
    if (!hal_time_valid()) { /* no time kept across a REBOOT: the custom keyboard BIOS's clock, if it has one */
        int64_t t;
        if (kbd_rtc_get(&t)) hal_set_utc_us(t * 1000000);
    }
    fault_init();
#ifdef CALCFORTH_NET
    net_boot(); /* join the network saved by WIFI-SETUP, in the background */
#endif
    pico_options_started(); /* the processor's speed has worked */
    autoexec();
    quit_loop();
}
