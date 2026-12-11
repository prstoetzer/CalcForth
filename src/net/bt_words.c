/*
 * The Bluetooth words (Pico 2 W): bt.c does the work.
 *
 *   BT-ON BT-OFF BT? .BT BT-NAME BT-NAME@ BT-ADDRESS
 *   BT-SCAN .BT-FOUND #BT-FOUND BT-FOUND BT-FOUND-NAME BT-FOUND-LE?
 *   BT-FORGET BT-FORGET-ALL
 *   BT-SPP-CONNECT BT-SPP-ACCEPT BT-BLE-ACCEPT BT-TIMEOUT BT-AVAILABLE
 *   BT-LE-OPEN BT-LE-CLOSE .BT-GATT BT-GATT-READ BT-GATT-WRITE
 *   BT-BLE-SERIAL BT-GATT-SERIAL
 *   BT-HID-CONNECT BT-HID-OFF BT-HID? BT-PAD BT-PAD-AXIS BT-PAD-HAT
 *   BT-AUDIO-CONNECT BT-AUDIO-OFF BT-AUDIO?   BT-CONSOLE
 *
 * SPDX-License-Identifier: MIT
 */
#if CALCFORTH_BT
#include <stdio.h>
#include <string.h>
#include "forth.h"
#include "hal.h"
#include "hw.h"
#include "bt.h"

static void check(int r) {
    if (!r) return;
    if (bt_why) forth_throw_msg(r, bt_why);
    forth_throw(r);
}

static void addr_arg(uint8_t a[6]) { /* ( c-addr u -- ) */
    cell n = pop();
    const char *s = (const char *)pop();
    if (!bt_parse_address(s, (int)n, a)) forth_throw_msg(ERR_RANGE, "a Bluetooth address looks like 12:34:56:78:9A:BC");
}

static void w_bt_on(void) { check(bt_on()); }
static void w_bt_off(void) { bt_off(); }
static void w_bt_q(void) { push(FLAG(bt_is_on())); }

static void line(const char *s) {
    forth_puts(s);
    forth_cr();
}
static void w_dot_bt(void) { bt_report(line); }

static void w_bt_name(void) { /* ( c-addr u -- ) */
    cell n = pop();
    const char *s = (const char *)pop();
    char b[32];
    if (n < 1 || n > 31) forth_throw_msg(ERR_RANGE, "a name of 1 to 31 characters");
    memcpy(b, s, (size_t)n);
    b[n] = 0;
    bt_set_name(b);
}
static void w_bt_name_fetch(void) {
    const char *s = bt_name();
    push((cell)s);
    push((cell)strlen(s));
}
static void w_bt_address(void) {
    static char a[18];
    if (!bt_is_on()) forth_throw_msg(ERR_BT_OFF, "Bluetooth is off (BT-ON starts it)");
    bt_address(a);
    push((cell)a);
    push(17);
}

/* ---- scanning */
static void shown(const bt_found_t *f) {
    char b[96];
    static const char hex[] = "0123456789ABCDEF";
    char a[18];
    for (int i = 0; i < 6; i++) {
        a[3 * i] = hex[f->addr[i] >> 4];
        a[3 * i + 1] = hex[f->addr[i] & 15];
        a[3 * i + 2] = i < 5 ? ':' : 0;
    }
    snprintf(b, sizeof b, "%2d %s %s %4d %s%s%s%s", (int)(f - bt_found(0)), a,
             f->le ? "LE " : "BR ", f->rssi, f->name[0] ? f->name : "(no name)",
             f->services & BT_SVC_HID ? " [HID]" : "", f->services & BT_SVC_AUDIO ? " [audio]" : "",
             f->services & BT_SVC_UART ? " [serial]" : "");
    line(b);
}
static void w_bt_scan(void) { /* ( ms -- n ) */
    cell ms = pop();
    if (ms < 1 || ms > 60000) forth_throw_msg(ERR_RANGE, "1 to 60000 ms");
    check(bt_scan((uint32_t)ms, NULL));
    push(bt_found_count());
}
static void w_dot_bt_found(void) {
    for (int i = 0; i < bt_found_count(); i++) shown(bt_found(i));
}
static void w_num_bt_found(void) { push(bt_found_count()); }
static const bt_found_t *found_arg(void) {
    cell i = pop();
    const bt_found_t *f = bt_found((int)i);
    if (!f) forth_throw_msg(ERR_RANGE, "no such device in BT-SCAN's list");
    return f;
}
static void w_bt_found(void) { /* ( i -- c-addr u ) */
    static char a[18];
    const bt_found_t *f = found_arg();
    snprintf(a, sizeof a, "%02X:%02X:%02X:%02X:%02X:%02X", f->addr[0], f->addr[1], f->addr[2], f->addr[3], f->addr[4],
             f->addr[5]);
    push((cell)a);
    push(17);
}
static void w_bt_found_name(void) { /* ( i -- c-addr u ) */
    const bt_found_t *f = found_arg();
    push((cell)f->name);
    push((cell)strlen(f->name));
}
static void w_bt_found_le(void) { push(FLAG(found_arg()->le)); } /* ( i -- flag ) */
static void w_bt_forget(void) {
    uint8_t a[6];
    addr_arg(a);
    check(bt_forget(a));
}
static void w_bt_forget_all(void) { check(bt_forget(NULL)); }

/* ---- serial links */
static void w_bt_spp_connect(void) { /* ( c-addr u -- fileid ior ) */
    uint8_t a[6];
    addr_arg(a);
    cell fid = 0;
    int r = bt_spp_connect(a, &fid);
    if (r && bt_why) forth_ior_msg(r, bt_why);
    push(fid);
    push(r);
}
static void accept_word(int (*fn)(uint32_t, cell *)) { /* ( ms -- fileid ior ) */
    cell ms = pop(), fid = 0;
    int r = fn(ms < 0 ? 0 : (uint32_t)ms, &fid);
    if (r && bt_why) forth_ior_msg(r, bt_why);
    push(fid);
    push(r);
}
static void w_bt_spp_accept(void) { accept_word(bt_spp_accept); }
static void w_bt_ble_accept(void) { accept_word(bt_ble_accept); }
static void w_bt_timeout(void) { /* ( ms fileid -- ) */
    cell fid = pop(), ms = pop();
    if (!bt_stream_timeout(fid, ms < 0 ? 0 : (uint32_t)ms)) forth_throw_msg(ERR_RANGE, "that is not a Bluetooth link");
}
static void w_bt_available(void) { /* ( fileid -- n ) */
    int n = bt_stream_available(pop());
    if (n < -1) forth_throw_msg(ERR_RANGE, "that is not a Bluetooth link");
    push(n);
}

/* ---- LE devices */
static void w_bt_le_open(void) { /* ( c-addr u -- conn ior ) */
    uint8_t a[6];
    addr_arg(a);
    int conn = 0, r = bt_le_open(a, &conn);
    if (r && bt_why) forth_ior_msg(r, bt_why);
    push(conn);
    push(r);
}
static int conn_arg(void) {
    cell c = pop();
    if (!bt_le_valid((int)c)) forth_throw_msg(ERR_RANGE, "that is not a device from BT-LE-OPEN");
    return (int)c;
}
static void w_bt_le_close(void) { bt_le_close(conn_arg()); }
static void w_dot_bt_gatt(void) { bt_gatt_list(conn_arg(), line); }
static void w_bt_gatt_read(void) { /* ( c-addr u uuid-addr uuid-u conn -- u2 ior ) */
    int conn = conn_arg();
    cell un = pop();
    const char *u = (const char *)pop();
    cell n = pop();
    uint8_t *buf = (uint8_t *)pop();
    int got = 0, r = bt_gatt_read(conn, u, (int)un, buf, n < 0 ? 0 : (int)n, &got);
    if (r && bt_why) forth_ior_msg(r, bt_why);
    push(got);
    push(r);
}
static void w_bt_gatt_write(void) { /* ( c-addr u uuid-addr uuid-u conn -- ior ) */
    int conn = conn_arg();
    cell un = pop();
    const char *u = (const char *)pop();
    cell n = pop();
    const uint8_t *buf = (const uint8_t *)pop();
    int r = bt_gatt_write(conn, u, (int)un, buf, n < 0 ? 0 : (int)n);
    if (r && bt_why) forth_ior_msg(r, bt_why);
    push(r);
}
static void serial_word(bool named) {
    int conn = conn_arg();
    const char *nu = NULL, *wu = NULL;
    cell nn = 0, wn = 0;
    if (named) {
        wn = pop();
        wu = (const char *)pop();
        nn = pop();
        nu = (const char *)pop();
    }
    cell fid = 0;
    int r = bt_gatt_serial(conn, nu, (int)nn, wu, (int)wn, &fid);
    if (r && bt_why) forth_ior_msg(r, bt_why);
    push(fid);
    push(r);
}
static void w_bt_ble_serial(void) { serial_word(false); }  /* ( conn -- fileid ior ) */
static void w_bt_gatt_serial(void) { serial_word(true); }  /* ( n-addr n-u w-addr w-u conn -- fileid ior ) */

/* ---- keyboards and gamepads */
static void w_bt_hid_connect(void) {
    uint8_t a[6];
    addr_arg(a);
    check(bt_hid_connect(a));
}
static void w_bt_hid_off(void) { bt_hid_disconnect(); }
static void w_bt_hid_q(void) { push(FLAG(bt_hid_connected())); }
static void w_bt_pad(void) { push((cell)bt_pad_buttons()); }
static void w_bt_pad_axis(void) {
    cell i = pop();
    if (i < 0 || i > 5) forth_throw_msg(ERR_RANGE, "axes 0 to 5: X Y Z RX RY RZ");
    push(bt_pad_axis((int)i));
}
static void w_bt_pad_hat(void) { push(bt_pad_hat()); }

/* ---- sound */
static void w_bt_audio_connect(void) {
    uint8_t a[6];
    addr_arg(a);
    check(bt_audio_connect(a));
}
static void w_bt_audio_off(void) { bt_audio_disconnect(); }
static void w_bt_audio_q(void) { push(FLAG(bt_audio_streaming())); }

static void w_bt_console(void) {
    bool on = pop() != 0;
    if (on && !bt_is_on()) forth_throw_msg(ERR_BT_OFF, "Bluetooth is off (BT-ON starts it)");
    bt_console(on);
}

const cword_t bt_words[] = {
    {"BT-ON", w_bt_on, 0},
    {"BT-OFF", w_bt_off, 0},
    {"BT?", w_bt_q, 0},
    {".BT", w_dot_bt, 0},
    {"BT-NAME", w_bt_name, 0},
    {"BT-NAME@", w_bt_name_fetch, 0},
    {"BT-ADDRESS", w_bt_address, 0},
    {"BT-SCAN", w_bt_scan, 0},
    {".BT-FOUND", w_dot_bt_found, 0},
    {"#BT-FOUND", w_num_bt_found, 0},
    {"BT-FOUND", w_bt_found, 0},
    {"BT-FOUND-NAME", w_bt_found_name, 0},
    {"BT-FOUND-LE?", w_bt_found_le, 0},
    {"BT-FORGET", w_bt_forget, 0},
    {"BT-FORGET-ALL", w_bt_forget_all, 0},
    {"BT-SPP-CONNECT", w_bt_spp_connect, 0},
    {"BT-SPP-ACCEPT", w_bt_spp_accept, 0},
    {"BT-BLE-ACCEPT", w_bt_ble_accept, 0},
    {"BT-TIMEOUT", w_bt_timeout, 0},
    {"BT-AVAILABLE", w_bt_available, 0},
    {"BT-LE-OPEN", w_bt_le_open, 0},
    {"BT-LE-CLOSE", w_bt_le_close, 0},
    {".BT-GATT", w_dot_bt_gatt, 0},
    {"BT-GATT-READ", w_bt_gatt_read, 0},
    {"BT-GATT-WRITE", w_bt_gatt_write, 0},
    {"BT-BLE-SERIAL", w_bt_ble_serial, 0},
    {"BT-GATT-SERIAL", w_bt_gatt_serial, 0},
    {"BT-HID-CONNECT", w_bt_hid_connect, 0},
    {"BT-HID-OFF", w_bt_hid_off, 0},
    {"BT-HID?", w_bt_hid_q, 0},
    {"BT-PAD", w_bt_pad, 0},
    {"BT-PAD-AXIS", w_bt_pad_axis, 0},
    {"BT-PAD-HAT", w_bt_pad_hat, 0},
    {"BT-AUDIO-CONNECT", w_bt_audio_connect, 0},
    {"BT-AUDIO-OFF", w_bt_audio_off, 0},
    {"BT-AUDIO?", w_bt_audio_q, 0},
    {"BT-CONSOLE", w_bt_console, 0},
    {NULL, NULL, 0}};
#endif
