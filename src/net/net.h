/*
 * CalcForth networking: Wi-Fi, TCP/UDP connections, DNS, TLS and the
 * services built on them.  The protocol code (net_*.c) runs on lwIP and
 * is shared by the Pico 2 W firmware and the Linux test build; each
 * platform supplies the Wi-Fi layer (wifi_cyw43.c, src/host/net_host.c).
 *
 * Everything runs in the interpreter's thread: lwIP is polled from
 * hal_poll(), and words that wait for the network keep polling, so the
 * keyboard (Brk / Ctrl-C) and the other services stay alive.
 *
 * SPDX-License-Identifier: MIT
 */
#ifndef CF_NET_H
#define CF_NET_H

#include <stdint.h>
#include <stdbool.h>
#include "forth.h"
#include "hal.h"

struct netif;

/* ---------------- Wi-Fi hardware (per platform) ---------------- */

enum { LINK_DOWN = 0, LINK_JOIN = 1, LINK_NOIP = 2, LINK_UP = 3, LINK_FAIL = -1, LINK_NONET = -2, LINK_BADAUTH = -3 };

typedef struct {
    char ssid[33];
    int rssi;
    int channel;
    int security; /* bit 0 WEP/privacy, bit 1 WPA, bit 2 WPA2/WPA3 */
    uint8_t bssid[6];
} wifi_ap_t;

bool wifi_hw_present(void);                    /* is there a radio at all? */
int  wifi_hw_init(const char country[2]);      /* power the radio up; 0 or ior */
bool wifi_hw_ready(void);
void wifi_hw_sta(bool on);                     /* station interface up/down */
int  wifi_hw_scan_start(void (*cb)(const wifi_ap_t *ap));
bool wifi_hw_scan_active(void);
int  wifi_hw_join(const char *ssid, const char *pass, int attempt); /* attempt picks the security mode */
int  wifi_hw_join_attempts(const char *pass);  /* how many security modes are worth trying */
void wifi_hw_leave(void);
int  wifi_hw_link(void);                       /* LINK_... */
int  wifi_hw_rssi(void);
void wifi_hw_mac(uint8_t mac[6]);
struct netif *wifi_hw_netif(void);
void wifi_hw_poll(void);                       /* run the driver and lwIP */
void wifi_hw_led(bool on);
void wifi_hw_set_hostname(const char *name);

/* ---------------- connection state (net_lwip.c) ---------------- */

void net_init(void);
void net_poll(void);                    /* from hal_poll */
bool net_up(void);                      /* joined, with an IP address */
uint32_t net_ip(void);                  /* addresses are host-order integers */
uint32_t net_netmask(void);
uint32_t net_gateway(void);
uint32_t net_dns(int i);

/* wait helper: one poll step; ior on Brk, Ctrl-C or the deadline (0 = none) */
int net_wait(uint64_t deadline_us);
uint64_t net_deadline(uint32_t ms);

/* Wi-Fi joining, with retries over the security modes */
int  net_wifi_on(void);
void net_wifi_off(void);
int  net_wifi_join(const char *ssid, const char *pass); /* starts in the background */
int  net_wifi_wait(uint32_t ms);                        /* 0 once up, else ior */
void net_wifi_leave(void);
int  net_wifi_state(void);       /* LINK_... including our own join progress */
const char *net_wifi_ssid(void);
void net_set_country(const char *cc);
const char *net_country(void);
void net_set_hostname(const char *name);
const char *net_hostname(void);

/* ---------------- sockets ---------------- */

typedef struct nsock nsock_t;
extern const stream_ops_t net_tcp_ops;  /* file ids for TCP and TLS connections */
extern const stream_ops_t net_listen_ops;
extern const stream_ops_t net_udp_ops;

int  net_resolve(const char *host, uint32_t *ip);
int  net_connect(const char *host, int port, bool tls, nsock_t **out);
int  net_listen(int port, nsock_t **out);
int  net_accept(nsock_t *ls, nsock_t **out);
bool net_accept_ready(nsock_t *ls);
int  net_udp_open(int port, nsock_t **out);
int  net_udp_send(nsock_t *s, const void *buf, uint32_t n, uint32_t ip, int port);
int  net_udp_recv(nsock_t *s, void *buf, uint32_t n, uint32_t *got, uint32_t *ip, int *port);
int  net_available(nsock_t *s);         /* bytes ready to read, -1 at end */
void net_set_timeout(nsock_t *s, uint32_t ms);
void net_peer(nsock_t *s, uint32_t *ip, int *port);
int  net_read(nsock_t *s, void *buf, uint32_t n, uint32_t *got);
int  net_write(nsock_t *s, const void *buf, uint32_t n);
int  net_getc(nsock_t *s);              /* next byte, -1 at end, or an ior < -1 */
int  net_close(nsock_t *s);
int  net_register(nsock_t *s, const stream_ops_t *ops, cell *fid); /* give it a file id */

int  net_ping(uint32_t ip, uint32_t timeout_ms, uint32_t *us);

/* TLS certificates: PEM text (NUL-terminated), or NULL to stop checking */
int  net_tls_set_ca(const char *pem, size_t len, int *count);
bool net_tls_verifying(void);

/* time */
int  net_ntp_sync(bool wait);           /* start (and optionally wait for) an NTP query */
void net_set_ntp_server(const char *name);
const char *net_ntp_server(void);
int  net_ntp_state(void);               /* 0 idle, 1 busy, 2 done, <0 failed */
typedef struct {
    const char *server;
    bool busy;           /* a query is under way */
    int last_ior;        /* 1 never tried, 0 good, <0 why the last attempt failed */
    bool synced;         /* has an answer set the clock since start-up? */
    uint64_t ago_us;     /* since that answer */
    uint32_t from;       /* the server that gave it (host byte order) */
    int64_t moved_us;    /* how far it moved the clock */
    bool was_set;        /* had the clock been set before it? */
    uint32_t rtt_us;     /* round trip */
    int64_t next_in_us;  /* until the next automatic sync, -1 if none is planned */
} ntp_info_t;
void net_ntp_info(ntp_info_t *i);

/* SSH connections (ssh.c): file ids whose bytes are a session's */
extern const stream_ops_t ssh_ops;
int ssh_stream_available(void *h);      /* as net_available */
nsock_t *ssh_stream_socket(void *h);

/* remote console (net_telnet.c) */
int  telnet_start(int port);
void telnet_stop(void);
void telnet_poll(void);
void telnet_set_password(const char *pw);
bool telnet_connected(void);
void telnet_link_changed(bool up);

/* HTTP (net_http.c) */
/* the longest URL, with its query: GitHub sends release files from signed
 * addresses of about 950 characters, and other file stores' are longer */
#define HTTP_MAX_URL 1536
int  http_open(const char *method, const char *url, const void *body, uint32_t blen, const char *ctype,
               cell *fid, int *status);
int  http_last_status(void);
int  http_add_header(const char *h, int n);   /* for the next request only */
int64_t http_last_length(void);               /* the last body's Content-Length, or -1 */
const char *http_last_type(void);             /* the last response's Content-Type (lower case), or "" */
int  http_url_include(const char *url, cell *fid);

/* status line text, e.g. "WiFi" (words_sys.c calls this) */
const char *net_status_text(void);

#endif
