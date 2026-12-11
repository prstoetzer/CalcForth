/*
 * Bluetooth on the Pico 2 W (bt.c), for the words in bt_words.c: Classic
 * and Low Energy through BTstack on the CYW43439, serial links as file
 * ids (SPP, the Nordic UART service, any GATT pair of characteristics),
 * GATT reads and writes, keyboards and gamepads, and sound to headphones.
 *
 * SPDX-License-Identifier: MIT
 */
#ifndef CALCFORTH_BT_H
#define CALCFORTH_BT_H
#include <stdbool.h>
#include <stdint.h>
#include "forth.h"

#define ERR_BT_OFF (-360)     /* Bluetooth is off */
#define ERR_BT_CONNECT (-361) /* the Bluetooth connection failed */
#define ERR_BT_SERVICE (-362) /* the device does not offer that */
#define ERR_BT_GATT (-363)    /* the device refused (GATT error) */

#define BT_FOUND_MAX 20
enum { BT_SVC_HID = 1, BT_SVC_AUDIO = 2, BT_SVC_UART = 4 };
typedef struct {
    uint8_t addr[6];
    uint8_t le;        /* found by Low Energy scanning, else Classic */
    uint8_t addr_type; /* LE: 0 public, 1 random */
    int8_t rssi;
    uint8_t services;  /* BT_SVC_ bits, from its advertisement or class */
    uint32_t cod;      /* Classic: class of device */
    char name[32];
} bt_found_t;

extern const char *bt_why; /* why the last call failed, for the message */

int bt_on(void);
void bt_off(void);
bool bt_is_on(void);
void bt_set_name(const char *name);
const char *bt_name(void);
void bt_address(char out[18]);
void bt_notes(void); /* print what pairing has to say, from the main loop */
int bt_scan(uint32_t ms, void (*shown)(const bt_found_t *f));
int bt_found_count(void);
const bt_found_t *bt_found(int i);
int bt_parse_address(const char *s, int n, uint8_t addr[6]);
int bt_forget(const uint8_t *addr); /* NULL: every pairing */
void bt_report(void (*line)(const char *));
void bt_service(void); /* from net_poll */

/* serial links, as file ids */
int bt_spp_connect(const uint8_t addr[6], cell *fid);
int bt_spp_accept(uint32_t ms, cell *fid);
int bt_ble_accept(uint32_t ms, cell *fid);
bool bt_stream_timeout(cell fid, uint32_t ms);
int bt_stream_available(cell fid); /* -1 once closed and read, -2 if fid is not a Bluetooth link */

/* Low Energy devices */
int bt_le_open(const uint8_t addr[6], int *conn);
void bt_le_close(int conn);
bool bt_le_valid(int conn);
int bt_gatt_read(int conn, const char *uuid, int ulen, uint8_t *buf, int n, int *got);
int bt_gatt_write(int conn, const char *uuid, int ulen, const uint8_t *buf, int n);
int bt_gatt_serial(int conn, const char *nu, int nn, const char *wu, int wn, cell *fid);
void bt_gatt_list(int conn, void (*line)(const char *));

/* keyboards and gamepads */
int bt_hid_connect(const uint8_t addr[6]);
void bt_hid_disconnect(void);
bool bt_hid_connected(void);
uint32_t bt_pad_buttons(void);
int bt_pad_axis(int i);
int bt_pad_hat(void);

/* sound */
int bt_audio_connect(const uint8_t addr[6]);
void bt_audio_disconnect(void);
bool bt_audio_streaming(void);

/* the console */
void bt_console(bool on);
bool bt_console_connected(void);
void bt_console_byte(uint8_t b);
#endif
