/*
 * CalcForth network core on lwIP's raw "altcp" API: Wi-Fi join state,
 * TCP and TLS connections, listeners, UDP, DNS, ping and NTP.
 *
 * lwIP calls back into this file only from inside net_poll(); the
 * callbacks just update the socket records, and the words that wait for
 * data keep polling, so nothing here runs behind the interpreter's back.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include <stdio.h>
#include <stdlib.h>
#include "lwip/opt.h"
#include "lwip/netif.h"
#include "lwip/dns.h"
#include "lwip/udp.h"
#include "lwip/raw.h"
#include "lwip/tcp.h"
#include "lwip/icmp.h"
#include "lwip/inet_chksum.h"
#include "lwip/prot/ip4.h"
#include "lwip/altcp.h"
#include "lwip/altcp_tcp.h"
#include "lwip/altcp_tls.h"
#include "mbedtls/ssl.h"
#include "mbedtls/x509_crt.h"
#include "mbedtls/platform_time.h"
#include "net.h"
#if CALCFORTH_BT
#include "bt.h"
#endif

#define NSOCKS 12
#define BACKLOG 4
#define NDGRAM 4
#define DEFAULT_TIMEOUT_MS 30000
#define CONNECT_TIMEOUT_MS 20000
#define DNS_TIMEOUT_MS 10000
#define TLS_CHUNK 1024 /* stays below MBEDTLS_SSL_OUT_CONTENT_LEN */

enum { NS_FREE, NS_TCP, NS_LISTEN, NS_UDP };

struct nsock {
    int kind;
    bool tls, connected, eof;
    int err;                    /* ior once the connection has failed */
    struct altcp_pcb *pcb;
    struct udp_pcb *upcb;
    struct altcp_tls_config *cfg;
    struct pbuf *rx;            /* received, not yet read */
    uint32_t timeout_ms;        /* for reads and writes; 0 = wait for ever */
    nsock_t *parent;            /* accepted, waiting in its listener's queue */
    nsock_t *pending[BACKLOG];  /* listener: accepted connections */
    int npending;
    struct {
        struct pbuf *p;
        ip_addr_t addr;
        u16_t port;
    } dq[NDGRAM];               /* UDP: datagrams not yet read */
    int dq_head, dq_count;
    ip_addr_t peer;
    u16_t peer_port;
};

static nsock_t socks[NSOCKS];

mbedtls_ms_time_t mbedtls_ms_time(void) { return (mbedtls_ms_time_t)(hal_us() / 1000u); }

/* ---------------- helpers ---------------- */

static uint32_t ip_u32(const ip_addr_t *a) { return lwip_ntohl(ip4_addr_get_u32(ip_2_ip4(a))); }
static void u32_ip(uint32_t v, ip_addr_t *a) {
    memset(a, 0, sizeof *a);
    ip4_addr_set_u32(ip_2_ip4(a), lwip_htonl(v));
    IP_SET_TYPE(a, IPADDR_TYPE_V4);
}

uint64_t net_deadline(uint32_t ms) { return ms ? hal_us() + (uint64_t)ms * 1000u : 0; }

int net_wait(uint64_t deadline) {
    hal_poll();
    /* leave break_flag set so a loop that ignores the ior still stops */
    if (vm.break_flag) return ERR_INTERRUPT;
    if (deadline && hal_us() >= deadline) return ERR_NET_TIMEOUT;
    return 0;
}

static nsock_t *sock_new(int kind) {
    for (int i = 0; i < NSOCKS; i++) {
        if (socks[i].kind == NS_FREE) {
            nsock_t *s = &socks[i];
            memset(s, 0, sizeof *s);
            s->kind = kind;
            s->timeout_ms = DEFAULT_TIMEOUT_MS;
            return s;
        }
    }
    return NULL;
}

/* ---------------- TLS configuration ---------------- */

static struct altcp_tls_config *tls_cfg;
static bool tls_have_ca;

static struct altcp_tls_config *tls_get(void) {
    if (!tls_cfg) tls_cfg = altcp_tls_create_config_client(NULL, 0);
    return tls_cfg;
}

static bool cfg_in_use(struct altcp_tls_config *c) {
    for (int i = 0; i < NSOCKS; i++)
        if (socks[i].kind != NS_FREE && socks[i].cfg == c) return true;
    return false;
}

int net_tls_set_ca(const char *pem, size_t len, int *count) {
    struct altcp_tls_config *c;
    int n = 0;
    if (pem) {
        /* count what parses; mbedTLS wants the terminating NUL included */
        mbedtls_x509_crt chain;
        mbedtls_x509_crt_init(&chain);
        int r = mbedtls_x509_crt_parse(&chain, (const unsigned char *)pem, len + 1);
        for (mbedtls_x509_crt *x = &chain; r >= 0 && x && x->raw.len; x = x->next) n++;
        mbedtls_x509_crt_free(&chain);
        if (n == 0) return ERR_TLS_VERIFY;
        c = altcp_tls_create_config_client((const u8_t *)pem, len + 1);
    } else
        c = altcp_tls_create_config_client(NULL, 0);
    if (!c) return ERR_NET_NOMEM;
    if (tls_cfg && !cfg_in_use(tls_cfg)) altcp_tls_free_config(tls_cfg);
    tls_cfg = c;
    tls_have_ca = pem != NULL;
    if (count) *count = n;
    return 0;
}

bool net_tls_verifying(void) { return tls_have_ca; }

/* ---------------- TCP callbacks ---------------- */

static err_t tcp_recv_cb(void *arg, struct altcp_pcb *pcb, struct pbuf *p, err_t err) {
    nsock_t *s = (nsock_t *)arg;
    if (!s) {
        if (p) {
            altcp_recved(pcb, p->tot_len);
            pbuf_free(p);
        }
        return ERR_OK;
    }
    if (!p) {
        s->eof = true;
        return ERR_OK;
    }
    if (err != ERR_OK) {
        pbuf_free(p);
        return ERR_OK;
    }
    /* pbuf chains count in 16 bits: refuse for now, lwIP offers it again */
    if (s->rx && (uint32_t)s->rx->tot_len + p->tot_len > 0xF000u) return ERR_MEM;
    if (s->rx)
        pbuf_cat(s->rx, p);
    else
        s->rx = p;
    return ERR_OK;
}

static void tcp_err_cb(void *arg, err_t err) {
    nsock_t *s = (nsock_t *)arg;
    if (!s) return;
    s->pcb = NULL; /* lwIP has already freed it */
    s->eof = true;
    if (!s->connected)
        s->err = err == ERR_RST ? ERR_NET_REFUSED
               : (s->tls && err == ERR_CLSD) ? ERR_TLS_HANDSHAKE
               : err == ERR_ABRT ? ERR_NET_TIMEOUT
                                 : ERR_NET_RESET;
    else if (err != ERR_CLSD)
        s->err = ERR_NET_RESET;
}

static err_t tcp_sent_cb(void *arg, struct altcp_pcb *pcb, u16_t len) { return ERR_OK; }

static err_t tcp_connected_cb(void *arg, struct altcp_pcb *pcb, err_t err) {
    nsock_t *s = (nsock_t *)arg;
    if (s) s->connected = true;
    return ERR_OK;
}

static void tcp_attach(nsock_t *s, struct altcp_pcb *pcb) {
    s->pcb = pcb;
    altcp_arg(pcb, s);
    altcp_recv(pcb, tcp_recv_cb);
    altcp_sent(pcb, tcp_sent_cb);
    altcp_err(pcb, tcp_err_cb);
}

/* ---------------- DNS ---------------- */

static struct {
    uint32_t token;
    int state; /* 0 waiting, 1 found, -1 failed */
    ip_addr_t addr;
} dns_req;

static void dns_cb(const char *name, const ip_addr_t *ip, void *arg) {
    if ((uint32_t)(uintptr_t)arg != dns_req.token) return; /* an abandoned lookup */
    if (ip) {
        dns_req.addr = *ip;
        dns_req.state = 1;
    } else
        dns_req.state = -1;
}

int net_resolve(const char *host, uint32_t *ip) {
    ip_addr_t a;
    if (ipaddr_aton(host, &a)) {
        *ip = ip_u32(&a);
        return 0;
    }
    if (!net_up()) return ERR_NET_DOWN;
    dns_req.token++;
    dns_req.state = 0;
    err_t e = dns_gethostbyname(host, &a, dns_cb, (void *)(uintptr_t)dns_req.token);
    if (e == ERR_OK) {
        *ip = ip_u32(&a);
        return 0;
    }
    if (e != ERR_INPROGRESS) return ERR_NET_HOST;
    uint64_t dl = net_deadline(DNS_TIMEOUT_MS);
    while (dns_req.state == 0) {
        int r = net_wait(dl);
        if (r) {
            dns_req.token++;
            return r == ERR_NET_TIMEOUT ? ERR_NET_HOST : r;
        }
    }
    if (dns_req.state < 0) return ERR_NET_HOST;
    *ip = ip_u32(&dns_req.addr);
    return 0;
}

/* ---------------- TCP and TLS connections ---------------- */

int net_connect(const char *host, int port, bool tls, nsock_t **out) {
    *out = NULL;
    if (port <= 0 || port > 65535) return ERR_RANGE;
    if (!net_up()) return ERR_NET_DOWN;
    uint32_t ip;
    int r = net_resolve(host, &ip);
    if (r) return r;
    nsock_t *s = sock_new(NS_TCP);
    if (!s) return ERR_NET_NOMEM;
    struct altcp_pcb *pcb;
    if (tls) {
        struct altcp_tls_config *cfg = tls_get();
        pcb = cfg ? altcp_tls_new(cfg, IPADDR_TYPE_V4) : NULL;
        if (pcb) {
            s->cfg = cfg;
            /* SNI, and the name the certificate must match */
            mbedtls_ssl_set_hostname((mbedtls_ssl_context *)altcp_tls_context(pcb), host);
        }
    } else
        pcb = altcp_tcp_new_ip_type(IPADDR_TYPE_V4);
    if (!pcb) {
        s->kind = NS_FREE;
        return ERR_NET_NOMEM;
    }
    s->tls = tls;
    tcp_attach(s, pcb);
    u32_ip(ip, &s->peer);
    s->peer_port = (u16_t)port;
    err_t e = altcp_connect(pcb, &s->peer, (u16_t)port, tcp_connected_cb);
    if (e != ERR_OK) {
        net_close(s);
        return e == ERR_MEM ? ERR_NET_NOMEM : ERR_NET_REFUSED;
    }
    uint64_t dl = net_deadline(CONNECT_TIMEOUT_MS);
    while (!s->connected && !s->err && s->pcb) {
        r = net_wait(dl);
        if (r) {
            net_close(s);
            return r;
        }
    }
    if (!s->connected || !s->pcb) {
        r = s->err ? s->err : ERR_NET_RESET;
        net_close(s);
        return r;
    }
    if (tls && tls_have_ca) {
        uint32_t flags = mbedtls_ssl_get_verify_result((mbedtls_ssl_context *)altcp_tls_context(s->pcb));
        if (flags) {
            net_close(s);
            return ERR_TLS_VERIFY;
        }
    }
    *out = s;
    return 0;
}

int net_available(nsock_t *s) {
    if (s->kind == NS_UDP) return s->dq_count ? s->dq[s->dq_head].p->tot_len : 0;
    if (s->rx) return s->rx->tot_len;
    return (s->eof || !s->pcb) ? -1 : 0;
}

void net_set_timeout(nsock_t *s, uint32_t ms) { s->timeout_ms = ms; }

void net_peer(nsock_t *s, uint32_t *ip, int *port) {
    *ip = ip_u32(&s->peer);
    *port = s->peer_port;
}

int net_read(nsock_t *s, void *buf, uint32_t n, uint32_t *got) {
    *got = 0;
    if (s->kind != NS_TCP) return ERR_UNSUPPORTED;
    uint64_t dl = net_deadline(s->timeout_ms);
    while (!s->rx) {
        if (s->eof || !s->pcb) return s->err;
        int r = net_wait(dl);
        if (r) return r;
    }
    uint16_t k = (uint16_t)(n < s->rx->tot_len ? n : s->rx->tot_len);
    k = pbuf_copy_partial(s->rx, buf, k, 0);
    s->rx = pbuf_free_header(s->rx, k);
    if (s->pcb) altcp_recved(s->pcb, k);
    *got = k;
    return 0;
}

int net_getc(nsock_t *s) {
    uint8_t c;
    uint32_t got;
    int r = net_read(s, &c, 1, &got);
    if (r) return r;
    return got ? c : -1;
}

int net_write(nsock_t *s, const void *buf, uint32_t n) {
    const uint8_t *p = (const uint8_t *)buf;
    if (s->kind != NS_TCP) return ERR_UNSUPPORTED;
    uint64_t dl = net_deadline(s->timeout_ms ? s->timeout_ms : DEFAULT_TIMEOUT_MS);
    while (n) {
        if (!s->pcb) return s->err ? s->err : ERR_NET_CLOSED;
        uint32_t room = altcp_sndbuf(s->pcb);
        uint32_t k = n < room ? n : room;
        if (s->tls && k > TLS_CHUNK) k = TLS_CHUNK;
        err_t e = ERR_MEM;
        if (k) e = altcp_write(s->pcb, p, (u16_t)k, TCP_WRITE_FLAG_COPY | (n > k ? TCP_WRITE_FLAG_MORE : 0));
        if (e == ERR_MEM) {
            /* send buffer full: push what is queued and wait for ACKs */
            altcp_output(s->pcb);
            int r = net_wait(dl);
            if (r) return r;
            continue;
        }
        if (e != ERR_OK) return ERR_NET_RESET;
        p += k;
        n -= k;
    }
    altcp_output(s->pcb);
    return 0;
}

int net_close(nsock_t *s) {
    if (s->kind == NS_FREE) return ERR_CLOSE_FILE;
    if (s->kind == NS_LISTEN) {
        for (int i = 0; i < s->npending; i++) net_close(s->pending[i]);
        s->npending = 0;
    }
    if (s->pcb) {
        altcp_arg(s->pcb, NULL);
        if (s->kind == NS_LISTEN)
            altcp_accept(s->pcb, NULL);
        else {
            altcp_recv(s->pcb, NULL);
            altcp_sent(s->pcb, NULL);
            altcp_err(s->pcb, NULL);
        }
        if (altcp_close(s->pcb) != ERR_OK) altcp_abort(s->pcb);
        s->pcb = NULL;
    }
    if (s->upcb) {
        udp_recv(s->upcb, NULL, NULL);
        udp_remove(s->upcb);
        s->upcb = NULL;
    }
    if (s->rx) pbuf_free(s->rx);
    s->rx = NULL;
    while (s->dq_count) {
        pbuf_free(s->dq[s->dq_head].p);
        s->dq_head = (s->dq_head + 1) % NDGRAM;
        s->dq_count--;
    }
    struct altcp_tls_config *cfg = s->cfg;
    s->kind = NS_FREE;
    s->cfg = NULL;
    /* a configuration replaced by TLS-CA goes once nothing uses it */
    if (cfg && cfg != tls_cfg && !cfg_in_use(cfg)) altcp_tls_free_config(cfg);
    return 0;
}

/* ---------------- listening ---------------- */

static err_t accept_cb(void *arg, struct altcp_pcb *newpcb, err_t err) {
    nsock_t *ls = (nsock_t *)arg;
    if (!ls || err != ERR_OK || !newpcb) return ERR_VAL;
    nsock_t *s = ls->npending < BACKLOG ? sock_new(NS_TCP) : NULL;
    if (!s) {
        altcp_abort(newpcb);
        return ERR_ABRT;
    }
    tcp_attach(s, newpcb);
    s->connected = true;
    s->parent = ls;
    ip_addr_copy(s->peer, *altcp_get_ip(newpcb, 0));
    s->peer_port = altcp_get_port(newpcb, 0);
    ls->pending[ls->npending++] = s;
    return ERR_OK;
}

int net_listen(int port, nsock_t **out) {
    *out = NULL;
    if (port <= 0 || port > 65535) return ERR_RANGE;
    if (!net_up()) return ERR_NET_DOWN;
    nsock_t *s = sock_new(NS_LISTEN);
    if (!s) return ERR_NET_NOMEM;
    struct altcp_pcb *pcb = altcp_tcp_new_ip_type(IPADDR_TYPE_V4);
    if (!pcb) {
        s->kind = NS_FREE;
        return ERR_NET_NOMEM;
    }
    /* let a program listen again straight after closing */
    ip_set_option((struct tcp_pcb *)pcb->state, SOF_REUSEADDR);
    if (altcp_bind(pcb, IP_ANY_TYPE, (u16_t)port) != ERR_OK) {
        altcp_close(pcb);
        s->kind = NS_FREE;
        return ERR_NET_INUSE;
    }
    struct altcp_pcb *lp = altcp_listen_with_backlog(pcb, BACKLOG);
    if (!lp) {
        altcp_close(pcb);
        s->kind = NS_FREE;
        return ERR_NET_NOMEM;
    }
    s->pcb = lp;
    s->timeout_ms = 0;
    s->peer_port = (u16_t)port;
    altcp_arg(lp, s);
    altcp_accept(lp, accept_cb);
    *out = s;
    return 0;
}

bool net_accept_ready(nsock_t *ls) { return ls->kind == NS_LISTEN && ls->npending > 0; }

int net_accept(nsock_t *ls, nsock_t **out) {
    *out = NULL;
    if (ls->kind != NS_LISTEN) return ERR_UNSUPPORTED;
    uint64_t dl = net_deadline(ls->timeout_ms);
    while (!ls->npending) {
        if (!ls->pcb) return ERR_NET_CLOSED;
        int r = net_wait(dl);
        if (r) return r;
    }
    nsock_t *s = ls->pending[0];
    memmove(ls->pending, ls->pending + 1, (size_t)(--ls->npending) * sizeof ls->pending[0]);
    s->parent = NULL;
    *out = s;
    return 0;
}

/* ---------------- UDP ---------------- */

static void udp_recv_cb(void *arg, struct udp_pcb *pcb, struct pbuf *p, const ip_addr_t *addr, u16_t port) {
    nsock_t *s = (nsock_t *)arg;
    if (!s || s->dq_count >= NDGRAM) {
        pbuf_free(p);
        return;
    }
    int i = (s->dq_head + s->dq_count) % NDGRAM;
    s->dq[i].p = p;
    ip_addr_copy(s->dq[i].addr, *addr);
    s->dq[i].port = port;
    s->dq_count++;
}

int net_udp_open(int port, nsock_t **out) {
    *out = NULL;
    if (port < 0 || port > 65535) return ERR_RANGE;
    if (!wifi_hw_ready()) return ERR_NET_DOWN;
    nsock_t *s = sock_new(NS_UDP);
    if (!s) return ERR_NET_NOMEM;
    s->upcb = udp_new_ip_type(IPADDR_TYPE_V4);
    if (!s->upcb) {
        s->kind = NS_FREE;
        return ERR_NET_NOMEM;
    }
    if (udp_bind(s->upcb, IP_ANY_TYPE, (u16_t)port) != ERR_OK) {
        udp_remove(s->upcb);
        s->upcb = NULL;
        s->kind = NS_FREE;
        return ERR_NET_INUSE;
    }
    udp_recv(s->upcb, udp_recv_cb, s);
    s->peer_port = s->upcb->local_port;
    *out = s;
    return 0;
}

int net_udp_send(nsock_t *s, const void *buf, uint32_t n, uint32_t ip, int port) {
    if (s->kind != NS_UDP) return ERR_UNSUPPORTED;
    if (port <= 0 || port > 65535 || n > 1472) return ERR_RANGE;
    if (!net_up()) return ERR_NET_DOWN;
    struct pbuf *p = pbuf_alloc(PBUF_TRANSPORT, (u16_t)n, PBUF_RAM);
    if (!p) return ERR_NET_NOMEM;
    memcpy(p->payload, buf, n);
    ip_addr_t a;
    u32_ip(ip, &a);
    err_t e = udp_sendto(s->upcb, p, &a, (u16_t)port);
    pbuf_free(p);
    return e == ERR_OK ? 0 : e == ERR_MEM ? ERR_NET_NOMEM : ERR_NET_HOST;
}

int net_udp_recv(nsock_t *s, void *buf, uint32_t n, uint32_t *got, uint32_t *ip, int *port) {
    *got = 0;
    *ip = 0;
    *port = 0;
    if (s->kind != NS_UDP) return ERR_UNSUPPORTED;
    uint64_t dl = net_deadline(s->timeout_ms);
    while (!s->dq_count) {
        int r = net_wait(dl);
        if (r) return r;
    }
    struct pbuf *p = s->dq[s->dq_head].p;
    *got = pbuf_copy_partial(p, buf, (u16_t)(n < p->tot_len ? n : p->tot_len), 0);
    *ip = ip_u32(&s->dq[s->dq_head].addr);
    *port = s->dq[s->dq_head].port;
    pbuf_free(p);
    s->dq_head = (s->dq_head + 1) % NDGRAM;
    s->dq_count--;
    return 0;
}

/* ---------------- file ids ---------------- */

static int ops_read(void *h, void *buf, uint32_t n, uint32_t *got) { return net_read((nsock_t *)h, buf, n, got); }
static int ops_write(void *h, const void *buf, uint32_t n) { return net_write((nsock_t *)h, buf, n); }
static int ops_flush(void *h) {
    nsock_t *s = (nsock_t *)h;
    if (s->pcb) altcp_output(s->pcb);
    return 0;
}
static int ops_close(void *h) { return net_close((nsock_t *)h); }
static int ops_no_read(void *h, void *buf, uint32_t n, uint32_t *got) {
    *got = 0;
    return ERR_UNSUPPORTED;
}
static int ops_no_write(void *h, const void *buf, uint32_t n) { return ERR_UNSUPPORTED; }

static int ops_timeout(void *h, uint32_t ms) {
    net_set_timeout((nsock_t *)h, ms);
    return 0;
}
static int ops_available(void *h) { return net_available((nsock_t *)h); }

const stream_ops_t net_tcp_ops = {ops_read, ops_write, ops_flush, ops_close, ops_timeout, ops_available};
const stream_ops_t net_listen_ops = {ops_no_read, ops_no_write, NULL, ops_close, ops_timeout, NULL};
const stream_ops_t net_udp_ops = {ops_no_read, ops_no_write, NULL, ops_close, ops_timeout, NULL};

int net_register(nsock_t *s, const stream_ops_t *ops, cell *fid) {
    int r = file_open_stream(ops, s, fid);
    if (r) net_close(s);
    return r;
}

/* ---------------- ping ---------------- */

#define PING_ID 0xCF04
static struct raw_pcb *ping_pcb;
static u16_t ping_seq;
static uint64_t ping_reply;

static u8_t ping_recv(void *arg, struct raw_pcb *pcb, struct pbuf *p, const ip_addr_t *addr) {
    if (p->tot_len >= PBUF_IP_HLEN + sizeof(struct icmp_echo_hdr) && pbuf_remove_header(p, PBUF_IP_HLEN) == 0) {
        struct icmp_echo_hdr *e = (struct icmp_echo_hdr *)p->payload;
        if (e->type == ICMP_ER && e->id == PING_ID && e->seqno == lwip_htons(ping_seq)) {
            ping_reply = hal_us();
            pbuf_free(p);
            return 1;
        }
        pbuf_add_header(p, PBUF_IP_HLEN);
    }
    return 0;
}

int net_ping(uint32_t ip, uint32_t timeout_ms, uint32_t *us) {
    *us = 0;
    if (!net_up()) return ERR_NET_DOWN;
    if (!ping_pcb) {
        ping_pcb = raw_new(IP_PROTO_ICMP);
        if (!ping_pcb) return ERR_NET_NOMEM;
        raw_recv(ping_pcb, ping_recv, NULL);
        raw_bind(ping_pcb, IP_ADDR_ANY);
    }
    const u16_t len = sizeof(struct icmp_echo_hdr) + 32;
    struct pbuf *p = pbuf_alloc(PBUF_IP, len, PBUF_RAM);
    if (!p) return ERR_NET_NOMEM;
    struct icmp_echo_hdr *e = (struct icmp_echo_hdr *)p->payload;
    ICMPH_TYPE_SET(e, ICMP_ECHO);
    ICMPH_CODE_SET(e, 0);
    e->chksum = 0;
    e->id = PING_ID;
    e->seqno = lwip_htons(++ping_seq);
    for (int i = 0; i < 32; i++) ((uint8_t *)p->payload)[sizeof(struct icmp_echo_hdr) + i] = (uint8_t)('a' + i % 26);
    e->chksum = inet_chksum(e, len);
    ip_addr_t a;
    u32_ip(ip, &a);
    ping_reply = 0;
    uint64_t t0 = hal_us();
    err_t err = raw_sendto(ping_pcb, p, &a);
    pbuf_free(p);
    if (err != ERR_OK) return ERR_NET_HOST;
    uint64_t dl = net_deadline(timeout_ms);
    while (!ping_reply) {
        int r = net_wait(dl);
        if (r) return r;
    }
    *us = (uint32_t)(ping_reply - t0);
    return 0;
}

/* ---------------- NTP ---------------- */
/* The clock is set from NTP each time the network comes up and every six
 * hours after that; a failed attempt is tried again after one, two,
 * four ... minutes, at most an hour apart.  The server's receive and
 * transmit times and the round trip put the clock within a few
 * milliseconds of the server's. */
#define NTP_EVERY_US (6ull * 3600u * 1000000u)
#define NTP_RETRY_FIRST_US (60ull * 1000000u)
#define NTP_RETRY_MAX_US (3600ull * 1000000u)

static char ntp_server[64] = "pool.ntp.org";
static struct udp_pcb *ntp_pcb;
static int ntp_st; /* 0 idle, 1 looking up, 2 waiting for the answer, 3 done, <0 ior */
static ip_addr_t ntp_addr;
static int ntp_tries;
static uint64_t ntp_due; /* when the step in progress gives up */
static uint32_t ntp_token;
static uint64_t ntp_t1;   /* hal_us() as the request left; also its cookie */
static uint64_t ntp_next; /* hal_us() of the next automatic sync, 0 if none is planned */
static uint64_t ntp_retry = NTP_RETRY_FIRST_US;
/* what the last attempts did, for .NTP */
static int ntp_last_ior = 1; /* 1 never tried, 0 good, <0 why it failed */
static uint64_t ntp_last_ok; /* hal_us() of the last good answer, 0 none */
static int64_t ntp_moved_us; /* how far that answer moved the clock */
static bool ntp_was_set;     /* had the clock been set before it? */
static uint32_t ntp_rtt_us;
static ip_addr_t ntp_from;

void net_set_ntp_server(const char *name) { snprintf(ntp_server, sizeof ntp_server, "%s", name); }
const char *net_ntp_server(void) { return ntp_server; }
int net_ntp_state(void) { return ntp_st == 3 ? 2 : ntp_st > 0 ? 1 : ntp_st; }

void net_ntp_info(ntp_info_t *i) {
    uint64_t now = hal_us();
    i->server = ntp_server;
    i->busy = ntp_st == 1 || ntp_st == 2;
    i->last_ior = ntp_last_ior;
    i->ago_us = ntp_last_ok ? now - ntp_last_ok : 0;
    i->synced = ntp_last_ok != 0;
    i->from = ntp_last_ok ? ip_u32(&ntp_from) : 0;
    i->moved_us = ntp_moved_us;
    i->was_set = ntp_was_set;
    i->rtt_us = ntp_rtt_us;
    i->next_in_us = ntp_next ? (ntp_next > now ? (int64_t)(ntp_next - now) : 0) : -1;
}

static uint32_t be32(const uint8_t *b) {
    return (uint32_t)b[0] << 24 | (uint32_t)b[1] << 16 | (uint32_t)b[2] << 8 | b[3];
}

static void put_be32(uint8_t *b, uint32_t v) {
    b[0] = (uint8_t)(v >> 24);
    b[1] = (uint8_t)(v >> 16);
    b[2] = (uint8_t)(v >> 8);
    b[3] = (uint8_t)v;
}

/* NTP timestamp (seconds since 1900, 32.32 fixed point) to unix microseconds */
static int64_t ntp_us(const uint8_t *b) {
    uint32_t s = be32(b), f = be32(b + 4);
    int64_t t = (int64_t)s - 2208988800LL;
    if (s < 0x80000000u) t += 4294967296LL; /* NTP era 1, from 2036 */
    return t * 1000000 + (int64_t)(((uint64_t)f * 1000000u) >> 32);
}

static void ntp_finish(int ior) {
    uint64_t now = hal_us();
    ntp_st = ior ? ior : 3;
    ntp_last_ior = ior;
    if (ior == 0) {
        ntp_last_ok = now;
        ntp_next = now + NTP_EVERY_US;
        ntp_retry = NTP_RETRY_FIRST_US;
    } else {
        ntp_next = now + ntp_retry;
        ntp_retry = ntp_retry * 2 > NTP_RETRY_MAX_US ? NTP_RETRY_MAX_US : ntp_retry * 2;
    }
}

static void ntp_send(void) {
    struct pbuf *p = pbuf_alloc(PBUF_TRANSPORT, 48, PBUF_RAM);
    if (!p) {
        ntp_finish(ERR_NET_NOMEM);
        return;
    }
    uint8_t *b = (uint8_t *)p->payload;
    memset(b, 0, 48);
    b[0] = 0x23; /* version 4, client */
    /* the transmit time field is only a cookie: the server echoes it back */
    ntp_t1 = hal_us();
    put_be32(b + 40, (uint32_t)(ntp_t1 >> 32) ^ 0x80000000u);
    put_be32(b + 44, (uint32_t)ntp_t1);
    udp_sendto(ntp_pcb, p, &ntp_addr, 123);
    pbuf_free(p);
    ntp_st = 2;
    ntp_due = hal_us() + 3000000u;
}

static void ntp_dns_cb(const char *name, const ip_addr_t *ip, void *arg) {
    if ((uint32_t)(uintptr_t)arg != ntp_token || ntp_st != 1) return;
    if (!ip) {
        ntp_finish(ERR_NET_HOST);
        return;
    }
    ntp_addr = *ip;
    ntp_send();
}

static void ntp_recv_cb(void *arg, struct udp_pcb *pcb, struct pbuf *p, const ip_addr_t *addr, u16_t port) {
    uint64_t t4 = hal_us();
    uint8_t b[48];
    if (ntp_st == 2 && port == 123 && p->tot_len >= 48 && pbuf_copy_partial(p, b, 48, 0) == 48 &&
        be32(b + 24) == ((uint32_t)(ntp_t1 >> 32) ^ 0x80000000u) && be32(b + 28) == (uint32_t)ntp_t1) {
        int leap = b[0] >> 6, mode = b[0] & 7, stratum = b[1];
        if (mode == 4 && stratum == 0) {
            ntp_finish(ERR_NET_REFUSED); /* "kiss of death": the server asks us to go away */
        } else if (mode == 4 && leap != 3 && stratum < 16 && be32(b + 40)) {
            int64_t t2 = ntp_us(b + 32), t3 = ntp_us(b + 40);
            int64_t rtt = (int64_t)(t4 - ntp_t1) - (t3 - t2);
            if (rtt < 0) rtt = 0;
            int64_t now = t3 + rtt / 2 + (int64_t)(hal_us() - t4);
            ntp_was_set = hal_time_valid();
            ntp_moved_us = now - hal_utc_us();
            hal_set_utc_us(now);
            ntp_rtt_us = (uint32_t)rtt;
            ntp_from = *addr;
            ntp_finish(0);
            extern void sys_status_update(void);
            extern bool io_idle(void);
            if (io_idle()) sys_status_update(); /* show the clock */
        }
    }
    pbuf_free(p);
}

int net_ntp_sync(bool wait) {
    if (!net_up()) return ERR_NET_DOWN;
    if (!ntp_pcb) {
        ntp_pcb = udp_new_ip_type(IPADDR_TYPE_V4);
        if (!ntp_pcb) {
            ntp_finish(ERR_NET_NOMEM); /* and try again later */
            return ERR_NET_NOMEM;
        }
        udp_bind(ntp_pcb, IP_ANY_TYPE, 0);
        udp_recv(ntp_pcb, ntp_recv_cb, NULL);
    }
    ntp_tries = 0;
    ntp_token++;
    ntp_next = 0; /* planned again when this attempt ends */
    ip_addr_t a;
    if (ipaddr_aton(ntp_server, &a)) {
        ntp_addr = a;
        ntp_send();
    } else {
        ntp_st = 1;
        ntp_due = hal_us() + 8000000u;
        err_t e = dns_gethostbyname(ntp_server, &a, ntp_dns_cb, (void *)(uintptr_t)ntp_token);
        if (e == ERR_OK) {
            ntp_addr = a;
            ntp_send();
        } else if (e != ERR_INPROGRESS)
            ntp_finish(ERR_NET_HOST);
    }
    if (!wait) return 0;
    while (ntp_st == 1 || ntp_st == 2) {
        int r = net_wait(0);
        if (r) return r;
    }
    return ntp_st == 3 ? 0 : ntp_st;
}

static void ntp_tick(void) {
    uint64_t now = hal_us();
    if (ntp_st == 1 || ntp_st == 2) {
        if (now > ntp_due) {
            if (ntp_st == 2 && ++ntp_tries < 3)
                ntp_send();
            else
                ntp_finish(ERR_NET_TIMEOUT);
        }
    } else if (ntp_next && now >= ntp_next && net_up())
        net_ntp_sync(false);
}

/* ---------------- Wi-Fi joining ---------------- */

static char country[3] = "XX";
static char hostname[33] = "picocalc";
static char join_ssid[33], join_pass[65];
static int join_attempt, join_attempts;
static int join_state; /* 0 idle, 1 joining, 2 joined, <0 failed (LINK_...) */
static uint64_t join_started, join_attempt_started;
static bool link_was_up;
/* after a network has worked once, keep rejoining it when it is lost */
static bool want_link, ever_up;
static uint64_t down_since;
#define REJOIN_US 20000000u

void net_set_country(const char *cc) {
    country[0] = (char)(cc[0] & 0x5F);
    country[1] = (char)(cc[1] & 0x5F);
    country[2] = 0;
}
const char *net_country(void) { return country; }
void net_set_hostname(const char *name) {
    snprintf(hostname, sizeof hostname, "%s", name);
    if (wifi_hw_ready()) wifi_hw_set_hostname(hostname);
}
const char *net_hostname(void) { return hostname; }
const char *net_wifi_ssid(void) { return join_ssid; }

/* the radio chip on, for Bluetooth, without joining a network */
int net_radio_on(void) {
    if (!wifi_hw_present()) return ERR_NO_WIFI;
    if (wifi_hw_ready()) return 0;
    int r = wifi_hw_init(country);
    if (!r) wifi_hw_set_hostname(hostname);
    return r;
}

int net_wifi_on(void) {
    if (!wifi_hw_present()) return ERR_NO_WIFI;
    if (!wifi_hw_ready()) {
        int r = wifi_hw_init(country);
        if (r) return r;
        wifi_hw_set_hostname(hostname);
    }
    wifi_hw_sta(true);
    return 0;
}

void net_wifi_leave(void) {
    want_link = false;
    if (wifi_hw_ready()) wifi_hw_leave();
    join_state = 0;
}

void net_wifi_off(void) {
    if (!wifi_hw_ready()) return;
    telnet_stop();
    /* drop every connection; the file ids stay valid and report the error */
    for (int i = 0; i < NSOCKS; i++) {
        nsock_t *s = &socks[i];
        if (s->kind == NS_FREE || !s->pcb) continue;
        altcp_arg(s->pcb, NULL);
        if (s->kind == NS_LISTEN) {
            altcp_accept(s->pcb, NULL);
            if (altcp_close(s->pcb) != ERR_OK) altcp_abort(s->pcb);
        } else {
            altcp_recv(s->pcb, NULL);
            altcp_sent(s->pcb, NULL);
            altcp_err(s->pcb, NULL);
            altcp_abort(s->pcb);
        }
        s->pcb = NULL;
        s->eof = true;
        s->err = ERR_NET_DOWN;
    }
    want_link = false;
    wifi_hw_leave();
    wifi_hw_sta(false);
    join_state = 0;
}

int net_wifi_join(const char *ssid, const char *pass) {
    int r = net_wifi_on();
    if (r) return r;
    snprintf(join_ssid, sizeof join_ssid, "%s", ssid);
    snprintf(join_pass, sizeof join_pass, "%s", pass);
    join_attempt = 0;
    join_attempts = wifi_hw_join_attempts(join_pass);
    want_link = true;
    ever_up = false;
    wifi_hw_leave();
    r = wifi_hw_join(join_ssid, join_pass, 0);
    if (r) {
        join_state = LINK_FAIL;
        return r;
    }
    join_state = 1;
    join_started = join_attempt_started = hal_us();
    return 0;
}

static int link_ior(int st) {
    return st == LINK_BADAUTH ? ERR_WIFI_AUTH : st == LINK_NONET ? ERR_WIFI_NONET : ERR_WIFI_FAIL;
}

int net_wifi_wait(uint32_t ms) {
    uint64_t dl = net_deadline(ms);
    for (;;) {
        if (join_state == 2 && net_up()) return 0;
        if (join_state < 0) return link_ior(join_state);
        if (join_state == 0) return net_up() ? 0 : ERR_NET_DOWN;
        int r = net_wait(dl);
        if (r) return r;
    }
}

int net_wifi_state(void) {
    if (!wifi_hw_ready()) return LINK_DOWN;
    int link = wifi_hw_link();
    if (join_state == 1) return link == LINK_NOIP ? LINK_NOIP : LINK_JOIN;
    if (join_state < 0) return join_state;
    return link;
}

static void status_changed(void) {
    extern bool io_idle(void);
    extern void sys_status_update(void);
    if (io_idle()) sys_status_update();
}

static void join_tick(void) {
    int link = wifi_hw_link();
    bool up = link == LINK_UP;
    uint64_t now = hal_us();
    if (up != link_was_up) {
        link_was_up = up;
        if (up) {
            if (join_state == 1) join_state = 2;
            ever_up = true;
            net_ntp_sync(false); /* set the clock whenever the network comes up */
        } else
            down_since = now;
        telnet_link_changed(up);
        status_changed();
    }
    /* lost a network that worked: try again now and then, as phones do */
    if (!up && want_link && ever_up && join_state != 1 && now - down_since > REJOIN_US) {
        down_since = now;
        join_attempt = 0;
        wifi_hw_leave();
        if (wifi_hw_join(join_ssid, join_pass, 0) == 0) {
            join_state = 1;
            join_attempt_started = now;
            status_changed();
        }
        return;
    }
    if (join_state != 1 || up) return;
    bool failed = link == LINK_FAIL || link == LINK_NONET || link == LINK_BADAUTH;
    /* DHCP may take a while after the radio has associated */
    bool slow = now - join_attempt_started > (link == LINK_NOIP ? 30000000u : 15000000u);
    if (!failed && !slow) return;
    if (++join_attempt < join_attempts) {
        /* try the next security mode (WPA2, then WPA3, ...) */
        wifi_hw_leave();
        if (wifi_hw_join(join_ssid, join_pass, join_attempt) == 0) {
            join_attempt_started = now;
            return;
        }
    }
    join_state = failed ? link : LINK_FAIL;
    down_since = now;
    status_changed();
}

/* ---------------- polling and state ---------------- */

static bool in_poll;
static uint64_t next_tick;

void net_init(void) {}

void net_poll(void) {
    if (in_poll || !wifi_hw_ready()) return;
    in_poll = true;
    wifi_hw_poll();
    uint64_t now = hal_us();
    if (now >= next_tick) {
        next_tick = now + 50000u;
        join_tick();
        ntp_tick();
    }
    telnet_poll();
#if CALCFORTH_BT
    bt_service();
#endif
    in_poll = false;
}

bool net_up(void) { return wifi_hw_ready() && wifi_hw_link() == LINK_UP; }

static struct netif *nif(void) { return wifi_hw_ready() ? wifi_hw_netif() : NULL; }
uint32_t net_ip(void) { return nif() ? lwip_ntohl(ip4_addr_get_u32(netif_ip4_addr(nif()))) : 0; }
uint32_t net_netmask(void) { return nif() ? lwip_ntohl(ip4_addr_get_u32(netif_ip4_netmask(nif()))) : 0; }
uint32_t net_gateway(void) { return nif() ? lwip_ntohl(ip4_addr_get_u32(netif_ip4_gw(nif()))) : 0; }
uint32_t net_dns(int i) {
    const ip_addr_t *a = dns_getserver((u8_t)i);
    return a ? ip_u32(a) : 0;
}

const char *net_status_text(void) {
    if (!wifi_hw_ready()) return NULL;
    int st = net_wifi_state();
    if (st == LINK_UP) return telnet_connected() ? "WiFi+T" : "WiFi";
    if (st == LINK_JOIN || st == LINK_NOIP) return "WiFi..";
    return NULL;
}
