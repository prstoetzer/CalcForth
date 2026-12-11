/*
 * Wi-Fi on the Pico 2 W's CYW43439, through the Pico SDK's cyw43_arch
 * in polling mode: net_poll() calls cyw43_arch_poll(), which runs the
 * radio driver and lwIP's timers.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include "pico/cyw43_arch.h"
#include "pico/cyw43_driver.h"
#include "hardware/clocks.h"
#include "lwip/netif.h"
#include "net.h"

static bool ready, sta_on;
static void (*scan_user_cb)(const wifi_ap_t *ap);

bool wifi_hw_present(void) { return true; }
bool wifi_hw_ready(void) { return ready; }

int wifi_hw_init(const char cc[2]) {
    if (ready) return 0;
#if CYW43_PIO_CLOCK_DIV_DYNAMIC
    /* the radio's SPI bus runs at the system clock / (2 x divider): keep it
     * at 37.5 MHz or below whatever OPTION CPU-SPEED chose */
    uint32_t div = (clock_get_hz(clk_sys) + 74999999u) / 75000000u;
    cyw43_set_pio_clkdiv_int_frac8(div < 1 ? 1 : div, 0);
#endif
    if (cyw43_arch_init_with_country(CYW43_COUNTRY(cc[0], cc[1], 0))) return ERR_NO_WIFI;
    ready = true;
    return 0;
}

void wifi_hw_sta(bool on) {
    if (!ready || on == sta_on) return;
    if (on)
        cyw43_arch_enable_sta_mode();
    else
        cyw43_arch_disable_sta_mode();
    sta_on = on;
}

static int scan_result(void *env, const cyw43_ev_scan_result_t *r) {
    if (!r || !scan_user_cb) return 0;
    wifi_ap_t ap;
    memset(&ap, 0, sizeof ap);
    int n = r->ssid_len > 32 ? 32 : r->ssid_len;
    memcpy(ap.ssid, r->ssid, (size_t)n);
    ap.rssi = r->rssi;
    ap.channel = r->channel;
    ap.security = r->auth_mode;
    memcpy(ap.bssid, r->bssid, 6);
    scan_user_cb(&ap);
    return 0;
}

int wifi_hw_scan_start(void (*cb)(const wifi_ap_t *ap)) {
    cyw43_wifi_scan_options_t opts;
    memset(&opts, 0, sizeof opts);
    scan_user_cb = cb;
    return cyw43_wifi_scan(&cyw43_state, &opts, NULL, scan_result) ? ERR_WIFI_FAIL : 0;
}

bool wifi_hw_scan_active(void) { return cyw43_wifi_scan_active(&cyw43_state); }

/* The driver cannot tell WPA2 from WPA3 networks when scanning, so a
 * join tries WPA2 first, then WPA2/WPA3 (SAE), then WPA/WPA2 mixed. */
static const uint32_t auth_modes[] = {CYW43_AUTH_WPA2_AES_PSK, CYW43_AUTH_WPA3_WPA2_AES_PSK,
                                      CYW43_AUTH_WPA2_MIXED_PSK};

int wifi_hw_join_attempts(const char *pass) { return pass[0] ? 3 : 1; }

int wifi_hw_join(const char *ssid, const char *pass, int attempt) {
    uint32_t auth = pass[0] ? auth_modes[attempt % 3] : CYW43_AUTH_OPEN;
    return cyw43_arch_wifi_connect_async(ssid, pass[0] ? pass : NULL, auth) ? ERR_WIFI_FAIL : 0;
}

void wifi_hw_leave(void) {
    if (ready) cyw43_wifi_leave(&cyw43_state, CYW43_ITF_STA);
}

int wifi_hw_link(void) {
    if (!ready || !sta_on) return LINK_DOWN;
    return cyw43_tcpip_link_status(&cyw43_state, CYW43_ITF_STA);
}

int wifi_hw_rssi(void) {
    int32_t rssi = 0;
    if (!ready || cyw43_wifi_get_rssi(&cyw43_state, &rssi)) return 0;
    return (int)rssi;
}

void wifi_hw_mac(uint8_t mac[6]) {
    memset(mac, 0, 6);
    if (ready) cyw43_wifi_get_mac(&cyw43_state, CYW43_ITF_STA, mac);
}

struct netif *wifi_hw_netif(void) { return &cyw43_state.netif[CYW43_ITF_STA]; }

void wifi_hw_poll(void) {
    if (ready) cyw43_arch_poll();
}

void wifi_hw_led(bool on) {
    if (ready) cyw43_arch_gpio_put(CYW43_WL_GPIO_LED_PIN, on);
}

void wifi_hw_set_hostname(const char *name) {
    /* the driver names the interface when it comes up; ours replaces that */
    if (ready) netif_set_hostname(&cyw43_state.netif[CYW43_ITF_STA], name);
}
