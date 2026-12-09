/*
 * PicoCalc audio: square-wave tones with PWM on GP26 (left) and GP27
 * (right).  Both pins are on PWM slice 5, so they share one frequency.
 *
 * SPDX-License-Identifier: MIT
 */
#include "pico/stdlib.h"
#include "hardware/pwm.h"
#include "hardware/clocks.h"
#include "hal.h"
#include "picocalc.h"

#define PIN_L 26
#define PIN_R 27

static uint slice;

void audio_init(void) {
    gpio_set_function(PIN_L, GPIO_FUNC_PWM);
    gpio_set_function(PIN_R, GPIO_FUNC_PWM);
    slice = pwm_gpio_to_slice_num(PIN_L);
    pwm_config cfg = pwm_get_default_config();
    pwm_init(slice, &cfg, true);
    pwm_set_both_levels(slice, 0, 0);
}

void hal_tone(uint32_t freq_l, uint32_t freq_r, int volume) {
    (void)freq_r;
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
