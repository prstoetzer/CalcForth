/*
 * Linux stand-in for the Pico 2 W's radio, so the network code can be
 * tested on a computer (make host-net, run as root).  lwIP runs on a TAP
 * interface "cf0": the CalcForth side is 10.77.0.2 and the computer is
 * 10.77.0.1, which also serves as router and DNS server for the tests.
 *
 * Wi-Fi itself is simulated.  WIFI-SCAN finds three networks; joining
 * "CalcLab" with the password "forth2012" (or the open "Coffee Shop")
 * brings the link up, a wrong password or another name fails the way the
 * real radio does.
 *
 * SPDX-License-Identifier: MIT
 */
#ifdef CALCFORTH_NET
#include <stdio.h>
#include <string.h>
#include <fcntl.h>
#include <unistd.h>
#include <time.h>
#include <sys/ioctl.h>
#include <sys/socket.h>
#include <sys/random.h>
#include <net/if.h>
#include <linux/if_tun.h>
#include <arpa/inet.h>
#include <netinet/in.h>
#define LWIP_DONT_PROVIDE_BYTEORDER_FUNCTIONS
#include "lwip/init.h"
#include "lwip/netif.h"
#include "lwip/etharp.h"
#include "lwip/timeouts.h"
#include "lwip/dns.h"
#include "netif/ethernet.h"
#include "net.h"

static int tap_fd = -1;
static struct netif nif;
static bool ready, sta_on;
static int link_state = LINK_DOWN, join_result;
static uint64_t join_due;
static void (*scan_cb)(const wifi_ap_t *ap);
static uint64_t scan_until;
static bool scan_sent;
static const uint8_t mac[6] = {0x02, 0xCF, 0x04, 0x7A, 0x00, 0x02};

/* tests can make the access point vanish: while this file exists the
 * radio loses the link and cannot find any network */
#define DROP_FILE "/tmp/calcforth-drop-link"
static bool ap_gone(void) { return access(DROP_FILE, F_OK) == 0; }


/* lwIP's clock and random numbers; mbedTLS's entropy */
u32_t sys_now(void) {
    struct timespec ts;
    clock_gettime(CLOCK_MONOTONIC, &ts);
    return (u32_t)(ts.tv_sec * 1000 + ts.tv_nsec / 1000000);
}
unsigned int lwip_port_rand(void) {
    unsigned int r = 0;
    if (getrandom(&r, sizeof r, 0) != (ssize_t)sizeof r) r = (unsigned)time(NULL);
    return r;
}
int mbedtls_hardware_poll(void *data, unsigned char *out, size_t len, size_t *olen) {
    (void)data;
    *olen = getrandom(out, len, 0) == (ssize_t)len ? len : 0;
    return *olen == len ? 0 : -1;
}

static err_t tap_output(struct netif *n, struct pbuf *p) {
    uint8_t buf[1600];
    u16_t len = pbuf_copy_partial(p, buf, sizeof buf, 0);
    return write(tap_fd, buf, len) == len ? ERR_OK : ERR_IF;
}

static err_t tap_netif_init(struct netif *n) {
    n->name[0] = 'c';
    n->name[1] = 'f';
    n->output = etharp_output;
    n->linkoutput = tap_output;
    n->mtu = 1500;
    n->hwaddr_len = 6;
    memcpy(n->hwaddr, mac, 6);
    n->flags = NETIF_FLAG_BROADCAST | NETIF_FLAG_ETHARP | NETIF_FLAG_ETHERNET;
    return ERR_OK;
}

static int open_tap(void) {
    tap_fd = open("/dev/net/tun", O_RDWR | O_NONBLOCK);
    if (tap_fd < 0) return ERR_NO_WIFI;
    struct ifreq ifr;
    memset(&ifr, 0, sizeof ifr);
    ifr.ifr_flags = IFF_TAP | IFF_NO_PI;
    snprintf(ifr.ifr_name, IFNAMSIZ, "cf0");
    if (ioctl(tap_fd, TUNSETIFF, &ifr) < 0) {
        close(tap_fd);
        tap_fd = -1;
        return ERR_NO_WIFI;
    }
    /* the computer's side of the link */
    int s = socket(AF_INET, SOCK_DGRAM, 0);
    struct sockaddr_in *sin = (struct sockaddr_in *)&ifr.ifr_addr;
    memset(&ifr.ifr_ifru, 0, sizeof ifr.ifr_ifru);
    sin->sin_family = AF_INET;
    inet_pton(AF_INET, "10.77.0.1", &sin->sin_addr);
    ioctl(s, SIOCSIFADDR, &ifr);
    inet_pton(AF_INET, "255.255.255.0", &sin->sin_addr);
    ioctl(s, SIOCSIFNETMASK, &ifr);
    memset(&ifr.ifr_ifru, 0, sizeof ifr.ifr_ifru);
    ioctl(s, SIOCGIFFLAGS, &ifr);
    ifr.ifr_flags |= IFF_UP | IFF_RUNNING;
    ioctl(s, SIOCSIFFLAGS, &ifr);
    close(s);
    return 0;
}

bool wifi_hw_present(void) { return true; }
bool wifi_hw_ready(void) { return ready; }

int wifi_hw_init(const char cc[2]) {
    (void)cc;
    if (ready) return 0;
    if (open_tap()) return ERR_NO_WIFI;
    lwip_init();
    netif_add(&nif, IP4_ADDR_ANY4, IP4_ADDR_ANY4, IP4_ADDR_ANY4, NULL, tap_netif_init, ethernet_input);
    netif_set_default(&nif);
    ready = true;
    return 0;
}

static void link_up(bool up) {
    if (up) {
        ip4_addr_t ip, mask, gw;
        IP4_ADDR(&ip, 10, 77, 0, 2);
        IP4_ADDR(&mask, 255, 255, 255, 0);
        IP4_ADDR(&gw, 10, 77, 0, 1);
        netif_set_addr(&nif, &ip, &mask, &gw);
        ip_addr_t dns;
        IP_ADDR4(&dns, 10, 77, 0, 1);
        dns_setserver(0, &dns);
        netif_set_link_up(&nif);
        netif_set_up(&nif);
    } else {
        netif_set_down(&nif);
        netif_set_link_down(&nif);
        netif_set_addr(&nif, IP4_ADDR_ANY4, IP4_ADDR_ANY4, IP4_ADDR_ANY4);
    }
}

void wifi_hw_sta(bool on) {
    if (!on && link_state == LINK_UP) link_up(false);
    if (!on) link_state = LINK_DOWN;
    sta_on = on;
}

int wifi_hw_scan_start(void (*cb)(const wifi_ap_t *ap)) {
    if (!sta_on) return ERR_WIFI_FAIL;
    scan_cb = cb;
    scan_sent = false;
    scan_until = hal_us() + 1200000u;
    return 0;
}

bool wifi_hw_scan_active(void) { return scan_cb && hal_us() < scan_until; }

static void deliver_scan(void) {
    static const wifi_ap_t fake[] = {
        {"CalcLab", -48, 6, 4, {0x02, 0x11, 0x22, 0x33, 0x44, 0x55}},
        {"Neighbours 5G", -71, 11, 6, {0x02, 0x11, 0x22, 0x33, 0x44, 0x66}},
        {"Coffee Shop", -80, 1, 0, {0x02, 0x11, 0x22, 0x33, 0x44, 0x77}},
        {"CalcLab", -63, 6, 4, {0x02, 0x11, 0x22, 0x33, 0x44, 0x56}}, /* a second access point */
    };
    for (unsigned i = 0; i < sizeof fake / sizeof fake[0]; i++) scan_cb(&fake[i]);
}

int wifi_hw_join_attempts(const char *pass) { return pass[0] ? 3 : 1; }

int wifi_hw_join(const char *ssid, const char *pass, int attempt) {
    if (!sta_on) return ERR_WIFI_FAIL;
    if (link_state == LINK_UP) link_up(false);
    link_state = LINK_JOIN;
    uint64_t now = hal_us();
    if (ap_gone()) {
        join_result = LINK_NONET;
        join_due = now + 500000u;
    } else if (!strcmp(ssid, "CalcLab")) {
        join_result = !strcmp(pass, "forth2012") ? LINK_UP : LINK_BADAUTH;
        join_due = now + (join_result == LINK_UP ? 400000u : 300000u);
    } else if (!strcmp(ssid, "Coffee Shop")) {
        join_result = pass[0] ? LINK_BADAUTH : LINK_UP;
        join_due = now + 300000u;
    } else {
        join_result = LINK_NONET;
        join_due = now + 500000u;
    }
    (void)attempt;
    return 0;
}

void wifi_hw_leave(void) {
    if (link_state == LINK_UP) link_up(false);
    if (sta_on) link_state = LINK_DOWN;
}

int wifi_hw_link(void) {
    if (link_state == LINK_JOIN && hal_us() >= join_due) {
        link_state = join_result;
        if (link_state == LINK_UP) link_up(true);
    }
    return link_state;
}

int wifi_hw_rssi(void) { return link_state == LINK_UP ? -48 : 0; }
void wifi_hw_mac(uint8_t m[6]) { memcpy(m, mac, 6); }
struct netif *wifi_hw_netif(void) { return &nif; }
void wifi_hw_led(bool on) { (void)on; }
void wifi_hw_set_hostname(const char *name) { netif_set_hostname(&nif, name); }

void wifi_hw_poll(void) {
    if (!ready) return;
    if (link_state == LINK_UP && ap_gone()) {
        link_up(false);
        link_state = LINK_DOWN;
    }
    if (scan_cb && !scan_sent && hal_us() + 900000u > scan_until) {
        scan_sent = true;
        deliver_scan();
    }
    uint8_t buf[1600];
    for (int k = 0; k < 32; k++) {
        ssize_t n = read(tap_fd, buf, sizeof buf);
        if (n <= 0) break;
        if (!netif_is_up(&nif)) continue;
        struct pbuf *p = pbuf_alloc(PBUF_RAW, (u16_t)n, PBUF_POOL);
        if (!p) break;
        pbuf_take(p, buf, (u16_t)n);
        if (nif.input(p, &nif) != ERR_OK) pbuf_free(p);
    }
    sys_check_timeouts();
}
#endif
