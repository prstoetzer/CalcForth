/*
 * PicoCalc audio: PWM on GP26 (left) and GP27 (right), both on PWM slice 5.
 *
 * Square-wave tones (TONE, SOUND, PLAY, BEEP) set the PWM's frequency.
 * The sample engine (sound.c) runs the PWM at about 44.1 kHz instead, its
 * top value (about 2834 at 125 MHz, 3401 at 150 MHz) giving 11 bits or
 * more: two DMA channels, chained, take turns writing 256 frames of
 * levels to the slice's compare register, paced by the PWM itself, and
 * the interrupt as each finishes mixes its next 256.  The level rises from
 * nothing when the engine starts and falls when it stops, so the speakers
 * do not click.  The DMA is paced by one of its own timers, set to the
 * PWM's period, so the two keep step (the compare register takes each new
 * level at the PWM's next wrap).
 *
 * The mixing runs on the second core: core 1 takes the DMA's interrupt,
 * and sleeps between.  So music and sound effects cost the Forth program on
 * core 0 nothing but the little the engine's words take to set them up, and
 * a busy core 0 (an SD card transfer with interrupts off, say) does not
 * stall the sound.  The engine's state is shared through a spin lock
 * (hal_sound_lock), and anything that writes the flash first parks core 1
 * in RAM (audio_core1_park), since core 1 runs from flash too.  Where
 * there is no second core to start (an emulator), the interrupt stays on
 * core 0, as it was before 1.3.
 *
 * SPDX-License-Identifier: MIT
 */
#include "pico/stdlib.h"
#include "hardware/pwm.h"
#include "hardware/clocks.h"
#include "hardware/dma.h"
#include "hardware/irq.h"
#include "hardware/sync.h"
#include "pico/multicore.h"
#include "hal.h"
#include "picocalc.h"
#include "sound.h"

#define PIN_L 26
#define PIN_R 27
#define FRAMES 256

static uint slice;

void audio_init(void) {
    gpio_set_function(PIN_L, GPIO_FUNC_PWM);
    gpio_set_function(PIN_R, GPIO_FUNC_PWM);
    slice = pwm_gpio_to_slice_num(PIN_L);
    pwm_config cfg = pwm_get_default_config();
    pwm_init(slice, &cfg, true);
    pwm_set_both_levels(slice, 0, 0);
}

static volatile bool engine_on;

void hal_tone(uint32_t freq_l, uint32_t freq_r, int volume) {
    (void)freq_r;
    if (engine_on) return;   /* the sample engine has the PWM: sound.c plays tones itself */
    if (freq_l == 0 || volume <= 0) {
        pwm_set_both_levels(slice, 0, 0);
        return;
    }
    if (freq_l < 20) freq_l = 20;
    if (freq_l > 20000) freq_l = 20000;
    if (volume > 100) volume = 100;
    uint32_t sys = clock_get_hz(clk_sys);
    uint32_t div = sys / (freq_l * 65536u) + 1;
    if (div > 255) div = 255;
    uint32_t wrap = sys / (div * freq_l) - 1;
    if (wrap > 65535) wrap = 65535;
    pwm_set_clkdiv_int_frac(slice, (uint8_t)div, 0);
    pwm_set_wrap(slice, (uint16_t)wrap);
    uint32_t level = (wrap + 1) * (uint32_t)volume / 200u;
    pwm_set_both_levels(slice, (uint16_t)level, (uint16_t)level);
}

void hal_beep(void) {
    extern void music_tone(int freq, int ms);
    music_tone(880, 60);
}

/* ---------------------------------------------------------------- the sample engine */

static uint32_t bufs[2][FRAMES];
static int chans[2] = {-1, -1};
static int pacer = -1;               /* the DMA timer */
static uint32_t top;                 /* the PWM's period, in clocks */
static volatile int32_t ramp;        /* 0-65536: how far the level has risen */
static volatile bool stopping;
static int32_t ramp_step;

static void fill(int b) {
    int16_t pcm[2 * FRAMES];
    snd_render(pcm, FRAMES);
    uint32_t *out = bufs[b];
    int32_t r = ramp;
    for (int i = 0; i < FRAMES; i++) {
        if (stopping) {
            r -= ramp_step;
            if (r < 0) r = 0;
        } else if (r < 65536) {
            r += ramp_step;
            if (r > 65536) r = 65536;
        }
        uint32_t l = (uint32_t)(((int64_t)(pcm[2 * i] + 32768) * top * r) >> 32);
        uint32_t rr = (uint32_t)(((int64_t)(pcm[2 * i + 1] + 32768) * top * r) >> 32);
        out[i] = l | rr << 16;
    }
    ramp = r;
}

static spin_lock_t *engine_lock; /* the engine's state, shared by the two cores */

static void __isr dma_irq(void) {   /* on core 1, or core 0 if core 1 is not there */
    for (int b = 0; b < 2; b++) {
        int c = chans[b];
        if (c >= 0 && (dma_hw->ints1 & (1u << c))) {
            dma_hw->ints1 = 1u << c;
            dma_channel_set_read_addr((uint)c, bufs[b], false);
            uint32_t s = spin_lock_blocking(engine_lock);
            fill(b);
            spin_unlock(engine_lock, s);
        }
    }
}

/* core 1: the mixer's interrupt, and sleep; flash writes park it (multicore lockout) */
static volatile bool core1_up;
static volatile bool irq_here;   /* the mixer's interrupt stayed on core 0 */
static void core1_main(void) {
    multicore_lockout_victim_init();
    irq_add_shared_handler(DMA_IRQ_1, dma_irq, PICO_SHARED_IRQ_HANDLER_DEFAULT_ORDER_PRIORITY);
    if (!irq_here) irq_set_enabled(DMA_IRQ_1, true);
    core1_up = true;
    for (;;) __wfi();
}
static void engine_lock_setup(void) {
    if (!engine_lock) engine_lock = spin_lock_init((uint)spin_lock_claim_unused(true));
}
static void core1_start(void) {
    if (core1_up || irq_here) return;
    engine_lock_setup();
    /* the reserved bits of the FIFO's status read 0 on the chip; anything
     * else (an emulator without the second core) keeps the mixer here */
    if (!(sio_hw->fifo_st & ~0xFu)) {
        multicore_launch_core1(core1_main);
        uint64_t until = time_us_64() + 100000;
        while (!core1_up && time_us_64() < until) tight_loop_contents();
    }
    if (!core1_up) {
        irq_here = true;
        irq_add_shared_handler(DMA_IRQ_1, dma_irq, PICO_SHARED_IRQ_HANDLER_DEFAULT_ORDER_PRIORITY);
        irq_set_enabled(DMA_IRQ_1, true);
    }
}

/* before the flash is written, and after: core 1 waits in RAM meanwhile */
void audio_core1_park(bool park) {
    if (!core1_up) return;
    if (park)
        multicore_lockout_start_blocking();
    else
        multicore_lockout_end_blocking();
}

/* Bluetooth headphones (bt.c): while they play, the engine renders for
 * them, so the PWM output stays off and starting or stopping the engine
 * only notes it. */
static volatile bool bt_out;
static uint32_t bt_rate;

bool audio_bt_active(void) { return bt_out && engine_on; }

bool audio_bt_route(bool on, uint32_t rate) {
    extern void snd_output_rate(uint32_t rate);
    bool was = engine_on;
    if (was) hal_sound_stop();
    bt_out = on;
    bt_rate = rate;
    uint32_t r = 44100;
    if (was && hal_sound_start(&r)) snd_output_rate(r);
    return true;
}

bool hal_sound_start(uint32_t *rate) {
    if (engine_on) return true;
    core1_start();
    if (bt_out) {
        *rate = bt_rate;
        engine_on = true;
        return true;
    }
    int a = dma_claim_unused_channel(false), b = dma_claim_unused_channel(false);
    if (a < 0 || b < 0) {
        if (a >= 0) dma_channel_unclaim((uint)a);
        if (b >= 0) dma_channel_unclaim((uint)b);
        return false;
    }
    int t = dma_claim_unused_timer(false);
    if (t < 0) {
        dma_channel_unclaim((uint)a);
        dma_channel_unclaim((uint)b);
        return false;
    }
    chans[0] = a;
    chans[1] = b;
    pacer = t;
    uint32_t sys = clock_get_hz(clk_sys);
    top = (sys + 22050) / 44100;
    dma_timer_set_fraction((uint)pacer, 1, (uint16_t)top);   /* a request every top clocks */
    *rate = sys / top;
    ramp = 0;
    ramp_step = (int32_t)(65536 / (*rate / 50));   /* 20 ms to rise or fall */
    if (ramp_step < 1) ramp_step = 1;
    stopping = false;
    engine_on = true;
    pwm_set_clkdiv_int_frac(slice, 1, 0);
    pwm_set_wrap(slice, (uint16_t)(top - 1));
    pwm_set_both_levels(slice, 0, 0);
    for (int i = 0; i < 2; i++) {
        dma_channel_config cfg = dma_channel_get_default_config((uint)chans[i]);
        channel_config_set_transfer_data_size(&cfg, DMA_SIZE_32);
        channel_config_set_read_increment(&cfg, true);
        channel_config_set_write_increment(&cfg, false);
        channel_config_set_dreq(&cfg, dma_get_timer_dreq((uint)pacer));
        channel_config_set_chain_to(&cfg, (uint)chans[1 - i]);
        dma_channel_configure((uint)chans[i], &cfg, &pwm_hw->slice[slice].cc, bufs[i], FRAMES, false);
        dma_channel_set_irq1_enabled((uint)chans[i], true);
    }
    fill(0);
    fill(1);
    dma_channel_start((uint)chans[0]);   /* core 1 takes its interrupts */
    return true;
}

void hal_sound_stop(void) {
    if (!engine_on) return;
    if (bt_out) {
        engine_on = false;
        return;
    }
    stopping = true;
    uint64_t until = time_us_64() + 100000;
    while (ramp > 0 && time_us_64() < until) tight_loop_contents();
    for (int i = 0; i < 2; i++) dma_channel_set_irq1_enabled((uint)chans[i], false);
    /* each channel chained to itself (no chain), so that aborting one does not start the other */
    for (int i = 0; i < 2; i++) {
        uint32_t ctrl = dma_hw->ch[chans[i]].al1_ctrl;
        ctrl = (ctrl & ~DMA_CH0_CTRL_TRIG_CHAIN_TO_BITS) | ((uint)chans[i] << DMA_CH0_CTRL_TRIG_CHAIN_TO_LSB);
        dma_hw->ch[chans[i]].al1_ctrl = ctrl;
    }
    for (int i = 0; i < 2; i++) {
        dma_channel_abort((uint)chans[i]);
        dma_hw->ints1 = 1u << chans[i];
        dma_channel_unclaim((uint)chans[i]);
        chans[i] = -1;
    }
    dma_timer_unclaim((uint)pacer);
    pacer = -1;
    pwm_set_both_levels(slice, 0, 0);
    engine_on = false;
}

uint32_t hal_sound_lock(void) {
    engine_lock_setup();
    return spin_lock_blocking(engine_lock);
}
void hal_sound_unlock(uint32_t saved) { spin_unlock(engine_lock, saved); }
