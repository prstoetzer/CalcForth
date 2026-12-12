/*
 * Bluetooth on the Pico 2 W's CYW43439, through BTstack: Classic and Low
 * Energy at once.
 *
 *   serial links  SPP (RFCOMM) in and out, the Nordic UART service as a
 *                 peripheral (phone terminal apps) and as a central (NUS
 *                 and HM-10 modules, or any pair of characteristics); each
 *                 link is a file id, as a UART or a TCP connection is
 *   LE devices    connect, list the services and characteristics, read
 *                 and write them by UUID
 *   HID host      keyboards type into the console; gamepads' buttons,
 *                 axes and hat are words; Classic and LE (HID over GATT)
 *   A2DP source   the sound engine's output, SBC-coded, to headphones
 *                 and speakers instead of the PicoCalc's own
 *   console       BT-CONSOLE shares the console with an SPP or NUS link,
 *                 as TELNET-ON does with a telnet client
 *
 * BTstack runs in the radio driver's async context, which is polled:
 * net_poll calls cyw43_arch_poll, so every callback here runs in the main
 * loop, from hal_poll.  Words wait by polling.  Memory comes from malloc
 * (HAVE_MALLOC), so Bluetooth uses little RAM until it is on.
 *
 * Pairings (link keys, LE bonds) are kept in two flash sectors just below
 * OPTION's (options_pico.c), written through the boot ROM as OPTION's are,
 * so they stay inside the program's own partition under a UF2 loader.
 *
 * SPDX-License-Identifier: MIT
 */
#if CALCFORTH_BT
#include <stdarg.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "btstack.h"
#include "pico/cyw43_arch.h"
#include "pico/bootrom.h"
#include "pico/btstack_run_loop_async_context.h"
#include "pico/btstack_hci_transport_cyw43.h"
#include "hardware/flash.h"
#include "hardware/sync.h"
#include "btstack_tlv_flash_bank.h"
#include "btstack_tlv_none.h"
#include "ble/le_device_db_tlv.h"
#include "classic/btstack_link_key_db_tlv.h"
#include "classic/btstack_sbc_bluedroid.h"
#include "ble/gatt-service/nordic_spp_service_server.h"
#include "ble/gatt-service/hids_host.h"
#include "cf_gatt.h"
#include "forth.h"
#include "kbdlayout.h"
#include "hal.h"
#include "hw.h"
#include "net.h"
#include "sound.h"
#include "bt.h"

extern bool remote_console; /* io.c: console output goes to the links too */
bool telnet_connected(void);
int net_radio_on(void);
uintptr_t pico_options_addr(void);
bool audio_bt_route(bool on, uint32_t rate);
bool audio_bt_active(void);

#define TAG32(a, b, c, d) ((uint32_t)(a) << 24 | (uint32_t)(b) << 16 | (uint32_t)(c) << 8 | (uint32_t)(d))

const char *bt_why;
static char why[100];
static int fail(int code, const char *fmt, ...) {
    va_list ap;
    va_start(ap, fmt);
    vsnprintf(why, sizeof why, fmt, ap);
    va_end(ap);
    bt_why = why;
    return code;
}

static volatile int hci_state = HCI_STATE_OFF;
bool bt_is_on(void) { return hci_state == HCI_STATE_WORKING; }

/* wait, polling, until *done, a timeout (0: none) or Ctrl+C / Brk */
static int wait_for(volatile bool *done, uint32_t ms) {
    uint64_t end = ms ? hal_us() + (uint64_t)ms * 1000u : 0;
    while (!*done) {
        hal_poll();
        bt_notes();
        if (vm.break_flag) {
            vm.break_flag = 0;
            return ERR_INTERRUPT;
        }
        if (!bt_is_on()) return fail(ERR_BT_OFF, "Bluetooth went off");
        if (end && hal_us() >= end) return ERR_HW_TIMEOUT;
    }
    return 0;
}

/* ---------------------------------------------------------------- notes */
/* What pairing has to say comes in callbacks; it is printed from the main
 * loop (at the prompt, and while a Bluetooth word waits). */
static char notes[4][96];
static int nnotes;

static void note(const char *fmt, ...) {
    if (nnotes >= 4) return;
    va_list ap;
    va_start(ap, fmt);
    vsnprintf(notes[nnotes++], sizeof notes[0], fmt, ap);
    va_end(ap);
}

void bt_notes(void) {
    if (!nnotes) return;
    int n = nnotes;
    nnotes = 0;
    if (vm.out_col) forth_cr();
    for (int i = 0; i < n; i++) {
        forth_puts(notes[i]);
        forth_cr();
    }
}

/* ---------------------------------------------------------------- pairings in flash */
#define BANK FLASH_SECTOR_SIZE
static bool flash_ok; /* the two sectors are clear of the program */
static btstack_tlv_flash_bank_t tlv_bank;

static uintptr_t bank_addr(int bank) { return pico_options_addr() - (uintptr_t)(2 - bank) * BANK; }

static int flash_err;   /* the boot ROM's answer to the last write that failed, or 0 */

static void flash_op(bool erase, uintptr_t addr, uint8_t *page) {
    cflash_flags_t f = {((erase ? CFLASH_OP_VALUE_ERASE : CFLASH_OP_VALUE_PROGRAM) << CFLASH_OP_LSB) |
                        (CFLASH_SECLEVEL_VALUE_SECURE << CFLASH_SECLEVEL_LSB) |
                        (CFLASH_ASPACE_VALUE_RUNTIME << CFLASH_ASPACE_LSB)};
    /* nothing may run from flash meanwhile: no interrupts, and the mixer's core parked */
    extern void audio_core1_park(bool park);
    audio_core1_park(true);
    uint32_t irq = save_and_disable_interrupts();
    int r = rom_flash_op(f, addr, erase ? BANK : FLASH_PAGE_SIZE, page);
    restore_interrupts(irq);
    audio_core1_park(false);
    /* a programmed page must read back as written: .BT says if pairings are not being saved */
    if (!r && !erase && memcmp((const void *)addr, page, FLASH_PAGE_SIZE)) r = -1;
    if (r) flash_err = r;
}

static uint32_t fb_size(void *c) {
    (void)c;
    return BANK;
}
static uint32_t fb_alignment(void *c) {
    (void)c;
    return 1;
}
static void fb_erase(void *c, int bank) {
    (void)c;
    if (flash_ok && bank >= 0 && bank < 2) flash_op(true, bank_addr(bank), NULL);
}
static void fb_read(void *c, int bank, uint32_t off, uint8_t *buf, uint32_t n) {
    (void)c;
    if (bank < 0 || bank > 1 || off + n > BANK) return;
    memcpy(buf, (const void *)(bank_addr(bank) + off), n);
}
static void fb_write(void *c, int bank, uint32_t off, const uint8_t *data, uint32_t n) {
    (void)c;
    static uint8_t page[FLASH_PAGE_SIZE];
    if (!flash_ok || bank < 0 || bank > 1 || off + n > BANK) return;
    while (n) {
        uint32_t start = off & ~(uint32_t)(FLASH_PAGE_SIZE - 1), at = off - start;
        uint32_t k = FLASH_PAGE_SIZE - at;
        if (k > n) k = n;
        memcpy(page, (const void *)(bank_addr(bank) + start), FLASH_PAGE_SIZE);
        memcpy(page + at, data, k);
        flash_op(false, bank_addr(bank) + start, page);
        off += k, data += k, n -= k;
    }
}
static const hal_flash_bank_t flash_bank = {fb_size, fb_alignment, fb_erase, fb_read, fb_write};

static const btstack_tlv_t *tlv;
static void *tlv_ctx;

static void tlv_setup(void) {
    extern char __flash_binary_end;
    flash_ok = (uintptr_t)&__flash_binary_end <= bank_addr(0);
    if (flash_ok) {
        tlv = btstack_tlv_flash_bank_init_instance(&tlv_bank, &flash_bank, NULL);
        tlv_ctx = &tlv_bank;
    } else {
        tlv = btstack_tlv_none_init_instance();
        tlv_ctx = NULL;
    }
    btstack_tlv_set_instance(tlv, tlv_ctx);
    hci_set_link_key_db(btstack_link_key_db_tlv_get_instance(tlv, tlv_ctx));
    le_device_db_tlv_configure(tlv, tlv_ctx);
}

/* ---------------------------------------------------------------- start-up */
/* The radio driver calls this when it starts (cyw43_arch_init): BTstack
 * is made ready, but the Bluetooth part of the chip stays off until BT-ON. */
bool btstack_cyw43_init(async_context_t *context) {
    btstack_memory_init();
    btstack_run_loop_init(btstack_run_loop_async_context_get_instance(context));
    hci_init(hci_transport_cyw43_instance(), NULL);
    return true;
}

void btstack_cyw43_deinit(async_context_t *context) {
    (void)context;
    hci_power_control(HCI_POWER_OFF);
    hci_close();
    btstack_run_loop_async_context_deinit();
    btstack_run_loop_deinit();
    btstack_memory_deinit();
}

/* ---------------------------------------------------------------- devices found */
static bt_found_t found[BT_FOUND_MAX];
static int nfound;
static bool scanning;
static volatile bool inquiry_done;

int bt_found_count(void) { return nfound; }
const bt_found_t *bt_found(int i) { return i >= 0 && i < nfound ? &found[i] : NULL; }

static bt_found_t *found_entry(const bd_addr_t a, bool le) {
    for (int i = 0; i < nfound; i++)
        if (!memcmp(found[i].addr, a, 6)) return &found[i];
    if (nfound >= BT_FOUND_MAX) return NULL;
    bt_found_t *f = &found[nfound++];
    memset(f, 0, sizeof *f);
    memcpy(f->addr, a, 6);
    f->le = le;
    return f;
}

static const uint8_t nus_uuid[16] = {0x6E, 0x40, 0x00, 0x01, 0xB5, 0xA3, 0xF3, 0x93,
                                     0xE0, 0xA9, 0xE5, 0x0E, 0x24, 0xDC, 0xCA, 0x9E};

static void advert(const uint8_t *p) {
    bd_addr_t a;
    gap_event_advertising_report_get_address(p, a);
    bt_found_t *f = found_entry(a, true);
    if (!f) return;
    f->le = true;
    f->addr_type = gap_event_advertising_report_get_address_type(p);
    f->rssi = (int8_t)gap_event_advertising_report_get_rssi(p);
    ad_context_t it;
    const uint8_t *d = gap_event_advertising_report_get_data(p);
    for (ad_iterator_init(&it, gap_event_advertising_report_get_data_length(p), d); ad_iterator_has_more(&it);
         ad_iterator_next(&it)) {
        uint8_t type = ad_iterator_get_data_type(&it), len = ad_iterator_get_data_len(&it);
        const uint8_t *v = ad_iterator_get_data(&it);
        if (type == BLUETOOTH_DATA_TYPE_COMPLETE_LOCAL_NAME || (type == BLUETOOTH_DATA_TYPE_SHORTENED_LOCAL_NAME && !f->name[0])) {
            int k = len < (int)sizeof f->name - 1 ? len : (int)sizeof f->name - 1;
            memcpy(f->name, v, (size_t)k);
            f->name[k] = 0;
        } else if (type == BLUETOOTH_DATA_TYPE_COMPLETE_LIST_OF_16_BIT_SERVICE_CLASS_UUIDS ||
                   type == BLUETOOTH_DATA_TYPE_INCOMPLETE_LIST_OF_16_BIT_SERVICE_CLASS_UUIDS) {
            for (int i = 0; i + 1 < len; i += 2) {
                uint16_t u = little_endian_read_16(v, i);
                if (u == ORG_BLUETOOTH_SERVICE_HUMAN_INTERFACE_DEVICE) f->services |= BT_SVC_HID;
                if (u == 0xFFE0) f->services |= BT_SVC_UART; /* HM-10 */
            }
        } else if (type == BLUETOOTH_DATA_TYPE_COMPLETE_LIST_OF_128_BIT_SERVICE_CLASS_UUIDS ||
                   type == BLUETOOTH_DATA_TYPE_INCOMPLETE_LIST_OF_128_BIT_SERVICE_CLASS_UUIDS) {
            for (int i = 0; i + 15 < len; i += 16) {
                uint8_t u[16];
                reverse_128(v + i, u);
                if (!memcmp(u, nus_uuid, 16)) f->services |= BT_SVC_UART;
            }
        } else if (type == BLUETOOTH_DATA_TYPE_APPEARANCE && len >= 2) {
            uint16_t ap = little_endian_read_16(v, 0);
            if ((ap >> 6) == 0x0F) f->services |= BT_SVC_HID; /* the HID appearances, 0x03C0 on */
        }
    }
}

static void inquiry_result(const uint8_t *p) {
    bd_addr_t a;
    gap_event_inquiry_result_get_bd_addr(p, a);
    bt_found_t *f = found_entry(a, false);
    if (!f) return;
    f->le = false;
    f->cod = gap_event_inquiry_result_get_class_of_device(p);
    if (gap_event_inquiry_result_get_rssi_available(p)) f->rssi = (int8_t)gap_event_inquiry_result_get_rssi(p);
    int major = (f->cod >> 8) & 0x1F;
    if (major == 0x05) f->services |= BT_SVC_HID;   /* peripheral */
    if (major == 0x04) f->services |= BT_SVC_AUDIO; /* audio/video */
    if (gap_event_inquiry_result_get_name_available(p)) {
        int k = gap_event_inquiry_result_get_name_len(p);
        if (k > (int)sizeof f->name - 1) k = (int)sizeof f->name - 1;
        memcpy(f->name, gap_event_inquiry_result_get_name(p), (size_t)k);
        f->name[k] = 0;
    }
}

int bt_parse_address(const char *s, int n, uint8_t addr[6]) {
    char b[24];
    while (n > 0 && *s == ' ') s++, n--;
    while (n > 0 && s[n - 1] == ' ') n--;
    if (n < 12 || n > 17) return 0;
    memcpy(b, s, (size_t)n);
    b[n] = 0;
    return sscanf_bd_addr(b, addr);
}

/* the LE address type to use: as it was found, else public */
static bd_addr_type_t le_type(const uint8_t addr[6]) {
    for (int i = 0; i < nfound; i++)
        if (!memcmp(found[i].addr, addr, 6) && found[i].le) return (bd_addr_type_t)found[i].addr_type;
    return BD_ADDR_TYPE_LE_PUBLIC;
}
static bool found_le(const uint8_t addr[6]) {
    for (int i = 0; i < nfound; i++)
        if (!memcmp(found[i].addr, addr, 6)) return found[i].le;
    return false;
}

/* ---------------------------------------------------------------- the rest of this file's parts */
static void le_connected(const uint8_t *p);
static void le_gone(hci_con_handle_t con);
static void le_secured(hci_con_handle_t con, uint8_t status);
static void streams_gone(hci_con_handle_t con);
static void setup_serial(void);
static void setup_hid(void);
static void setup_audio(void);
static void hid_reconnect_all(void);
static void advertise(bool force);
static void streams_close_all(void);

/* ---------------------------------------------------------------- events */
static btstack_packet_callback_registration_t hci_cb, sm_cb;

static void hci_handler(uint8_t type, uint16_t channel, uint8_t *p, uint16_t size) {
    (void)channel, (void)size;
    if (type != HCI_EVENT_PACKET) return;
    bd_addr_t a;
    switch (hci_event_packet_get_type(p)) {
    case BTSTACK_EVENT_STATE:
        hci_state = btstack_event_state_get_state(p);
        break;
    case HCI_EVENT_PIN_CODE_REQUEST: /* an old device: the usual PIN */
        hci_event_pin_code_request_get_bd_addr(p, a);
        gap_pin_code_response(a, "0000");
        note("Bluetooth: %s asked for a PIN, and was given 0000", bd_addr_to_str(a));
        break;
    case HCI_EVENT_USER_CONFIRMATION_REQUEST:
        hci_event_user_confirmation_request_get_bd_addr(p, a);
        gap_ssp_confirmation_response(a);
        note("Bluetooth: pairing with %s, number %06lu", bd_addr_to_str(a),
             (unsigned long)hci_event_user_confirmation_request_get_numeric_value(p));
        break;
    case HCI_EVENT_USER_PASSKEY_NOTIFICATION:
        note("Bluetooth: type %06lu and Enter on the keyboard to pair it",
             (unsigned long)hci_event_user_passkey_notification_get_numeric_value(p));
        break;
    case HCI_EVENT_SIMPLE_PAIRING_COMPLETE:
        hci_event_simple_pairing_complete_get_bd_addr(p, a);
        if (hci_event_simple_pairing_complete_get_status(p))
            note("Bluetooth: pairing with %s failed", bd_addr_to_str(a));
        else
            note("Bluetooth: paired with %s", bd_addr_to_str(a));
        break;
    case GAP_EVENT_INQUIRY_RESULT:
        if (scanning) inquiry_result(p);
        break;
    case GAP_EVENT_INQUIRY_COMPLETE:
        inquiry_done = true;
        break;
    case GAP_EVENT_ADVERTISING_REPORT:
        if (scanning) advert(p);
        break;
    case HCI_EVENT_META_GAP:
        if (hci_event_gap_meta_get_subevent_code(p) == GAP_SUBEVENT_LE_CONNECTION_COMPLETE) le_connected(p);
        break;
    case HCI_EVENT_DISCONNECTION_COMPLETE: {
        hci_con_handle_t con = hci_event_disconnection_complete_get_connection_handle(p);
        streams_gone(con);
        le_gone(con);
        break;
    }
    default:
        break;
    }
}

static void sm_handler(uint8_t type, uint16_t channel, uint8_t *p, uint16_t size) {
    (void)channel, (void)size;
    if (type != HCI_EVENT_PACKET) return;
    switch (hci_event_packet_get_type(p)) {
    case SM_EVENT_JUST_WORKS_REQUEST:
        sm_just_works_confirm(sm_event_just_works_request_get_handle(p));
        break;
    case SM_EVENT_NUMERIC_COMPARISON_REQUEST:
        note("Bluetooth: pairing, number %06lu", (unsigned long)sm_event_numeric_comparison_request_get_passkey(p));
        sm_numeric_comparison_confirm(sm_event_numeric_comparison_request_get_handle(p));
        break;
    case SM_EVENT_PASSKEY_DISPLAY_NUMBER:
        note("Bluetooth: type %06lu and Enter on the device to pair it",
             (unsigned long)sm_event_passkey_display_number_get_passkey(p));
        break;
    case SM_EVENT_PAIRING_COMPLETE:
        le_secured(sm_event_pairing_complete_get_handle(p), sm_event_pairing_complete_get_status(p));
        break;
    case SM_EVENT_REENCRYPTION_COMPLETE:
        le_secured(sm_event_reencryption_complete_get_handle(p), sm_event_reencryption_complete_get_status(p));
        break;
    default:
        break;
    }
}

/* the name, for the GAP service in the GATT database */
static char name[32] = "PicoCalc";
const char *bt_name(void) { return name; }

static uint16_t att_read(hci_con_handle_t con, uint16_t handle, uint16_t offset, uint8_t *buf, uint16_t size) {
    (void)con;
    if (handle == ATT_CHARACTERISTIC_GAP_DEVICE_NAME_01_VALUE_HANDLE)
        return att_read_callback_handle_blob((const uint8_t *)name, (uint16_t)strlen(name), offset, buf, size);
    return 0;
}

void bt_set_name(const char *s) {
    snprintf(name, sizeof name, "%s", s);
    if (bt_is_on()) {
        gap_set_local_name(name);
        advertise(true);
    }
}

void bt_address(char out[18]) {
    bd_addr_t a;
    gap_local_bd_addr(a);
    snprintf(out, 18, "%s", bd_addr_to_str(a));
}

/* ---------------------------------------------------------------- on and off */
static bool set_up;

static void setup(void) {
    tlv_setup();
    l2cap_init();
    sm_init();
    sm_set_io_capabilities(IO_CAPABILITY_DISPLAY_YES_NO);
    sm_set_authentication_requirements(SM_AUTHREQ_BONDING | SM_AUTHREQ_SECURE_CONNECTION);
    sm_cb.callback = sm_handler;
    sm_add_event_handler(&sm_cb);
    att_server_init(profile_data, att_read, NULL);
    gatt_client_init();
    rfcomm_init();
    sdp_init();
    setup_serial();
    setup_hid();
    setup_audio();
    gap_set_class_of_device(0x000110); /* computer, handheld */
    gap_ssp_set_io_capability(SSP_IO_CAPABILITY_DISPLAY_YES_NO);
    gap_ssp_set_authentication_requirement(SSP_IO_AUTHREQ_MITM_PROTECTION_NOT_REQUIRED_GENERAL_BONDING);
    gap_set_bondable_mode(1);
    hci_set_inquiry_mode(INQUIRY_MODE_RSSI_AND_EIR);
    gap_set_default_link_policy_settings(LM_LINK_POLICY_ENABLE_SNIFF_MODE | LM_LINK_POLICY_ENABLE_ROLE_SWITCH);
    hci_set_master_slave_policy(HCI_ROLE_MASTER);
    hci_cb.callback = hci_handler;
    hci_add_event_handler(&hci_cb);
    set_up = true;
}

int bt_on(void) {
    bt_why = NULL;
    if (bt_is_on()) return 0;
    int r = net_radio_on();
    if (r) return fail(r, "the radio chip did not start");
    if (!set_up) setup();
    gap_set_local_name(name);
    gap_connectable_control(1); /* paired keyboards and headphones can come back */
    hci_power_control(HCI_POWER_ON);
    uint64_t end = hal_us() + 8000000u;
    while (!bt_is_on()) {
        hal_poll();
        if (hal_us() >= end) {
            hci_power_control(HCI_POWER_OFF);
            return fail(ERR_BT_CONNECT, "Bluetooth did not start");
        }
    }
    hid_reconnect_all();
    return 0;
}

void bt_off(void) {
    if (!set_up || hci_state == HCI_STATE_OFF) return;
    bt_console(false);
    streams_close_all();
    bt_audio_disconnect();
    hci_power_control(HCI_POWER_OFF);
    uint64_t end = hal_us() + 2000000u;
    while (hci_state != HCI_STATE_OFF && hal_us() < end) hal_poll();
    hci_state = HCI_STATE_OFF;
}

/* ---------------------------------------------------------------- scanning */
int bt_scan(uint32_t ms, void (*shown)(const bt_found_t *f)) {
    if (!bt_is_on()) return fail(ERR_BT_OFF, "Bluetooth is off (BT-ON starts it)");
    nfound = 0;
    scanning = true;
    inquiry_done = false;
    uint32_t units = (ms + 1279) / 1280;
    gap_inquiry_start((uint8_t)(units < 1 ? 1 : units > 48 ? 48 : units));
    gap_set_scan_parameters(1, 0x0030, 0x0030); /* active, 30 ms in 30 ms */
    gap_start_scan();
    uint64_t end = hal_us() + (uint64_t)ms * 1000u;
    int shown_n = 0, r = 0;
    while (hal_us() < end) {
        hal_poll();
        bt_notes();
        /* each device once, with the name it had by the time it is shown */
        while (shown && shown_n < nfound) shown(&found[shown_n++]);
        if (vm.break_flag) {
            vm.break_flag = 0;
            r = ERR_INTERRUPT;
            break;
        }
    }
    gap_stop_scan();
    if (!inquiry_done) gap_inquiry_stop();
    scanning = false;
    while (shown && shown_n < nfound) shown(&found[shown_n++]);
    return r;
}

/* ---------------------------------------------------------------- pairings */
int bt_forget(const uint8_t *addr) {
    if (!set_up) return fail(ERR_BT_OFF, "Bluetooth has not been on yet");
    if (!addr) {
        gap_delete_all_link_keys();
        for (int i = le_device_db_max_count() - 1; i >= 0; i--) le_device_db_remove(i);
        if (tlv) tlv->delete_tag(tlv_ctx, TAG32('C', 'F', 'H', 'D'));
        return 0;
    }
    bd_addr_t a;
    memcpy(a, addr, 6);
    gap_drop_link_key_for_bd_addr(a);
    for (int i = 0; i < le_device_db_max_count(); i++) {
        int t;
        bd_addr_t b;
        le_device_db_info(i, &t, b, NULL);
        if (t != BD_ADDR_TYPE_UNKNOWN && !memcmp(a, b, 6)) le_device_db_remove(i);
    }
    uint8_t hid[8]; /* the keyboard or gamepad remembered (hid_dev_t) */
    if (tlv && tlv->get_tag(tlv_ctx, TAG32('C', 'F', 'H', 'D'), hid, sizeof hid) == sizeof hid && !memcmp(hid, a, 6))
        tlv->delete_tag(tlv_ctx, TAG32('C', 'F', 'H', 'D'));
    return 0;
}

/* ---------------------------------------------------------------- serial links */
/* A link is a file id.  Bytes that come in wait in a ring; SPP's credits
 * hold the other side back while the ring is full, so nothing is lost.
 * Bytes going out wait in a buffer until the stack can send them. */
#define NSTREAMS 4
#define RXSZ 2048
#define TXSZ 1024
#define SPP_CHANNEL 1
#define SPP_FRAME 512
enum { ST_FREE, ST_SPP, ST_NUS, ST_GATT };
enum { SS_IDLE, SS_WAITING, SS_OPEN, SS_ENDED };

typedef struct {
    int kind, state;
    bool console;            /* the console's link (BT-CONSOLE) */
    uint16_t cid;            /* SPP: the RFCOMM channel */
    hci_con_handle_t con;    /* NUS and GATT: the LE connection */
    int le;                  /* GATT: the connection's slot */
    uint16_t wr_handle;      /* GATT: the characteristic written to */
    bool wr_response;        /* GATT: written with a response */
    uint16_t frame;          /* most bytes in a packet */
    uint8_t *rx, *tx;
    uint32_t rh, rt, tn;
    bool sending;
    int credits;             /* SPP: granted and not used yet */
    uint32_t timeout_ms;
    uint32_t pending;        /* GATT: bytes in the write under way */
    volatile bool done;
    int status;
    gatt_client_notification_t listener;
    gatt_client_characteristic_t nchar;
    btstack_context_callback_registration_t can_send;
} bst_t;

static bst_t ST[NSTREAMS];
static bool console_on;
static uint8_t spp_sdp[150], a2dp_sdp[150];

static uint32_t rx_count(bst_t *s) { return (s->rh - s->rt) % RXSZ; }
static uint32_t rx_room(bst_t *s) { return RXSZ - 1 - rx_count(s); }
static void rx_put(bst_t *s, const uint8_t *p, uint32_t n) {
    for (uint32_t i = 0; i < n && rx_room(s); i++) {
        s->rx[s->rh] = p[i];
        s->rh = (s->rh + 1) % RXSZ;
    }
}

static bst_t *stream_new(int kind) {
    for (int i = 0; i < NSTREAMS; i++) {
        bst_t *s = &ST[i];
        if (s->kind != ST_FREE) continue;
        uint8_t *rx = malloc(RXSZ), *tx = malloc(TXSZ);
        if (!rx || !tx) {
            free(rx);
            free(tx);
            return NULL;
        }
        memset(s, 0, sizeof *s);
        s->kind = kind;
        s->rx = rx;
        s->tx = tx;
        s->frame = 20;
        s->le = -1;
        return s;
    }
    return NULL;
}

static void stream_free(bst_t *s) {
    if (s->kind == ST_GATT) gatt_client_stop_listening_for_characteristic_value_updates(&s->listener);
    free(s->rx);
    free(s->tx);
    memset(s, 0, sizeof *s);
}

static bst_t *by_cid(uint16_t cid) {
    for (int i = 0; i < NSTREAMS; i++)
        if (ST[i].kind == ST_SPP && ST[i].cid == cid && ST[i].state != SS_IDLE) return &ST[i];
    return NULL;
}
static bst_t *by_con(int kind, hci_con_handle_t con) {
    for (int i = 0; i < NSTREAMS; i++)
        if (ST[i].kind == kind && ST[i].con == con && ST[i].state != SS_IDLE) return &ST[i];
    return NULL;
}
static bst_t *waiting(int kind) {
    for (int i = 0; i < NSTREAMS; i++)
        if (ST[i].kind == kind && ST[i].state == SS_WAITING && !ST[i].cid && !ST[i].con) return &ST[i];
    return NULL;
}

static void console_update(void) {
    remote_console = telnet_connected() || bt_console_connected();
}

static void ended(bst_t *s) {
    if (s->state == SS_IDLE) return;
    bool was_console = s->console;
    s->state = SS_ENDED;
    s->sending = false;
    s->done = true;
    if (s->status == 0) s->status = ERR_BT_CONNECT;
    if (was_console) {
        /* the console's link: no file id has it, so it goes now */
        stream_free(s);
        console_update();
    }
}

static void streams_gone(hci_con_handle_t con) {
    for (int i = 0; i < NSTREAMS; i++)
        if ((ST[i].kind == ST_NUS || ST[i].kind == ST_GATT) && ST[i].con == con && ST[i].state != SS_IDLE) ended(&ST[i]);
}

/* SPP: give the other side leave to send while the ring has room */
static void spp_credits(bst_t *s) {
    if (s->kind != ST_SPP || s->state != SS_OPEN) return;
    while (s->credits < 2 && rx_room(s) >= (uint32_t)(s->credits + 1) * s->frame) {
        if (rfcomm_grant_credits(s->cid, 1)) break;
        s->credits++;
    }
}

static void nus_can_send(void *ctx);
static void gatt_send(bst_t *s);

static void kick(bst_t *s) {
    if (s->state != SS_OPEN || s->sending || !s->tn) return;
    s->sending = true;
    switch (s->kind) {
    case ST_SPP:
        rfcomm_request_can_send_now_event(s->cid);
        break;
    case ST_NUS:
        s->can_send.callback = nus_can_send;
        s->can_send.context = s;
        nordic_spp_service_server_request_can_send_now(&s->can_send, s->con);
        break;
    case ST_GATT:
        gatt_send(s);
        break;
    }
}

static void sent(bst_t *s, uint32_t k) {
    memmove(s->tx, s->tx + k, s->tn - k);
    s->tn -= k;
    s->sending = false;
    kick(s);
}

static void nus_can_send(void *ctx) {
    bst_t *s = (bst_t *)ctx;
    if (s->state != SS_OPEN) return;
    uint32_t k = s->tn < s->frame ? s->tn : s->frame;
    if (nordic_spp_service_server_send(s->con, s->tx, (uint16_t)k)) {
        s->sending = false; /* try again from bt_service */
        return;
    }
    sent(s, k);
}

/* ---- SPP */
static void spp_handler(uint8_t type, uint16_t channel, uint8_t *p, uint16_t size) {
    bst_t *s;
    if (type == RFCOMM_DATA_PACKET) {
        s = by_cid(channel);
        if (!s) return;
        rx_put(s, p, size);
        if (s->credits > 0) s->credits--;
        spp_credits(s);
        return;
    }
    if (type != HCI_EVENT_PACKET) return;
    switch (hci_event_packet_get_type(p)) {
    case RFCOMM_EVENT_INCOMING_CONNECTION: {
        uint16_t cid = rfcomm_event_incoming_connection_get_rfcomm_cid(p);
        s = waiting(ST_SPP);
        if (!s && console_on && !bt_console_connected()) {
            s = stream_new(ST_SPP);
            if (s) s->console = true;
        }
        if (!s) {
            rfcomm_decline_connection(cid);
            break;
        }
        s->state = SS_WAITING;
        s->cid = cid;
        rfcomm_accept_connection(cid);
        break;
    }
    case RFCOMM_EVENT_CHANNEL_OPENED: {
        s = by_cid(rfcomm_event_channel_opened_get_rfcomm_cid(p));
        if (!s) break;
        if (rfcomm_event_channel_opened_get_status(p)) {
            s->status = ERR_BT_CONNECT;
            ended(s);
            break;
        }
        s->frame = rfcomm_event_channel_opened_get_max_frame_size(p);
        s->state = SS_OPEN;
        s->credits = 1;
        s->status = 0;
        s->done = true;
        spp_credits(s);
        if (s->console) {
            static const char hello[] = "\r\nConnected to CalcForth.\r\n";
            memcpy(s->tx, hello, sizeof hello - 1);
            s->tn = sizeof hello - 1;
            console_update();
            kick(s);
        }
        break;
    }
    case RFCOMM_EVENT_CAN_SEND_NOW:
        s = by_cid(rfcomm_event_can_send_now_get_rfcomm_cid(p));
        if (s && s->state == SS_OPEN) {
            uint16_t max = rfcomm_get_max_frame_size(s->cid);
            uint32_t k = s->tn < max ? s->tn : max;
            if (rfcomm_send(s->cid, s->tx, (uint16_t)k)) {
                s->sending = false;
                break;
            }
            sent(s, k);
        }
        break;
    case RFCOMM_EVENT_CHANNEL_CLOSED:
        s = by_cid(rfcomm_event_channel_closed_get_rfcomm_cid(p));
        if (s) ended(s);
        break;
    default:
        break;
    }
}

/* ---- the Nordic UART service, as a peripheral */
static void nus_handler(uint8_t type, uint16_t channel, uint8_t *p, uint16_t size) {
    bst_t *s;
    if (type == RFCOMM_DATA_PACKET) { /* what the central wrote */
        s = by_con(ST_NUS, (hci_con_handle_t)channel);
        if (s) rx_put(s, p, size);
        return;
    }
    if (type != HCI_EVENT_PACKET || hci_event_packet_get_type(p) != HCI_EVENT_GATTSERVICE_META) return;
    switch (hci_event_gattservice_meta_get_subevent_code(p)) {
    case GATTSERVICE_SUBEVENT_SPP_SERVICE_CONNECTED: {
        hci_con_handle_t con = gattservice_subevent_spp_service_connected_get_con_handle(p);
        s = waiting(ST_NUS);
        if (!s && console_on && !bt_console_connected()) {
            s = stream_new(ST_NUS);
            if (s) s->console = true;
        }
        if (!s) break;
        s->con = con;
        uint16_t mtu = att_server_get_mtu(con);
        s->frame = mtu > 3 ? mtu - 3 : 20;
        s->state = SS_OPEN;
        s->status = 0;
        s->done = true;
        advertise(false);
        if (s->console) {
            static const char hello[] = "\r\nConnected to CalcForth.\r\n";
            memcpy(s->tx, hello, sizeof hello - 1);
            s->tn = sizeof hello - 1;
            console_update();
            kick(s);
        }
        break;
    }
    case GATTSERVICE_SUBEVENT_SPP_SERVICE_DISCONNECTED:
        s = by_con(ST_NUS, gattservice_subevent_spp_service_disconnected_get_con_handle(p));
        if (s) ended(s);
        advertise(false);
        break;
    default:
        break;
    }
}

/* LE advertising, while a link or the console waits for a central */
static bool advertising;
static void advertise(bool force) {
    bool want = bt_is_on() && (waiting(ST_NUS) || (console_on && !bt_console_connected()));
    if (want == advertising && !force) return;
    if (want) {
        static uint8_t adv[3 + 18], scan[31];
        int n = 0;
        adv[n++] = 2, adv[n++] = BLUETOOTH_DATA_TYPE_FLAGS, adv[n++] = 0x06;
        adv[n++] = 17, adv[n++] = BLUETOOTH_DATA_TYPE_COMPLETE_LIST_OF_128_BIT_SERVICE_CLASS_UUIDS;
        reverse_128(nus_uuid, adv + n);
        n += 16;
        int k = (int)strlen(name);
        if (k > 29) k = 29;
        scan[0] = (uint8_t)(k + 1), scan[1] = BLUETOOTH_DATA_TYPE_COMPLETE_LOCAL_NAME;
        memcpy(scan + 2, name, (size_t)k);
        bd_addr_t none = {0};
        gap_advertisements_set_params(0x0030, 0x0030, 0, 0, none, 0x07, 0);
        gap_advertisements_set_data((uint8_t)n, adv);
        gap_scan_response_set_data((uint8_t)(k + 2), scan);
    }
    gap_advertisements_enable(want);
    advertising = want;
}

/* discoverable while a Classic link or the console waits */
static void discoverable(void) {
    bool want = waiting(ST_SPP) || (console_on && !bt_console_connected());
    gap_discoverable_control(want);
}

static void setup_serial(void) {
    rfcomm_register_service_with_initial_credits(spp_handler, SPP_CHANNEL, SPP_FRAME, 1);
    spp_create_sdp_record(spp_sdp, sdp_create_service_record_handle(), SPP_CHANNEL, "CalcForth serial port");
    sdp_register_service(spp_sdp);
    nordic_spp_service_server_init(nus_handler);
}

/* ---- the file ids */
static int s_read(void *h, void *buf, uint32_t n, uint32_t *got) {
    bst_t *s = (bst_t *)h;
    uint8_t *p = (uint8_t *)buf;
    *got = 0;
    uint64_t start = hal_us();
    while (!rx_count(s)) {
        if (s->state != SS_OPEN) return 0; /* the link has ended */
        hal_poll();
        if (vm.break_flag) return ERR_INTERRUPT;
        if (s->timeout_ms && hal_us() - start >= (uint64_t)s->timeout_ms * 1000u) return ERR_HW_TIMEOUT;
    }
    uint32_t k = 0;
    while (k < n && rx_count(s)) {
        p[k++] = s->rx[s->rt];
        s->rt = (s->rt + 1) % RXSZ;
    }
    *got = k;
    spp_credits(s);
    return 0;
}

static int s_write(void *h, const void *buf, uint32_t n) {
    bst_t *s = (bst_t *)h;
    const uint8_t *p = (const uint8_t *)buf;
    while (n) {
        if (s->state != SS_OPEN) return fail(ERR_BT_CONNECT, "the Bluetooth link has closed");
        uint32_t k = TXSZ - s->tn;
        if (k > n) k = n;
        memcpy(s->tx + s->tn, p, k);
        s->tn += k, p += k, n -= k;
        kick(s);
        if (n) {
            hal_poll();
            if (vm.break_flag) return ERR_INTERRUPT;
        }
    }
    return 0;
}

static int s_flush(void *h) {
    bst_t *s = (bst_t *)h;
    while (s->tn && s->state == SS_OPEN) {
        kick(s);
        hal_poll();
        if (vm.break_flag) return ERR_INTERRUPT;
    }
    return 0;
}

static int s_close(void *h) {
    bst_t *s = (bst_t *)h;
    if (s->state == SS_OPEN) {
        s_flush(s);
        if (s->kind == ST_SPP) rfcomm_disconnect(s->cid);
        if (s->kind == ST_NUS) gap_disconnect(s->con);
        /* a GATT link leaves the LE connection to BT-LE-CLOSE */
    }
    stream_free(s);
    advertise(false);
    discoverable();
    return 0;
}

static int s_timeout(void *h, uint32_t ms) {
    ((bst_t *)h)->timeout_ms = ms;
    return 0;
}
static int s_available(void *h) {
    bst_t *s = (bst_t *)h;
    int n = (int)rx_count(s);
    return n || s->state == SS_OPEN ? n : -1;
}

static const stream_ops_t bt_ops = {s_read, s_write, s_flush, s_close, s_timeout, s_available};

static int stream_fid(bst_t *s, cell *fid) {
    int r = file_open_stream(&bt_ops, s, fid);
    if (r) s_close(s);
    return r;
}

bool bt_stream_timeout(cell fid, uint32_t ms) {
    bst_t *s = (bst_t *)file_stream(fid, &bt_ops);
    if (!s) return false;
    s->timeout_ms = ms;
    return true;
}

int bt_stream_available(cell fid) {
    bst_t *s = (bst_t *)file_stream(fid, &bt_ops);
    if (!s) return -2;
    int n = (int)(rx_count(s) + file_stream_buffered(fid));
    return n || s->state == SS_OPEN ? n : -1; /* -1: the link has closed and all has been read */
}

static void streams_close_all(void) {
    for (int i = 0; i < NSTREAMS; i++)
        if (ST[i].kind != ST_FREE && ST[i].state != SS_IDLE) ended(&ST[i]);
}

/* ---- SPP out: find the port with SDP, then open the channel */
static volatile bool sdp_done;
static uint8_t sdp_channel;

static void sdp_handler(uint8_t type, uint16_t channel, uint8_t *p, uint16_t size) {
    (void)type, (void)channel, (void)size;
    switch (hci_event_packet_get_type(p)) {
    case SDP_EVENT_QUERY_RFCOMM_SERVICE:
        if (!sdp_channel) sdp_channel = sdp_event_query_rfcomm_service_get_rfcomm_channel(p);
        break;
    case SDP_EVENT_QUERY_COMPLETE:
        sdp_done = true;
        break;
    default:
        break;
    }
}

int bt_spp_connect(const uint8_t addr[6], cell *fid) {
    bt_why = NULL;
    if (!bt_is_on()) return fail(ERR_BT_OFF, "Bluetooth is off (BT-ON starts it)");
    bd_addr_t a;
    memcpy(a, addr, 6);
    sdp_done = false;
    sdp_channel = 0;
    if (sdp_client_query_rfcomm_channel_and_name_for_uuid(sdp_handler, a, BLUETOOTH_SERVICE_CLASS_SERIAL_PORT))
        return fail(ERR_HW_BUSY, "Bluetooth is busy looking up another device's services");
    int r = wait_for(&sdp_done, 20000);
    if (r) return r == ERR_HW_TIMEOUT ? fail(ERR_BT_CONNECT, "%s did not answer", bd_addr_to_str(a)) : r;
    if (!sdp_channel) return fail(ERR_BT_SERVICE, "%s has no serial port (SPP)", bd_addr_to_str(a));
    bst_t *s = stream_new(ST_SPP);
    if (!s) return fail(ERR_HW_BUSY, "too many Bluetooth links are open");
    s->state = SS_WAITING;
    uint16_t cid;
    if (rfcomm_create_channel_with_initial_credits(spp_handler, a, sdp_channel, 1, &cid)) {
        stream_free(s);
        return fail(ERR_BT_CONNECT, "could not open the serial port on %s", bd_addr_to_str(a));
    }
    s->cid = cid;
    r = wait_for(&s->done, 30000);
    if (r || s->state != SS_OPEN) {
        if (s->state != SS_ENDED) rfcomm_disconnect(cid);
        stream_free(s);
        return r && r != ERR_HW_TIMEOUT ? r : fail(ERR_BT_CONNECT, "the serial port on %s did not open", bd_addr_to_str(a));
    }
    return stream_fid(s, fid);
}

/* ---- waiting for another device to connect: SPP or the NUS */
static int accept(int kind, uint32_t ms, cell *fid) {
    bt_why = NULL;
    if (!bt_is_on()) return fail(ERR_BT_OFF, "Bluetooth is off (BT-ON starts it)");
    bst_t *s = stream_new(kind);
    if (!s) return fail(ERR_HW_BUSY, "too many Bluetooth links are open");
    s->state = SS_WAITING;
    if (kind == ST_SPP) discoverable();
    else advertise(false);
    int r = wait_for(&s->done, ms);
    if (r || s->state != SS_OPEN) {
        if (s->cid && kind == ST_SPP && s->state == SS_WAITING) rfcomm_disconnect(s->cid);
        stream_free(s);
        advertise(false);
        discoverable();
        return r ? r : fail(ERR_BT_CONNECT, "the link did not open");
    }
    discoverable();
    return stream_fid(s, fid);
}

int bt_spp_accept(uint32_t ms, cell *fid) { return accept(ST_SPP, ms, fid); }
int bt_ble_accept(uint32_t ms, cell *fid) { return accept(ST_NUS, ms, fid); }

/* ---- the console */
static bst_t *console_stream(void) {
    for (int i = 0; i < NSTREAMS; i++)
        if (ST[i].console && ST[i].state == SS_OPEN) return &ST[i];
    return NULL;
}

bool bt_console_connected(void) { return console_stream() != NULL; }

void bt_console(bool on) {
    console_on = on && bt_is_on();
    if (!console_on) {
        for (int i = 0; i < NSTREAMS; i++)
            if (ST[i].console && ST[i].kind != ST_FREE) {
                if (ST[i].state == SS_OPEN) {
                    if (ST[i].kind == ST_SPP) rfcomm_disconnect(ST[i].cid);
                    else gap_disconnect(ST[i].con);
                }
                stream_free(&ST[i]);
            }
        console_update();
    }
    if (bt_is_on()) {
        advertise(false);
        discoverable();
    }
}

void bt_console_byte(uint8_t b) {
    bst_t *s = console_stream();
    if (!s) return;
    if (s->tn >= TXSZ) {
        /* a slow terminal: give it a moment, then drop output rather than hang */
        uint64_t until = hal_us() + 300000u;
        while (s->state == SS_OPEN && s->tn >= TXSZ && hal_us() < until) {
            kick(s);
            net_poll();
        }
        if (s->state != SS_OPEN || s->tn >= TXSZ) return;
    }
    s->tx[s->tn++] = b;
    if (s->tn >= 64 || b == '\n') kick(s);
}

/* the console's input, as fast as the console takes it */
static void console_service(void) {
    bst_t *s = console_stream();
    if (!s) return;
    while (rx_count(s) && io_serial_room() > 0) {
        io_serial_rx(s->rx[s->rt]);
        s->rt = (s->rt + 1) % RXSZ;
    }
    spp_credits(s);
    kick(s);
}

/* ---------------------------------------------------------------- LE devices */
/* BT-LE-OPEN connects as a central, then lists the device's services and
 * characteristics once, so reads and writes can find them by UUID.  A
 * slot can also hold a keyboard or gamepad (HID over GATT). */
#define NLE 3
#define NSVC 16
#define NCHR 48

typedef struct {
    bool connected, hid, auto_on;
    bd_addr_t addr;
    bd_addr_type_t type;
    hci_con_handle_t con;
    volatile bool done;
    int status;
    gatt_client_service_t svc[NSVC];
    int nsvc, cur_svc;
    gatt_client_characteristic_t chr[NCHR];
    uint8_t chr_svc[NCHR];
    int nchr;
    uint8_t *value; /* a read's destination */
    int value_len, value_max;
    bst_t *writer; /* a link's write with a response, under way */
    uint16_t hids_cid;
} lec_t;

static lec_t *LE[NLE];

static lec_t *le_by_con(hci_con_handle_t con) {
    for (int i = 0; i < NLE; i++)
        if (LE[i] && LE[i]->connected && LE[i]->con == con) return LE[i];
    return NULL;
}
static int le_new(void) {
    for (int i = 0; i < NLE; i++)
        if (!LE[i]) {
            LE[i] = calloc(1, sizeof(lec_t));
            return LE[i] ? i : -1;
        }
    return -1;
}
static void le_free(int i) {
    free(LE[i]);
    LE[i] = NULL;
}
bool bt_le_valid(int conn) { return conn >= 1 && conn <= NLE && LE[conn - 1] && !LE[conn - 1]->hid; }

static void hids_handler(uint8_t type, uint16_t channel, uint8_t *p, uint16_t size);
static void hid_lost(void);
static uint16_t hids_cid;

static void le_connected(const uint8_t *p) {
    bd_addr_t a;
    gap_subevent_le_connection_complete_get_peer_address(p, a);
    for (int i = 0; i < NLE; i++) {
        lec_t *l = LE[i];
        if (!l || l->connected || memcmp(l->addr, a, 6)) continue;
        if (gap_subevent_le_connection_complete_get_status(p)) {
            l->status = ERR_BT_CONNECT;
            l->done = true;
            return;
        }
        l->con = gap_subevent_le_connection_complete_get_connection_handle(p);
        l->connected = true;
        l->status = 0;
        if (l->hid)
            sm_request_pairing(l->con); /* then le_secured goes on */
        else
            l->done = true;
        return;
    }
}

static void le_gone(hci_con_handle_t con) {
    for (int i = 0; i < NLE; i++) {
        lec_t *l = LE[i];
        if (!l || !l->connected || l->con != con) continue;
        l->connected = false;
        l->done = true;
        if (l->status == 0) l->status = ERR_BT_CONNECT;
        if (l->writer) {
            ended(l->writer);
            l->writer = NULL;
        }
        if (l->hid) {
            /* a keyboard asleep: connect again when it wakes and advertises */
            if (hids_cid == l->hids_cid) hid_lost();
            l->hids_cid = 0;
            gap_auto_connection_start(l->type, l->addr);
            l->auto_on = true;
        }
    }
}

static void le_secured(hci_con_handle_t con, uint8_t status) {
    lec_t *l = le_by_con(con);
    if (!l || !l->hid || l->hids_cid) return;
    if (status) {
        note("Bluetooth: pairing with %s failed", bd_addr_to_str(l->addr));
        gap_disconnect(con);
        return;
    }
    if (hids_host_connect(con, hids_handler, HID_PROTOCOL_MODE_REPORT, &l->hids_cid)) {
        l->status = ERR_BT_SERVICE;
        l->done = true;
    }
}

/* every GATT answer comes here; the connection handle says whose it is */
static void gatt_handler(uint8_t type, uint16_t channel, uint8_t *p, uint16_t size) {
    (void)channel, (void)size;
    if (type != HCI_EVENT_PACKET) return;
    lec_t *l;
    switch (hci_event_packet_get_type(p)) {
    case GATT_EVENT_SERVICE_QUERY_RESULT:
        l = le_by_con(gatt_event_service_query_result_get_handle(p));
        if (l && l->nsvc < NSVC) gatt_event_service_query_result_get_service(p, &l->svc[l->nsvc++]);
        break;
    case GATT_EVENT_CHARACTERISTIC_QUERY_RESULT:
        l = le_by_con(gatt_event_characteristic_query_result_get_handle(p));
        if (l && l->nchr < NCHR) {
            gatt_event_characteristic_query_result_get_characteristic(p, &l->chr[l->nchr]);
            l->chr_svc[l->nchr++] = (uint8_t)l->cur_svc;
        }
        break;
    case GATT_EVENT_LONG_CHARACTERISTIC_VALUE_QUERY_RESULT: {
        l = le_by_con(gatt_event_long_characteristic_value_query_result_get_handle(p));
        if (!l || !l->value) break;
        int off = gatt_event_long_characteristic_value_query_result_get_value_offset(p);
        int n = gatt_event_long_characteristic_value_query_result_get_value_length(p);
        const uint8_t *v = gatt_event_long_characteristic_value_query_result_get_value(p);
        for (int i = 0; i < n && off + i < l->value_max; i++) l->value[off + i] = v[i];
        if (off + n > l->value_len) l->value_len = off + n;
        break;
    }
    case GATT_EVENT_QUERY_COMPLETE:
        l = le_by_con(gatt_event_query_complete_get_handle(p));
        if (!l) break;
        if (l->writer) { /* a link's write: the next part can go */
            bst_t *s = l->writer;
            l->writer = NULL;
            if (gatt_event_query_complete_get_att_status(p)) {
                s->sending = false;
                break;
            }
            sent(s, s->pending);
            break;
        }
        l->status = gatt_event_query_complete_get_att_status(p);
        l->done = true;
        break;
    case GATT_EVENT_CAN_WRITE_WITHOUT_RESPONSE:
        for (int i = 0; i < NSTREAMS; i++)
            if (ST[i].kind == ST_GATT && ST[i].con == gatt_event_can_write_without_response_get_handle(p) &&
                ST[i].state == SS_OPEN && ST[i].sending)
                gatt_send(&ST[i]);
        break;
    case GATT_EVENT_NOTIFICATION:
    case GATT_EVENT_INDICATION: {
        bool ind = hci_event_packet_get_type(p) == GATT_EVENT_INDICATION;
        hci_con_handle_t con = ind ? gatt_event_indication_get_handle(p) : gatt_event_notification_get_handle(p);
        uint16_t vh = ind ? gatt_event_indication_get_value_handle(p) : gatt_event_notification_get_value_handle(p);
        for (int i = 0; i < NSTREAMS; i++)
            if (ST[i].kind == ST_GATT && ST[i].con == con && ST[i].nchar.value_handle == vh && ST[i].state == SS_OPEN) {
                if (ind)
                    rx_put(&ST[i], gatt_event_indication_get_value(p), gatt_event_indication_get_value_length(p));
                else
                    rx_put(&ST[i], gatt_event_notification_get_value(p), gatt_event_notification_get_value_length(p));
            }
        break;
    }
    default:
        break;
    }
}

static void gatt_send(bst_t *s) {
    lec_t *l = s->le >= 0 ? LE[s->le] : NULL;
    if (!l || !l->connected) {
        s->sending = false;
        return;
    }
    uint16_t mtu = 23;
    gatt_client_get_mtu(s->con, &mtu);
    uint32_t k = s->tn < (uint32_t)(mtu - 3) ? s->tn : (uint32_t)(mtu - 3);
    if (s->wr_response) {
        if (l->writer || gatt_client_write_value_of_characteristic(gatt_handler, s->con, s->wr_handle, (uint16_t)k, s->tx)) {
            s->sending = false; /* busy: bt_service tries again */
            return;
        }
        l->writer = s;
        s->pending = k;
        return;
    }
    uint8_t r = gatt_client_write_value_of_characteristic_without_response(s->con, s->wr_handle, (uint16_t)k, s->tx);
    if (r == GATT_CLIENT_BUSY) {
        gatt_client_request_can_write_without_response_event(gatt_handler, s->con);
        return; /* still sending: the event calls this again */
    }
    if (r) {
        s->sending = false;
        return;
    }
    sent(s, k);
}

/* a GATT request, again while the client is busy with another */
static int gatt_go(lec_t *l, uint8_t (*op)(lec_t *l)) {
    uint64_t end = hal_us() + 5000000u;
    for (;;) {
        uint8_t r = op(l);
        if (!r) break;
        if (r != GATT_CLIENT_IN_WRONG_STATE && r != GATT_CLIENT_BUSY) return fail(ERR_BT_GATT, "the request could not be made (0x%02X)", r);
        hal_poll();
        if (hal_us() >= end) return fail(ERR_HW_BUSY, "the device is busy");
    }
    l->done = false;
    int r = wait_for(&l->done, 30000);
    if (r) return r;
    if (!l->connected) return fail(ERR_BT_CONNECT, "the device went away");
    if (l->status) {
        static const char *const att[] = {"", "invalid handle", "not readable", "not writable", "invalid PDU",
                                          "needs pairing (authentication)", "not supported", "invalid offset",
                                          "needs authorisation", "queue full", "not found", "not long",
                                          "encryption key too short", "invalid length", "unlikely error",
                                          "needs encryption"};
        return fail(ERR_BT_GATT, "the device answered: %s (ATT error 0x%02X)",
                    l->status < 16 ? att[l->status] : "error", l->status);
    }
    return 0;
}

static uint8_t op_services(lec_t *l) { return gatt_client_discover_primary_services(gatt_handler, l->con); }
static uint8_t op_chars(lec_t *l) { return gatt_client_discover_characteristics_for_service(gatt_handler, l->con, &l->svc[l->cur_svc]); }

int bt_le_open(const uint8_t addr[6], int *conn) {
    bt_why = NULL;
    if (!bt_is_on()) return fail(ERR_BT_OFF, "Bluetooth is off (BT-ON starts it)");
    int i = le_new();
    if (i < 0) return fail(ERR_HW_BUSY, "too many Low Energy devices are open");
    lec_t *l = LE[i];
    memcpy(l->addr, addr, 6);
    l->type = le_type(addr);
    if (gap_connect(l->addr, l->type)) {
        le_free(i);
        return fail(ERR_HW_BUSY, "Bluetooth is busy connecting to another device");
    }
    int r = wait_for(&l->done, 15000);
    if (r || !l->connected) {
        if (!l->connected) gap_connect_cancel();
        else gap_disconnect(l->con);
        le_free(i);
        return r && r != ERR_HW_TIMEOUT ? r : fail(ERR_BT_CONNECT, "%s did not answer", bd_addr_to_str(addr));
    }
    r = gatt_go(l, op_services);
    for (l->cur_svc = 0; !r && l->cur_svc < l->nsvc; l->cur_svc++) r = gatt_go(l, op_chars);
    if (r) {
        bt_le_close(i + 1);
        return r;
    }
    *conn = i + 1;
    return 0;
}

void bt_le_close(int conn) {
    if (!bt_le_valid(conn)) return;
    lec_t *l = LE[conn - 1];
    for (int i = 0; i < NSTREAMS; i++)
        if (ST[i].kind == ST_GATT && ST[i].le == conn - 1 && ST[i].state != SS_IDLE) ended(&ST[i]);
    if (l->connected) {
        gap_disconnect(l->con);
        uint64_t end = hal_us() + 2000000u;
        while (l->connected && hal_us() < end) hal_poll();
    }
    for (int i = 0; i < NSTREAMS; i++)
        if (ST[i].kind == ST_GATT && ST[i].le == conn - 1) ST[i].le = -1;
    le_free(conn - 1);
}

/* "180F", "0x180F" or "6E400001-B5A3-F393-E0A9-E50E24DCCA9E" */
static bool parse_uuid(const char *s, int n, uint8_t u[16]) {
    uint8_t d[32];
    int k = 0;
    if (n > 2 && s[0] == '0' && (s[1] == 'x' || s[1] == 'X')) s += 2, n -= 2;
    for (int i = 0; i < n; i++) {
        char c = s[i];
        int v = c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;
        if (c == '-' || c == ' ') continue;
        if (v < 0 || k >= 32) return false;
        d[k++] = (uint8_t)v;
    }
    if (k == 4 || k == 8) {
        uint32_t x = 0;
        for (int i = 0; i < k; i++) x = x << 4 | d[i];
        uuid_add_bluetooth_prefix(u, x);
        return true;
    }
    if (k != 32) return false;
    for (int i = 0; i < 16; i++) u[i] = (uint8_t)(d[2 * i] << 4 | d[2 * i + 1]);
    return true;
}

static bool chr_is(const gatt_client_characteristic_t *c, const uint8_t u[16]) {
    uint8_t full[16];
    if (c->uuid16) {
        uuid_add_bluetooth_prefix(full, c->uuid16);
        return !memcmp(full, u, 16);
    }
    return !memcmp(c->uuid128, u, 16);
}

static gatt_client_characteristic_t *find_chr(lec_t *l, const uint8_t u[16], uint16_t need) {
    gatt_client_characteristic_t *any = NULL;
    for (int i = 0; i < l->nchr; i++)
        if (chr_is(&l->chr[i], u)) {
            if (!need || (l->chr[i].properties & need)) return &l->chr[i];
            any = &l->chr[i];
        }
    return need ? NULL : any;
}

static lec_t *le_arg(int conn) {
    if (!bt_le_valid(conn)) {
        fail(ERR_RANGE, "that is not a device from BT-LE-OPEN");
        return NULL;
    }
    lec_t *l = LE[conn - 1];
    if (!l->connected) {
        fail(ERR_BT_CONNECT, "the device is no longer connected");
        return NULL;
    }
    return l;
}

static uint16_t op_handle, op_len;
static uint8_t *op_data;
static uint8_t op_read(lec_t *l) { return gatt_client_read_long_value_of_characteristic_using_value_handle(gatt_handler, l->con, op_handle); }
static uint8_t op_write(lec_t *l) {
    uint16_t mtu = 23;
    gatt_client_get_mtu(l->con, &mtu);
    if (op_len > mtu - 3) return gatt_client_write_long_value_of_characteristic(gatt_handler, l->con, op_handle, op_len, op_data);
    return gatt_client_write_value_of_characteristic(gatt_handler, l->con, op_handle, op_len, op_data);
}

int bt_gatt_read(int conn, const char *uuid, int ulen, uint8_t *buf, int n, int *got) {
    bt_why = NULL;
    *got = 0;
    lec_t *l = le_arg(conn);
    if (!l) return ERR_RANGE;
    uint8_t u[16];
    if (!parse_uuid(uuid, ulen, u)) return fail(ERR_RANGE, "that is not a UUID");
    gatt_client_characteristic_t *c = find_chr(l, u, ATT_PROPERTY_READ);
    if (!c) return fail(ERR_BT_SERVICE, find_chr(l, u, 0) ? "that characteristic cannot be read" : "the device has no such characteristic");
    l->value = buf;
    l->value_max = n;
    l->value_len = 0;
    op_handle = c->value_handle;
    int r = gatt_go(l, op_read);
    l->value = NULL;
    *got = l->value_len < n ? l->value_len : n;
    return r;
}

int bt_gatt_write(int conn, const char *uuid, int ulen, const uint8_t *buf, int n) {
    bt_why = NULL;
    lec_t *l = le_arg(conn);
    if (!l) return ERR_RANGE;
    uint8_t u[16];
    if (!parse_uuid(uuid, ulen, u)) return fail(ERR_RANGE, "that is not a UUID");
    if (n > 512) return fail(ERR_RANGE, "512 bytes at most");
    gatt_client_characteristic_t *c = find_chr(l, u, ATT_PROPERTY_WRITE | ATT_PROPERTY_WRITE_WITHOUT_RESPONSE);
    if (!c) return fail(ERR_BT_SERVICE, find_chr(l, u, 0) ? "that characteristic cannot be written" : "the device has no such characteristic");
    static uint8_t data[512];
    memcpy(data, buf, (size_t)n);
    if (!(c->properties & ATT_PROPERTY_WRITE)) { /* without a response: at once */
        uint16_t mtu = 23;
        gatt_client_get_mtu(l->con, &mtu);
        if (n > mtu - 3) return fail(ERR_RANGE, "%d bytes at most for that characteristic", mtu - 3);
        uint64_t end = hal_us() + 2000000u;
        while (gatt_client_write_value_of_characteristic_without_response(l->con, c->value_handle, (uint16_t)n, data)) {
            hal_poll();
            if (hal_us() >= end) return fail(ERR_HW_BUSY, "the device is busy");
        }
        return 0;
    }
    op_handle = c->value_handle;
    op_len = (uint16_t)n;
    op_data = data;
    return gatt_go(l, op_write);
}

static gatt_client_characteristic_t *cccd_chr;
static uint16_t cccd_value;
static uint8_t op_cccd(lec_t *l) { return gatt_client_write_client_characteristic_configuration(gatt_handler, l->con, cccd_chr, cccd_value); }

int bt_gatt_serial(int conn, const char *nu, int nn, const char *wu, int wn, cell *fid) {
    bt_why = NULL;
    lec_t *l = le_arg(conn);
    if (!l) return ERR_RANGE;
    gatt_client_characteristic_t *rx = NULL, *tx = NULL;
    uint8_t u[16];
    if (!nu) { /* the Nordic UART service, or an HM-10's FFE1 */
        uint8_t t[16];
        memcpy(u, nus_uuid, 16), memcpy(t, nus_uuid, 16);
        u[3] = 0x03, t[3] = 0x02;
        rx = find_chr(l, u, ATT_PROPERTY_NOTIFY | ATT_PROPERTY_INDICATE);
        tx = find_chr(l, t, ATT_PROPERTY_WRITE | ATT_PROPERTY_WRITE_WITHOUT_RESPONSE);
        if (!rx || !tx) {
            uuid_add_bluetooth_prefix(u, 0xFFE1);
            rx = find_chr(l, u, ATT_PROPERTY_NOTIFY | ATT_PROPERTY_INDICATE);
            tx = find_chr(l, u, ATT_PROPERTY_WRITE | ATT_PROPERTY_WRITE_WITHOUT_RESPONSE);
        }
        if (!rx || !tx) return fail(ERR_BT_SERVICE, "the device has no serial service (Nordic UART or HM-10)");
    } else {
        if (!parse_uuid(nu, nn, u)) return fail(ERR_RANGE, "that is not a UUID");
        rx = find_chr(l, u, ATT_PROPERTY_NOTIFY | ATT_PROPERTY_INDICATE);
        if (!parse_uuid(wu, wn, u)) return fail(ERR_RANGE, "that is not a UUID");
        tx = find_chr(l, u, ATT_PROPERTY_WRITE | ATT_PROPERTY_WRITE_WITHOUT_RESPONSE);
        if (!rx) return fail(ERR_BT_SERVICE, "the first characteristic gives no notifications");
        if (!tx) return fail(ERR_BT_SERVICE, "the second characteristic cannot be written");
    }
    bst_t *s = stream_new(ST_GATT);
    if (!s) return fail(ERR_HW_BUSY, "too many Bluetooth links are open");
    s->con = l->con;
    s->le = conn - 1;
    s->nchar = *rx;
    s->wr_handle = tx->value_handle;
    s->wr_response = !(tx->properties & ATT_PROPERTY_WRITE_WITHOUT_RESPONSE);
    uint16_t mtu = 23;
    gatt_client_get_mtu(l->con, &mtu);
    s->frame = mtu - 3;
    s->state = SS_OPEN;
    gatt_client_listen_for_characteristic_value_updates(&s->listener, gatt_handler, l->con, &s->nchar);
    cccd_chr = &s->nchar;
    cccd_value = (rx->properties & ATT_PROPERTY_NOTIFY) ? GATT_CLIENT_CHARACTERISTICS_CONFIGURATION_NOTIFICATION
                                                        : GATT_CLIENT_CHARACTERISTICS_CONFIGURATION_INDICATION;
    int r = gatt_go(l, op_cccd);
    if (r) {
        stream_free(s);
        return r;
    }
    return stream_fid(s, fid);
}

static void uuid_text(char *out, size_t n, uint16_t u16, const uint8_t *u128) {
    if (u16)
        snprintf(out, n, "%04X", u16);
    else
        snprintf(out, n, "%s", uuid128_to_str(u128));
}

void bt_gatt_list(int conn, void (*line)(const char *)) {
    lec_t *l = le_arg(conn);
    if (!l) {
        line(bt_why);
        return;
    }
    char b[96], u[40];
    for (int s = 0; s < l->nsvc; s++) {
        uuid_text(u, sizeof u, l->svc[s].uuid16, l->svc[s].uuid128);
        snprintf(b, sizeof b, "Service %s", u);
        line(b);
        for (int i = 0; i < l->nchr; i++) {
            if (l->chr_svc[i] != s) continue;
            gatt_client_characteristic_t *c = &l->chr[i];
            uuid_text(u, sizeof u, c->uuid16, c->uuid128);
            uint16_t pr = c->properties;
            snprintf(b, sizeof b, "  %s %s%s%s%s%s", u, pr & ATT_PROPERTY_READ ? "R" : "",
                     pr & ATT_PROPERTY_WRITE ? "W" : "", pr & ATT_PROPERTY_WRITE_WITHOUT_RESPONSE ? "w" : "",
                     pr & ATT_PROPERTY_NOTIFY ? "N" : "", pr & ATT_PROPERTY_INDICATE ? "I" : "");
            line(b);
        }
    }
}

/* ---------------------------------------------------------------- keyboards and gamepads */
/* One HID device at a time, Classic or LE.  A keyboard's keys go to the
 * console as the PicoCalc's own do (in the layout OPTION KEYBOARD chose, see
 * kbdlayout.c, with repeat); a gamepad's
 * buttons, axes and hat are kept for BT-PAD and its kin.  Devices are
 * remembered (TLV tag CFHD), so after BT-ON a Classic one can connect
 * again by itself and an LE one is connected to when it advertises. */
#define TAG_HID TAG32('C', 'F', 'H', 'D')
typedef struct {
    bd_addr_t addr;
    uint8_t le, type;
} hid_dev_t;

static uint8_t hid_store[1024], hids_store[1024];
static uint16_t hid_cid;      /* Classic */
static volatile bool hid_done;
static int hid_status;
static bool hid_open;
static uint32_t pad_buttons;
static int16_t pad_axes[6];
static int pad_hat = -1;
static uint8_t last_keys[6];
static bool caps;
static int rep_code;          /* the key repeating, or 0 */
static uint8_t rep_usage;     /* and its usage, while it is held */
static uint64_t rep_at;

bool bt_hid_connected(void) { return hid_open; }
uint32_t bt_pad_buttons(void) { return pad_buttons; }
int bt_pad_axis(int i) { return i >= 0 && i < 6 ? pad_axes[i] : 0; }
int bt_pad_hat(void) { return pad_hat; }

static void hid_lost(void) {
    hid_open = false;
    hids_cid = 0;
    pad_buttons = 0;
    memset(pad_axes, 0, sizeof pad_axes);
    pad_hat = -1;
    memset(last_keys, 0, sizeof last_keys);
    rep_code = 0;
}

static void hid_remember(const bd_addr_t a, bool le, uint8_t type) {
    if (!tlv) return;
    hid_dev_t d;
    memset(&d, 0, sizeof d);
    memcpy(d.addr, a, 6);
    d.le = le;
    d.type = type;
    tlv->store_tag(tlv_ctx, TAG_HID, (const uint8_t *)&d, sizeof d);
}

static int hid_key(int usage);

/* the keys a usage gives (with the layout, up to two: a dead key that did
 * not join the next, then it), into k[]; how many */
static int hid_keys(int usage, int mods, int k[2]) {
    bool shift = mods & 0x22, ctrl = mods & 0x11, alt = mods & 0x04, altgr = mods & 0x40;
    if (ctrl && altgr) altgr = false; /* Ctrl+AltGr: as Ctrl and Alt */
    int out[2], n;
    bool as_alt = false;
    if (usage == 0x28 || usage == 0x29 || usage == 0x2A || usage == 0x2B) { /* Enter, Esc, Backspace, Tab */
        static const uint8_t c[] = {K_ENTER, K_ESC, K_BS, K_TAB};
        out[0] = c[usage - 0x28];
        n = 1;
        kbd_layout_reset();
    } else
        n = kbd_layout_key(usage, shift, altgr, caps, out, &as_alt);
    if (n >= 0) {
        if (as_alt) alt = true;
        for (int i = 0; i < n; i++) {
            int c = out[i];
            if (ctrl && ((c >= 'a' && c <= 'z') || (c >= '@' && c <= '_'))) c &= 0x1F;
            k[i] = c | (ctrl ? KMOD_CTRL : 0) | (alt ? KMOD_ALT : 0) | (shift ? KMOD_SHIFT : 0);
        }
        return n;
    }
    int c = hid_key(usage);
    if (c < 0) return 0;
    k[0] = c | (ctrl ? KMOD_CTRL : 0) | ((alt || altgr) ? KMOD_ALT : 0) | (shift ? KMOD_SHIFT : 0);
    return 1;
}

/* the keys that are the same in every layout: F keys, arrows, the keypad */
static int hid_key(int usage) {
    int k = -1;
    if (usage >= 0x3A && usage <= 0x45) {
        static const uint8_t f[] = {K_F1, K_F2, K_F3, K_F4, K_F5, K_F6, K_F7, K_F8, K_F9, K_F10, K_F11, K_F12};
        k = f[usage - 0x3A];
    } else if (usage >= 0x54 && usage <= 0x63) { /* keypad */
        static const char kp[] = "/*-+\r1234567890.";
        k = (unsigned char)kp[usage - 0x54];
    } else {
        switch (usage) {
        case 0x48: k = K_BREAK; break; /* Pause */
        case 0x49: k = K_INSERT; break;
        case 0x4A: k = K_HOME; break;
        case 0x4B: k = K_PGUP; break;
        case 0x4C: k = K_DELETE; break;
        case 0x4D: k = K_END; break;
        case 0x4E: k = K_PGDN; break;
        case 0x4F: k = K_RIGHT; break;
        case 0x50: k = K_LEFT; break;
        case 0x51: k = K_DOWN; break;
        case 0x52: k = K_UP; break;
        default: return -1;
        }
    }
    if (k == '\r') k = K_ENTER;
    return k;
}

static void keyboard(const uint8_t *keys, int n, int mods) {
    int newest = 0;
    for (int i = 0; i < n; i++) {
        bool held = false;
        for (int j = 0; j < 6; j++) held |= last_keys[j] == keys[i];
        if (held) continue;
        if (keys[i] == 0x39) {
            caps = !caps;
            continue;
        }
        int k[2], nk = hid_keys(keys[i], mods, k);
        for (int j = 0; j < nk; j++) io_key_push(k[j]);
        if (nk == 0) continue;
        newest = k[nk - 1];
        rep_usage = keys[i];
    }
    memset(last_keys, 0, sizeof last_keys);
    memcpy(last_keys, keys, (size_t)n);
    if (newest) {
        /* only some keys repeat, as on the PicoCalc's own keyboard */
        int base = newest & 0xFF;
        bool repeats = base < 0x80 || base == K_LEFT || base == K_RIGHT || base == K_UP || base == K_DOWN ||
                       base == K_DELETE || base == K_PGUP || base == K_PGDN;
        rep_code = repeats && base != K_BREAK ? newest : 0;
        rep_at = hal_us() + 500000u;
    } else {
        bool held = false;
        for (int i = 0; i < n; i++) held |= keys[i] == rep_usage;
        if (!held) rep_code = 0;
    }
}

static int32_t axis(int32_t v, int32_t lmin, int size) {
    int32_t lmax;
    if (size <= 0 || size > 31) return 0;
    if (lmin < 0) {
        lmax = (int32_t)((1u << (size - 1)) - 1);
        lmin = -lmax - 1;
    } else {
        lmax = (int32_t)((1u << size) - 1);
    }
    if (lmax <= lmin) return 0;
    int64_t s = (int64_t)(v - lmin) * 65535 / (lmax - lmin) - 32768;
    return s < -32768 ? -32768 : s > 32767 ? 32767 : (int32_t)s;
}

static void hid_report(const uint8_t *desc, uint16_t dlen, const uint8_t *rep, uint16_t rlen) {
    btstack_hid_parser_t hp;
    if (!dlen) desc = btstack_hid_get_boot_descriptor_data(), dlen = btstack_hid_get_boot_descriptor_len();
    btstack_hid_parser_init(&hp, desc, dlen, HID_REPORT_TYPE_INPUT, rep, rlen);
    uint8_t keys[6];
    int nkeys = 0, mods = 0;
    bool kbd = false, buttons_seen = false;
    uint32_t buttons = 0;
    while (btstack_hid_parser_has_more(&hp)) {
        int size = hp.descriptor_usage_item.size;
        int32_t lmin = hp.descriptor_usage_item.global_logical_minimum;
        bool variable = hp.descriptor_usage_item.descriptor_item.item_value & 2;
        uint16_t page, usage;
        int32_t v;
        btstack_hid_parser_get_field(&hp, &page, &usage, &v);
        if (page == 0x07) {
            kbd = true;
            if (usage >= 0xE0 && usage <= 0xE7) {
                if (v) mods |= 1 << (usage - 0xE0);
            } else if (usage > 3 && (variable ? v != 0 : true) && nkeys < 6) {
                keys[nkeys++] = (uint8_t)usage;
            }
        } else if (page == 0x09 && usage >= 1 && usage <= 32) {
            buttons_seen = true;
            if (v) buttons |= 1u << (usage - 1);
        } else if (page == 0x01 && usage >= 0x30 && usage <= 0x35) {
            pad_axes[usage - 0x30] = (int16_t)axis(v, lmin, size);
        } else if (page == 0x01 && usage == 0x39) {
            pad_hat = v >= lmin && v <= lmin + 7 ? (int)(v - lmin) : -1;
        }
    }
    if (kbd) keyboard(keys, nkeys, mods);
    if (buttons_seen) pad_buttons = buttons;
}

static void hid_handler(uint8_t type, uint16_t channel, uint8_t *p, uint16_t size) {
    (void)channel, (void)size;
    if (type != HCI_EVENT_PACKET || hci_event_packet_get_type(p) != HCI_EVENT_HID_META) return;
    switch (hci_event_hid_meta_get_subevent_code(p)) {
    case HID_SUBEVENT_INCOMING_CONNECTION: /* a keyboard coming back */
        if (hid_subevent_incoming_connection_get_status(p) == ERROR_CODE_SUCCESS && !hid_open)
            hid_host_accept_connection(hid_subevent_incoming_connection_get_hid_cid(p), HID_PROTOCOL_MODE_REPORT);
        else
            hid_host_decline_connection(hid_subevent_incoming_connection_get_hid_cid(p));
        break;
    case HID_SUBEVENT_CONNECTION_OPENED: {
        hid_status = hid_subevent_connection_opened_get_status(p);
        if (hid_status == ERROR_CODE_SUCCESS) {
            bd_addr_t a;
            hid_subevent_connection_opened_get_bd_addr(p, a);
            hid_cid = hid_subevent_connection_opened_get_hid_cid(p);
            hid_lost();
            hid_open = true;
            hid_remember(a, false, 0);
            note("Bluetooth: %s connected", bd_addr_to_str(a));
        }
        hid_done = true;
        break;
    }
    case HID_SUBEVENT_REPORT: {
        uint16_t cid = hid_subevent_report_get_hid_cid(p);
        const uint8_t *r = hid_subevent_report_get_report(p);
        uint16_t n = hid_subevent_report_get_report_len(p);
        if (cid != hid_cid || n < 2 || r[0] != 0xA1) break; /* an input report */
        hid_report(hid_descriptor_storage_get_descriptor_data(cid), hid_descriptor_storage_get_descriptor_len(cid), r + 1, (uint16_t)(n - 1));
        break;
    }
    case HID_SUBEVENT_CONNECTION_CLOSED:
        if (hid_subevent_connection_closed_get_hid_cid(p) == hid_cid) {
            hid_cid = 0;
            hid_lost();
        }
        break;
    default:
        break;
    }
}

static void hids_handler(uint8_t type, uint16_t channel, uint8_t *p, uint16_t size) {
    (void)channel, (void)size;
    if (type != HCI_EVENT_PACKET || hci_event_packet_get_type(p) != HCI_EVENT_GATTSERVICE_META) return;
    switch (hci_event_gattservice_meta_get_subevent_code(p)) {
    case GATTSERVICE_SUBEVENT_HID_SERVICE_CONNECTED: {
        uint16_t cid = gattservice_subevent_hid_service_connected_get_hids_cid(p);
        for (int i = 0; i < NLE; i++) {
            lec_t *l = LE[i];
            if (!l || !l->hid || l->hids_cid != cid) continue;
            if (gattservice_subevent_hid_service_connected_get_status(p)) {
                l->status = ERR_BT_SERVICE;
                l->hids_cid = 0;
                gap_disconnect(l->con);
            } else {
                hid_lost();
                hids_cid = cid;
                hid_open = true;
                l->status = 0;
                hid_remember(l->addr, true, (uint8_t)l->type);
                note("Bluetooth: %s connected", bd_addr_to_str(l->addr));
            }
            l->done = true;
        }
        break;
    }
    case GATTSERVICE_SUBEVENT_HID_REPORT: {
        uint16_t cid = gattservice_subevent_hid_report_get_hids_cid(p);
        if (cid != hids_cid) break;
        uint8_t svc = gattservice_subevent_hid_report_get_service_index(p);
        hid_report(hids_host_descriptor_storage_get_descriptor_data(cid, svc), hids_host_descriptor_storage_get_descriptor_len(cid, svc),
                   gattservice_subevent_hid_report_get_report(p), gattservice_subevent_hid_report_get_report_len(p));
        break;
    }
    case GATTSERVICE_SUBEVENT_HID_SERVICE_DISCONNECTED:
        if (gattservice_subevent_hid_service_disconnected_get_hids_cid(p) == hids_cid) hid_lost();
        break;
    default:
        break;
    }
}

static void setup_hid(void) {
    hid_host_init(hid_store, sizeof hid_store);
    hid_host_register_packet_handler(hid_handler);
    hids_host_init(hids_store, sizeof hids_store);
}

/* a slot that waits for a remembered LE keyboard to advertise */
static int hid_le_slot(const bd_addr_t a, bd_addr_type_t type) {
    for (int i = 0; i < NLE; i++)
        if (LE[i] && LE[i]->hid) {
            if (LE[i]->auto_on) gap_auto_connection_stop(LE[i]->type, LE[i]->addr);
            if (LE[i]->connected) gap_disconnect(LE[i]->con);
            le_free(i);
        }
    int i = le_new();
    if (i < 0) return -1;
    memcpy(LE[i]->addr, a, 6);
    LE[i]->type = type;
    LE[i]->hid = true;
    return i;
}

static void hid_reconnect_all(void) {
    hid_dev_t d;
    if (!tlv || tlv->get_tag(tlv_ctx, TAG_HID, (uint8_t *)&d, sizeof d) != sizeof d || !d.le) return;
    int i = hid_le_slot(d.addr, (bd_addr_type_t)d.type);
    if (i < 0) return;
    gap_auto_connection_start(LE[i]->type, LE[i]->addr);
    LE[i]->auto_on = true;
}

int bt_hid_connect(const uint8_t addr[6]) {
    bt_why = NULL;
    if (!bt_is_on()) return fail(ERR_BT_OFF, "Bluetooth is off (BT-ON starts it)");
    bt_hid_disconnect();
    bd_addr_t a;
    memcpy(a, addr, 6);
    if (found_le(addr)) {
        int i = hid_le_slot(a, le_type(addr));
        if (i < 0) return fail(ERR_HW_BUSY, "too many Low Energy devices are open");
        lec_t *l = LE[i];
        if (gap_connect(l->addr, l->type)) {
            le_free(i);
            return fail(ERR_HW_BUSY, "Bluetooth is busy connecting to another device");
        }
        int r = wait_for(&l->done, 60000); /* time to type a passkey */
        if (r || l->status || !hid_open) {
            if (l->auto_on) gap_auto_connection_stop(l->type, l->addr);
            if (!l->connected) gap_connect_cancel();
            else gap_disconnect(l->con);
            le_free(i);
            return r && r != ERR_HW_TIMEOUT ? r : fail(ERR_BT_CONNECT, "%s did not connect as a keyboard or gamepad", bd_addr_to_str(a));
        }
        return 0;
    }
    hid_done = false;
    uint16_t cid;
    if (hid_host_connect(a, HID_PROTOCOL_MODE_REPORT, &cid)) return fail(ERR_HW_BUSY, "Bluetooth is busy");
    hid_cid = cid;
    int r = wait_for(&hid_done, 60000);
    if (r || hid_status || !hid_open) {
        if (hid_cid) hid_host_disconnect(hid_cid);
        hid_cid = 0;
        return r && r != ERR_HW_TIMEOUT ? r : fail(ERR_BT_CONNECT, "%s did not connect as a keyboard or gamepad", bd_addr_to_str(a));
    }
    return 0;
}

void bt_hid_disconnect(void) {
    if (hid_cid) hid_host_disconnect(hid_cid);
    hid_cid = 0;
    for (int i = 0; i < NLE; i++)
        if (LE[i] && LE[i]->hid) {
            if (LE[i]->auto_on) gap_auto_connection_stop(LE[i]->type, LE[i]->addr);
            if (LE[i]->hids_cid) hids_host_disconnect(LE[i]->hids_cid);
            if (LE[i]->connected) gap_disconnect(LE[i]->con);
            le_free(i);
        }
    hid_lost();
}

/* ---------------------------------------------------------------- sound to headphones */
/* A2DP source: SBC at 44.1 or 48 kHz, stereo.  While the stream plays,
 * the sound engine renders for it (audio.c stops the PWM), 10 ms at a time
 * from a timer, as BTstack's a2dp_source_demo does. */
#define SBC_STORE 1030
static uint8_t sbc_caps[] = {(AVDTP_SBC_44100 << 4) | (AVDTP_SBC_48000 << 4) | AVDTP_SBC_STEREO, 0xFF, 2, 53};
static uint8_t sbc_config[4];

static struct {
    uint16_t cid;
    uint8_t seid;
    volatile bool done;
    int status;
    bool connected, streaming;
    bd_addr_t addr;
    int rate;
    btstack_sbc_encoder_bluedroid_t enc_state;
    const btstack_sbc_encoder_t *enc;
    uint8_t *store;
    int count, max_payload;
    bool ready;
    uint32_t rtp, last_ms, acc, samples;
    btstack_timer_source_t timer;
} A;

bool bt_audio_streaming(void) { return A.streaming; }

static void audio_send(void) {
    int frame = A.enc->sbc_buffer_length(&A.enc_state);
    int n = frame ? A.count / frame : 0;
    A.store[0] = (uint8_t)n; /* the SBC media header: the frame count */
    a2dp_source_stream_send_media_payload_rtp(A.cid, A.seid, 0, A.rtp, A.store, (uint16_t)(A.count + 1));
    A.rtp += (uint32_t)n * A.enc->num_audio_frames(&A.enc_state);
    A.count = 0;
    A.ready = false;
}

static void audio_tick(btstack_timer_source_t *t) {
    btstack_run_loop_set_timer(t, 10);
    btstack_run_loop_add_timer(t);
    uint32_t now = btstack_run_loop_get_time_ms();
    uint32_t ms = A.last_ms ? now - A.last_ms : 10;
    A.last_ms = now;
    A.acc += ms * (uint32_t)A.rate;
    A.samples += A.acc / 1000;
    A.acc %= 1000;
    if (A.ready) return;
    int per = A.enc->num_audio_frames(&A.enc_state), len = A.enc->sbc_buffer_length(&A.enc_state);
    if (A.samples > (uint32_t)A.rate / 5) A.samples = (uint32_t)per; /* a long gap: do not catch up */
    while (A.samples >= (uint32_t)per && A.max_payload - A.count >= len) {
        int16_t pcm[2 * 128];
        if (per > 128) break;
        if (audio_bt_active())
            snd_render(pcm, per);
        else
            memset(pcm, 0, sizeof pcm);
        A.enc->encode_signed_16(&A.enc_state, pcm, &A.store[1 + A.count]);
        A.count += A.enc->sbc_buffer_length(&A.enc_state);
        A.samples -= (uint32_t)per;
    }
    if (A.count + len > A.max_payload) {
        A.ready = true;
        a2dp_source_stream_endpoint_request_can_send_now(A.cid, A.seid);
    }
}

static void audio_start(void) {
    A.max_payload = btstack_min(a2dp_max_media_payload_size(A.cid, A.seid), SBC_STORE);
    A.count = 0;
    A.ready = false;
    A.last_ms = 0;
    A.acc = 0;
    A.samples = 0;
    A.streaming = true;
    audio_bt_route(true, (uint32_t)A.rate);
    btstack_run_loop_remove_timer(&A.timer);
    btstack_run_loop_set_timer_handler(&A.timer, audio_tick);
    btstack_run_loop_set_timer(&A.timer, 10);
    btstack_run_loop_add_timer(&A.timer);
}

static void audio_stop(void) {
    btstack_run_loop_remove_timer(&A.timer);
    if (A.streaming) audio_bt_route(false, 0);
    A.streaming = false;
}

static void a2dp_handler(uint8_t type, uint16_t channel, uint8_t *p, uint16_t size) {
    (void)channel, (void)size;
    if (type != HCI_EVENT_PACKET || hci_event_packet_get_type(p) != HCI_EVENT_A2DP_META) return;
    switch (hci_event_a2dp_meta_get_subevent_code(p)) {
    case A2DP_SUBEVENT_SIGNALING_CONNECTION_ESTABLISHED:
        if (a2dp_subevent_signaling_connection_established_get_status(p)) {
            A.status = ERR_BT_CONNECT;
            A.done = true;
            break;
        }
        A.cid = a2dp_subevent_signaling_connection_established_get_a2dp_cid(p);
        A.connected = true;
        break;
    case A2DP_SUBEVENT_SIGNALING_MEDIA_CODEC_SBC_CONFIGURATION: {
        A.rate = a2dp_subevent_signaling_media_codec_sbc_configuration_get_sampling_frequency(p);
        avdtp_channel_mode_t cm = (avdtp_channel_mode_t)a2dp_subevent_signaling_media_codec_sbc_configuration_get_channel_mode(p);
        btstack_sbc_channel_mode_t mode = cm == AVDTP_CHANNEL_MODE_JOINT_STEREO ? SBC_CHANNEL_MODE_JOINT_STEREO
                                          : cm == AVDTP_CHANNEL_MODE_DUAL_CHANNEL ? SBC_CHANNEL_MODE_DUAL_CHANNEL
                                          : cm == AVDTP_CHANNEL_MODE_MONO ? SBC_CHANNEL_MODE_MONO
                                                                          : SBC_CHANNEL_MODE_STEREO;
        A.enc = btstack_sbc_encoder_bluedroid_init_instance(&A.enc_state);
        A.enc->configure(&A.enc_state, SBC_MODE_STANDARD, a2dp_subevent_signaling_media_codec_sbc_configuration_get_block_length(p),
                         a2dp_subevent_signaling_media_codec_sbc_configuration_get_subbands(p),
                         (btstack_sbc_allocation_method_t)(a2dp_subevent_signaling_media_codec_sbc_configuration_get_allocation_method(p) - 1),
                         A.rate, a2dp_subevent_signaling_media_codec_sbc_configuration_get_max_bitpool_value(p), mode);
        break;
    }
    case A2DP_SUBEVENT_STREAM_ESTABLISHED:
        if (a2dp_subevent_stream_established_get_status(p)) {
            A.status = ERR_BT_CONNECT;
            A.done = true;
            break;
        }
        a2dp_source_start_stream(A.cid, A.seid);
        break;
    case A2DP_SUBEVENT_STREAM_STARTED:
        if (!A.enc) break;
        audio_start();
        A.status = 0;
        A.done = true;
        break;
    case A2DP_SUBEVENT_STREAMING_CAN_SEND_MEDIA_PACKET_NOW:
        if (A.streaming && A.count) audio_send();
        break;
    case A2DP_SUBEVENT_STREAM_SUSPENDED:
        audio_stop();
        break;
    case A2DP_SUBEVENT_STREAM_RELEASED:
        audio_stop();
        break;
    case A2DP_SUBEVENT_SIGNALING_CONNECTION_RELEASED:
        audio_stop();
        A.connected = false;
        A.cid = 0;
        A.done = true;
        if (!A.status) A.status = ERR_BT_CONNECT;
        break;
    default:
        break;
    }
}

static void setup_audio(void) {
    a2dp_source_init();
    a2dp_source_register_packet_handler(a2dp_handler);
    avdtp_stream_endpoint_t *ep = a2dp_source_create_stream_endpoint(AVDTP_AUDIO, AVDTP_CODEC_SBC, sbc_caps, sizeof sbc_caps,
                                                                     sbc_config, sizeof sbc_config);
    if (!ep) return;
    avdtp_set_preferred_sampling_frequency(ep, 44100);
    A.seid = avdtp_local_seid(ep);
    a2dp_source_create_sdp_record(a2dp_sdp, sdp_create_service_record_handle(), AVDTP_SOURCE_FEATURE_MASK_PLAYER, NULL, NULL);
    sdp_register_service(a2dp_sdp);
}

int bt_audio_connect(const uint8_t addr[6]) {
    bt_why = NULL;
    if (!bt_is_on()) return fail(ERR_BT_OFF, "Bluetooth is off (BT-ON starts it)");
    if (!A.seid) return fail(ERR_UNSUPPORTED, "no memory for the audio stream");
    bt_audio_disconnect();
    if (!A.store) A.store = malloc(SBC_STORE);
    if (!A.store) return fail(ERR_ALLOCATE, "no memory for the audio stream");
    memcpy(A.addr, addr, 6);
    A.done = false;
    A.status = 0;
    A.enc = NULL;
    uint16_t cid;
    if (a2dp_source_establish_stream(A.addr, &cid)) return fail(ERR_HW_BUSY, "Bluetooth is busy");
    A.cid = cid;
    int r = wait_for(&A.done, 60000);
    if (r || A.status || !A.streaming) {
        if (A.cid) a2dp_source_disconnect(A.cid);
        return r && r != ERR_HW_TIMEOUT ? r : fail(ERR_BT_CONNECT, "%s did not take a sound stream", bd_addr_to_str(A.addr));
    }
    return 0;
}

void bt_audio_disconnect(void) {
    audio_stop();
    if (A.cid && A.connected) {
        a2dp_source_disconnect(A.cid);
        uint64_t end = hal_us() + 2000000u;
        while (A.connected && hal_us() < end) hal_poll();
    }
    A.cid = 0;
    A.connected = false;
}

/* ---------------------------------------------------------------- the main loop's part */
void bt_service(void) {
    if (!bt_is_on()) return;
    console_service();
    for (int i = 0; i < NSTREAMS; i++)
        if (ST[i].kind != ST_FREE && ST[i].state == SS_OPEN && ST[i].tn && !ST[i].sending) kick(&ST[i]);
    if (rep_code && hid_open && hal_us() >= rep_at) {
        io_key_push(rep_code);
        rep_at = hal_us() + 40000u;
    }
}

void bt_report(void (*line)(const char *)) {
    char b[100], a[18];
    if (!bt_is_on()) {
        line("Bluetooth: off");
        return;
    }
    bt_address(a);
    snprintf(b, sizeof b, "Bluetooth: on, \"%s\", %s", name, a);
    line(b);
    if (!flash_ok)
        line("Pairings: not kept (no room in flash)");
    else if (flash_err) {
        snprintf(b, sizeof b, "Pairings: NOT saved, writing flash failed (%d)", flash_err);
        line(b);
    } else
        line("Pairings: kept in flash");
    int links = 0;
    for (int i = 0; i < NSTREAMS; i++) links += ST[i].kind != ST_FREE && ST[i].state == SS_OPEN && !ST[i].console;
    int les = 0;
    for (int i = 0; i < NLE; i++) les += LE[i] && !LE[i]->hid && LE[i]->connected;
    snprintf(b, sizeof b, "Serial links: %d    LE devices: %d", links, les);
    line(b);
    snprintf(b, sizeof b, "Keyboard or gamepad: %s", hid_open ? "connected" : "none");
    line(b);
    if (A.streaming)
        snprintf(b, sizeof b, "Sound: to %s, %d Hz", bd_addr_to_str(A.addr), A.rate);
    else
        snprintf(b, sizeof b, "Sound: %s", A.connected ? "connected, not playing" : "the PicoCalc's speakers");
    line(b);
    snprintf(b, sizeof b, "Console: %s", !console_on ? "off" : bt_console_connected() ? "on, a terminal is connected" : "on, waiting");
    line(b);
}
#endif
