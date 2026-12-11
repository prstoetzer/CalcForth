/*
 * CalcForth host build entry point.
 *
 *   calcforth [-q] [-i] [-s shot.png] [-e "forth code"] [file.fs ...]
 *
 * Files and -e strings are processed in order; then the interpreter
 * reads standard input (interactive line editing on a terminal).
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>
#include <signal.h>
#include "forth.h"
#include "hal.h"
#include "console.h"
#include "lcd.h"
#include "options.h"

extern bool host_interactive;
void host_tty_raw(void);
bool host_screenshot(const char *path, int scale);
long host_lcd_bytes(void);
void forth_init(void);
bool forth_load_core(void);
cell forth_eval_protected(const char *s);

static const char *shot_path;
static int shot_scale = 1;

/* kill -USR1 <pid> writes <shot>-N.png at the next poll (for docs) */
static volatile sig_atomic_t shot_req;
static void on_usr1(int sig) {
    (void)sig;
    shot_req = 1;
}
void host_poll_hook(void) {
    static int n;
    if (!shot_req || !shot_path) return;
    shot_req = 0;
    char p[512];
    int len = (int)strlen(shot_path);
    if (len > 4 && !strcmp(shot_path + len - 4, ".png")) len -= 4;
    snprintf(p, sizeof p, "%.*s-%d.png", len, shot_path, n++);
    con_flush();
    host_screenshot(p, shot_scale);
}

void host_at_exit(void) {
    if (shot_path) host_screenshot(shot_path, shot_scale);
}

static void w_screenshot(void) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    con_flush();
    if (!host_screenshot(cstr_tmp(s, n), shot_scale)) forth_throw(ERR_FILE_IO);
}

static void w_lcd_bytes(void) { push((cell)host_lcd_bytes()); }

static void w_system(void) {
    cell n = pop();
    const char *s = cstr_tmp((const char *)pop(), n);
    fflush(stdout);
    push(system(s));
}

/* SOUND-RENDER ( addr frames -- ): the sample engine's next frames, as 16-bit
 * left and right pairs, made at once rather than as time passes (for tests) */
#include "sound.h"
static void w_sound_render(void) {
    cell n = pop();
    int16_t *p = (int16_t *)pop();
    if (n > 0) snd_render_manual(p, (int)n);
}

const cword_t platform_words[] = {
    {"SOUND-RENDER", w_sound_render, 0},
    {"SCREENSHOT", w_screenshot, 0},
    {"LCD-BYTES", w_lcd_bytes, 0},
    {"SYSTEM", w_system, 0},
    {0, 0, 0}};

int main(int argc, char **argv) {
    signal(SIGUSR1, on_usr1);
    bool quiet = false, force_interactive = false, stay = true;
    host_interactive = isatty(0);
    options_boot(0);
    lcd_init();
    io_init();
    con_init();
    serial_echo = true;
    options_boot(1);
    options_boot(2);
    forth_init();
    if (!forth_load_core()) return 1;
#ifdef CALCFORTH_NET
    extern void net_boot(void);
    net_boot(); /* join the network saved by WIFI-SETUP */
#endif
    int i = 1;
    for (; i < argc; i++) {
        if (!strcmp(argv[i], "-q"))
            quiet = true;
        else if (!strcmp(argv[i], "-i"))
            force_interactive = true;
        else if (!strcmp(argv[i], "-x"))
            stay = false;
        else if (!strcmp(argv[i], "-s") && i + 1 < argc)
            shot_path = argv[++i];
        else if (!strcmp(argv[i], "-z") && i + 1 < argc)
            shot_scale = atoi(argv[++i]);
        else
            break;
    }
    if (force_interactive) host_interactive = true;
    vm.quiet = !host_interactive;
    if (!quiet) {
        evaluate_cstr(".VERSION");
    }
    for (; i < argc; i++) {
        if (!strcmp(argv[i], "-e") && i + 1 < argc) {
            forth_eval_protected(argv[++i]);
        } else {
            char buf[600];
            snprintf(buf, sizeof buf, "S\" %s\" INCLUDED", argv[i]);
            forth_eval_protected(buf);
        }
    }
    if (!stay) {
        forth_flush();
        host_at_exit();
        return 0;
    }
    if (host_interactive) host_tty_raw();
    quit_loop();
}
