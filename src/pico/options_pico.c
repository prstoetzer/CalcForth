/*
 * Where the Pico keeps OPTION settings (the last 4 KB sector of the flash
 * the firmware may use), and the processor speed, which is set before
 * anything else starts so that every driver works out its timing from the
 * new clock.
 *
 * The flash's end may belong to a boot loader.  Pelrun's UF2 loader, on
 * PicoCalc SD cards, keeps the top 16 KB of an RP2040's flash (and the
 * Pico W's Bluetooth keeps 8 KB of that), and writes where the program's
 * area ends into a hole in its vector table; on an RP2350 it runs the
 * program in a partition, which the address translation (QMI ATRANS)
 * shows as the program's own flash, and flash is written there through
 * the boot ROM's checked flash_op.  Without the loader, an RP2040 still
 * leaves the top 16 KB alone, in case one is installed later.
 *
 * A speed the chip cannot run at must not leave the PicoCalc unable to
 * start: the first part of each start at a changed speed runs under the
 * watchdog, with a note in RAM that a reset keeps.  If that start hangs or
 * crashes, the next one finds the note, runs at the standard speed, and
 * options.c puts the option back to the standard value and says why.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include "pico/stdlib.h"
#include "pico/bootrom.h"
#include "hardware/flash.h"
#include "hardware/sync.h"
#include "hardware/clocks.h"
#include "hardware/vreg.h"
#include "hardware/watchdog.h"
#include "forth.h"
#include "hal.h"
#include "options.h"
#include "picocalc.h"

#if PICO_RP2350
#include "hardware/structs/qmi.h"
#endif

#define STANDARD_MHZ (SYS_CLK_HZ / 1000000)
#define MAX_MHZ 250
#define TRY_MAGIC 0x43505553u   /* "SUPC" */
#define LOADER_MAGIC 0xe98cc638u /* the UF2 loader's note in the vector table */

/* the options' sector, as an address the program reads flash at */
static uintptr_t opt_addr(void) {
#if PICO_RP2040
    const uint32_t *note = (const uint32_t *)(XIP_BASE + 0x110);
    uintptr_t end = XIP_BASE + PICO_FLASH_SIZE_BYTES - 4 * FLASH_SECTOR_SIZE;
#else
    const uint32_t *note = (const uint32_t *)(XIP_BASE + 0x20);
    uint32_t base = (qmi_hw->atrans[0] & QMI_ATRANS0_BASE_BITS) >> QMI_ATRANS0_BASE_LSB;
    uint32_t size = ((qmi_hw->atrans[0] & QMI_ATRANS0_SIZE_BITS) >> QMI_ATRANS0_SIZE_LSB) * FLASH_SECTOR_SIZE;
    uint32_t room = PICO_FLASH_SIZE_BYTES - base * FLASH_SECTOR_SIZE;
    if (!size || size > room) size = room;
    uintptr_t end = XIP_BASE + size;
#endif
    if (note[0] == LOADER_MAGIC && note[1] > XIP_BASE + 512 * 1024 && note[1] < end) end = note[1];
    return (end & ~(uintptr_t)(FLASH_SECTOR_SIZE - 1)) - FLASH_SECTOR_SIZE;
}

static const opt_store_t *saved(void) { return (const opt_store_t *)opt_addr(); }
uintptr_t pico_options_addr(void) { return opt_addr(); } /* bt.c keeps pairings below it */

/* erase the sector and write its first page */
static int flash_put(uintptr_t addr, const uint8_t *page) {
    audio_core1_park(true); /* the mixer's core runs from flash too */
    int r = 0;
#if PICO_RP2350
    cflash_flags_t erase = {(CFLASH_OP_VALUE_ERASE << CFLASH_OP_LSB) | (CFLASH_SECLEVEL_VALUE_SECURE << CFLASH_SECLEVEL_LSB) |
                            (CFLASH_ASPACE_VALUE_RUNTIME << CFLASH_ASPACE_LSB)};
    cflash_flags_t program = {(CFLASH_OP_VALUE_PROGRAM << CFLASH_OP_LSB) | (CFLASH_SECLEVEL_VALUE_SECURE << CFLASH_SECLEVEL_LSB) |
                              (CFLASH_ASPACE_VALUE_RUNTIME << CFLASH_ASPACE_LSB)};
    r = rom_flash_op(erase, addr, FLASH_SECTOR_SIZE, NULL);
    if (!r) r = rom_flash_op(program, addr, FLASH_PAGE_SIZE, (uint8_t *)page);
    r = r ? ERR_WRITE_FILE : 0;
#else
    /* nothing may run from flash while it is written: no interrupts here,
     * and core 1 parked (the sound stops for a moment) */
    uint32_t irq = save_and_disable_interrupts();
    flash_range_erase(addr - XIP_BASE, FLASH_SECTOR_SIZE);
    flash_range_program(addr - XIP_BASE, page, FLASH_PAGE_SIZE);
    restore_interrupts(irq);
#endif
    audio_core1_park(false);
    return r;
}

bool hal_options_read(void *buf, size_t n) {
    if (n > sizeof(opt_store_t) || !opt_valid(saved())) return false;
    memcpy(buf, saved(), n);
    return true;
}

int hal_options_write(const void *buf, size_t n) {
    static uint8_t page[FLASH_PAGE_SIZE];
    if (n > sizeof page) return ERR_RANGE;
    memset(page, 0xFF, sizeof page);
    memcpy(page, buf, n);
    if (!memcmp(saved(), page, n)) return 0;
    int r = flash_put(opt_addr(), page);
    if (r) return r;
    return memcmp(saved(), page, n) ? ERR_WRITE_FILE : 0;
}

/* ---------------- processor speed ---------------- */
typedef struct {
    uint32_t magic, mhz, sum;
} speed_try_t;
static speed_try_t __uninitialized_ram(speed_try);
static int refused; /* MHz this start would not use */
static bool trying;

int hal_cpu_mhz(void) { return (int)((clock_get_hz(clk_sys) + 500000) / 1000000); }
int hal_cpu_mhz_standard(void) { return STANDARD_MHZ; }
int hal_cpu_mhz_max(void) { return MAX_MHZ; }
int hal_cpu_mhz_refused(void) { return refused; }

bool hal_cpu_mhz_possible(int mhz) {
    uint vco, p1, p2;
    return mhz > 0 && mhz <= MAX_MHZ && check_sys_clock_khz((uint32_t)mhz * 1000u, &vco, &p1, &p2);
}

/* a little more voltage for the faster speeds, as the Pico SDK uses for 200 MHz */
static enum vreg_voltage volts_for(int mhz) {
    if (mhz > 200) return VREG_VOLTAGE_1_20;
    if (mhz > STANDARD_MHZ && mhz > 133) return VREG_VOLTAGE_1_15;
    return VREG_VOLTAGE_DEFAULT;
}

static uint32_t try_sum(uint32_t mhz) { return (mhz * 2654435761u) ^ TRY_MAGIC; }

/* first thing in main(), before the clock's users start */
void pico_options_early(void) {
    bool warm = watchdog_caused_reboot();
    bool tried = warm && speed_try.magic == TRY_MAGIC && speed_try.sum == try_sum(speed_try.mhz);
    uint32_t tried_mhz = speed_try.mhz;
    speed_try.magic = 0;
    const opt_store_t *o = saved();
    if (!opt_valid(o)) return;
    int32_t mhz = o->val[OPT_CPU_SPEED];
    if (mhz == OPT_UNSET || mhz == STANDARD_MHZ) return;
    if (tried && tried_mhz == (uint32_t)mhz) {
        refused = (int)mhz; /* the last start at this speed never finished */
        return;
    }
    uint vco, p1, p2;
    if (mhz < 48 || mhz > MAX_MHZ || !check_sys_clock_khz((uint32_t)mhz * 1000u, &vco, &p1, &p2)) return;
    speed_try.mhz = (uint32_t)mhz;
    speed_try.sum = try_sum((uint32_t)mhz);
    speed_try.magic = TRY_MAGIC;
    trying = true;
    watchdog_enable(8000, true); /* a start that hangs is reset, and the note above remains */
    enum vreg_voltage v = volts_for((int)mhz);
    if (v != VREG_VOLTAGE_DEFAULT) {
        vreg_set_voltage(v);
        busy_wait_us_32(1000); /* let it settle */
    }
    set_sys_clock_pll(vco, p1, p2);
    /* the SDK moves the peripherals to the 48 MHz USB clock; run them from
     * the new system clock, as at the standard speed, so the screen's SPI
     * can still reach 62.5 MHz */
    clock_configure_undivided(clk_peri, 0, CLOCKS_CLK_PERI_CTRL_AUXSRC_VALUE_CLKSRC_PLL_SYS, clock_get_hz(clk_sys));
}

/* while the start-up is on trial, anything that keeps polling is alive */
void pico_options_feed(void) {
    if (trying) watchdog_update();
}

/* the start got as far as the prompt: the speed works */
void pico_options_started(void) {
    if (!trying) return;
    trying = false;
    watchdog_disable();
    speed_try.magic = 0;
}
