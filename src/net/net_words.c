/*
 * CalcForth network words: Wi-Fi, connections as file ids, DNS, ping,
 * HTTP(S), NTP and the telnet console.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include <strings.h>
/* names and messages are cut to the buffer sizes on purpose */
#pragma GCC diagnostic ignored "-Wformat-truncation"
#include <stdio.h>
#include <stdlib.h>
#include "net.h"

#define CFG_DIR "/forth"
#define CFG_FILE "/forth/wifi.cfg"

static void check(int r) {
    if (r) forth_throw(r);
}

static void fail(int r, const char *what) {
    static char msg[160];
    snprintf(msg, sizeof msg, "%s", what);
    forth_throw_msg(r, msg);
}

static char *str_arg(void) { /* ( c-addr u -- ) as a C string */
    cell n = pop();
    return cstr_tmp((const char *)pop(), n);
}

static const char *parse_arg(void) {
    char *s;
    cell n = parse_name(&s);
    return n ? cstr_tmp(s, n) : NULL;
}

static void ip_text(uint32_t ip, char *buf, size_t n) {
    snprintf(buf, n, "%u.%u.%u.%u", (unsigned)(ip >> 24), (unsigned)(ip >> 16 & 255), (unsigned)(ip >> 8 & 255),
             (unsigned)(ip & 255));
}

static void put_ip(uint32_t ip) {
    char b[20];
    ip_text(ip, b, sizeof b);
    forth_puts(b);
}

static void puts_cr(const char *s) {
    forth_puts(s);
    forth_cr();
}

/* ---------------- Wi-Fi ---------------- */

static void w_wifi_on(void) { check(net_wifi_on()); }
static void w_wifi_off(void) { net_wifi_off(); }

static int check_credentials(const char *ssid, const char *pass) {
    size_t s = strlen(ssid), p = strlen(pass);
    if (s == 0 || s > 32) return ERR_ARG_TYPE;
    if (p != 0 && (p < 8 || p > 63)) return ERR_WIFI_AUTH; /* WPA passphrases are 8-63 characters */
    return 0;
}

static void w_wifi_join(void) { /* ( ssid u pass u -- ) */
    char pass[65], ssid[33];
    snprintf(pass, sizeof pass, "%s", str_arg());
    snprintf(ssid, sizeof ssid, "%s", str_arg());
    check(check_credentials(ssid, pass));
    check(net_wifi_join(ssid, pass));
}

static void w_wifi_connect(void) { /* ( ssid u pass u -- ior ) */
    char pass[65], ssid[33];
    snprintf(pass, sizeof pass, "%s", str_arg());
    snprintf(ssid, sizeof ssid, "%s", str_arg());
    int r = check_credentials(ssid, pass);
    if (!r) r = net_wifi_join(ssid, pass);
    if (!r) r = net_wifi_wait(60000);
    push(r);
}

static void w_wifi_wait(void) { push(FLAG(net_wifi_wait((uint32_t)pop()) == 0)); }
static void w_wifi_disconnect(void) { net_wifi_leave(); }
static void w_wifi_status(void) { push(net_wifi_state()); }
static void w_wifi_q(void) { push(FLAG(net_up())); }
static void w_rssi(void) { push(net_up() ? wifi_hw_rssi() : 0); }

static void w_wifi_country(void) {
    char *cc = str_arg();
    if (strlen(cc) != 2) forth_throw(ERR_ARG_TYPE);
    net_set_country(cc);
    if (wifi_hw_ready()) puts_cr("The country takes effect after REBOOT.");
}

static void w_wifi_hostname(void) {
    char *h = str_arg();
    if (!*h || strlen(h) > 32) forth_throw(ERR_ARG_TYPE);
    net_set_hostname(h);
}

/* scanning: results are merged by name, strongest signal kept */
#define MAXAP 32
static wifi_ap_t aps[MAXAP];
static int naps;

static void scan_cb(const wifi_ap_t *ap) {
    for (int i = 0; i < naps; i++)
        if (!strcmp(aps[i].ssid, ap->ssid)) {
            if (ap->rssi > aps[i].rssi) aps[i] = *ap;
            return;
        }
    if (naps < MAXAP) aps[naps++] = *ap;
}

static int do_scan(void) {
    int r = net_wifi_on();
    if (r) return r;
    naps = 0;
    r = wifi_hw_scan_start(scan_cb);
    if (r) return r;
    uint64_t dl = net_deadline(15000);
    while (wifi_hw_scan_active()) {
        r = net_wait(dl);
        if (r) return r;
    }
    /* strongest first */
    for (int i = 1; i < naps; i++)
        for (int j = i; j > 0 && aps[j].rssi > aps[j - 1].rssi; j--) {
            wifi_ap_t t = aps[j];
            aps[j] = aps[j - 1];
            aps[j - 1] = t;
        }
    return 0;
}

static const char *security(int s) {
    if (s & 4) return (s & 2) ? "WPA/WPA2" : "WPA2/3";
    if (s & 2) return "WPA";
    if (s & 1) return "WEP";
    return "open";
}

static void list_aps(bool numbered) {
    char line[80];
    for (int i = 0; i < naps; i++) {
        int k = 0;
        if (numbered) k = snprintf(line, sizeof line, "%2d ", i + 1);
        snprintf(line + k, sizeof line - (size_t)k, "%-24.24s %4d dBm ch%-3d %s", aps[i].ssid[0] ? aps[i].ssid : "(hidden)",
                 aps[i].rssi, aps[i].channel, security(aps[i].security));
        puts_cr(line);
    }
    if (!naps) puts_cr("No networks found.");
}

static void w_wifi_scan(void) {
    if (vm.out_col) forth_cr();
    puts_cr("Scanning...");
    check(do_scan());
    list_aps(false);
}

static const char *state_text(int st) {
    switch (st) {
    case LINK_UP: return "connected";
    case LINK_JOIN: return "joining";
    case LINK_NOIP: return "joined, waiting for an address";
    case LINK_BADAUTH: return "password rejected";
    case LINK_NONET: return "network not found";
    case LINK_FAIL: return "connection failed";
    default: return "not connected";
    }
}

static void w_dot_wifi(void) {
    char line[96], a[20], b[20];
    if (vm.out_col) forth_cr();
    if (!wifi_hw_ready()) {
        puts_cr("Wi-Fi is off (WIFI-ON or WIFI-SETUP starts it).");
        return;
    }
    int st = net_wifi_state();
    const char *ssid = net_wifi_ssid();
    if (st == LINK_UP)
        snprintf(line, sizeof line, "Wi-Fi: connected to %s, %d dBm", ssid, wifi_hw_rssi());
    else if (ssid[0])
        snprintf(line, sizeof line, "Wi-Fi: %s (%s)", state_text(st), ssid);
    else
        snprintf(line, sizeof line, "Wi-Fi: %s", state_text(st));
    puts_cr(line);
    if (st == LINK_UP) {
        ip_text(net_ip(), a, sizeof a);
        ip_text(net_netmask(), b, sizeof b);
        snprintf(line, sizeof line, "Address  %-15s  mask %s", a, b);
        puts_cr(line);
        ip_text(net_gateway(), a, sizeof a);
        ip_text(net_dns(0), b, sizeof b);
        snprintf(line, sizeof line, "Gateway  %-15s  DNS %s", a, b);
        puts_cr(line);
    }
    uint8_t m[6];
    wifi_hw_mac(m);
    snprintf(line, sizeof line, "MAC      %02x:%02x:%02x:%02x:%02x:%02x  host %s (%s)", m[0], m[1], m[2], m[3], m[4],
             m[5], net_hostname(), net_country());
    puts_cr(line);
    if (telnet_connected()) puts_cr("A telnet client is connected.");
}

/* ---------------- saved settings ---------------- */

static bool read_cfg(char *ssid, char *pass, char *cc) {
    void *h;
    if (!fs_ready() || fs_open(CFG_FILE, FS_READ, &h)) return false;
    char buf[400];
    uint32_t got = 0;
    fs_read(h, buf, sizeof buf - 1, &got);
    fs_close(h);
    buf[got] = 0;
    ssid[0] = pass[0] = 0;
    for (char *line = strtok(buf, "\r\n"); line; line = strtok(NULL, "\r\n")) {
        if (!strncmp(line, "ssid=", 5)) snprintf(ssid, 33, "%s", line + 5);
        if (!strncmp(line, "password=", 9)) snprintf(pass, 65, "%s", line + 9);
        if (!strncmp(line, "country=", 8) && strlen(line + 8) == 2) memcpy(cc, line + 8, 3);
    }
    return ssid[0] != 0;
}

static int write_cfg(const char *ssid, const char *pass) {
    fs_stat_t st;
    if (!fs_ready()) return ERR_NO_MEDIA;
    if (fs_stat(CFG_DIR, &st) || !st.exists) fs_mkdir(CFG_DIR);
    void *h;
    int r = fs_open(CFG_FILE, FS_WRITE | FS_CREATE | FS_TRUNC, &h);
    if (r) return r;
    char buf[300];
    int n = snprintf(buf, sizeof buf,
                     "# CalcForth Wi-Fi settings: WIFI-SETUP writes this file, WIFI-FORGET deletes it.\n"
                     "ssid=%s\npassword=%s\ncountry=%s\n",
                     ssid, pass, net_country());
    uint32_t put;
    r = fs_write(h, buf, (uint32_t)n, &put);
    fs_close(h);
    return r ? ERR_WRITE_FILE : 0;
}

/* at start-up: join the saved network in the background */
void net_boot(void) {
    char ssid[33], pass[65], cc[3] = "";
    if (!wifi_hw_present()) return;
    if (!read_cfg(ssid, pass, cc)) {
        puts_cr("Wi-Fi: WIFI-SETUP connects to a network");
        return;
    }
    if (cc[0]) net_set_country(cc);
    if (net_wifi_join(ssid, pass) == 0) {
        char line[64];
        snprintf(line, sizeof line, "Wi-Fi: joining %s", ssid);
        puts_cr(line);
    } else
        puts_cr("Wi-Fi: the radio did not start");
}

static void w_wifi_forget(void) {
    fs_stat_t st;
    if (fs_ready() && !fs_stat(CFG_FILE, &st) && st.exists) fs_delete(CFG_FILE);
}

/* a password typed without showing it */
static int read_secret(char *buf, int max) {
    int n = 0;
    for (;;) {
        int k = forth_key_raw() & 0xFF;
        if (k == K_ENTER || k == '\n') break;
        if (k == K_ESC) return -1;
        if ((k == K_BS || k == 127) && n > 0) {
            n--;
            forth_puts("\b \b");
        } else if (k >= ' ' && k < 127 && n < max - 1) {
            buf[n++] = (char)k;
            forth_emit('*');
        }
    }
    buf[n] = 0;
    forth_cr();
    return n;
}

static void w_wifi_setup(void) {
    char line[80], ssid[33], pass[65];
    if (vm.out_col) forth_cr();
    puts_cr("Scanning for networks...");
    check(do_scan());
    list_aps(true);
    forth_puts("Network number or name (Enter cancels): ");
    cell n = forth_accept(line, 32);
    forth_cr();
    if (n <= 0) return;
    line[n] = 0;
    char *end;
    long k = strtol(line, &end, 10);
    if (*end == 0 && k >= 1 && k <= naps)
        snprintf(ssid, sizeof ssid, "%s", aps[k - 1].ssid);
    else
        snprintf(ssid, sizeof ssid, "%s", line);
    bool open = false;
    for (int i = 0; i < naps; i++)
        if (!strcmp(aps[i].ssid, ssid) && aps[i].security == 0) open = true;
    pass[0] = 0;
    if (!open) {
        forth_puts("Password: ");
        if (read_secret(pass, sizeof pass) < 0) return;
    }
    int r = check_credentials(ssid, pass);
    if (r) fail(r, "a Wi-Fi password has 8 to 63 characters");
    snprintf(line, sizeof line, "Connecting to %s...", ssid);
    puts_cr(line);
    r = net_wifi_join(ssid, pass);
    if (!r) r = net_wifi_wait(60000);
    if (r) fail(r, ssid);
    forth_puts("Connected, address ");
    put_ip(net_ip());
    forth_cr();
    if (!fs_ready()) return;
    forth_puts("Connect to this network at start-up? (y/n) ");
    int a = forth_key_raw() & 0xFF;
    forth_cr();
    if (a == 'y' || a == 'Y') {
        check(write_cfg(ssid, pass));
        puts_cr("Saved in " CFG_FILE " (password in plain text).");
    }
}

/* ---------------- addresses, DNS and ping ---------------- */

static void w_ip_address(void) { push((cell)net_ip()); }
static void w_dot_ip(void) {
    put_ip((uint32_t)pop());
    forth_emit(' ');
}

static void w_resolve(void) { /* ( c-addr u -- ipaddr ior ) */
    char *host = str_arg();
    uint32_t ip = 0;
    int r = net_resolve(host, &ip);
    push((cell)ip);
    push(r);
}

static void w_ping(void) {
    const char *host = parse_arg();
    if (!host) forth_throw(ERR_ZERO_NAME);
    char name[129], buf[96], a[20];
    snprintf(name, sizeof name, "%s", host);
    uint32_t ip;
    int r = net_resolve(name, &ip);
    if (r) fail(r, name);
    ip_text(ip, a, sizeof a);
    if (vm.out_col) forth_cr();
    snprintf(buf, sizeof buf, "PING %s (%s)", name, a);
    puts_cr(buf);
    int got = 0;
    for (int i = 0; i < 4; i++) {
        uint32_t us;
        uint64_t t0 = hal_us();
        r = net_ping(ip, 2000, &us);
        if (r == ERR_INTERRUPT) forth_throw(r);
        if (r)
            snprintf(buf, sizeof buf, "no reply");
        else {
            got++;
            snprintf(buf, sizeof buf, "reply from %s: %lu.%lu ms", a, (unsigned long)(us / 1000),
                     (unsigned long)(us % 1000 / 100));
        }
        puts_cr(buf);
        while (i < 3 && hal_us() - t0 < 1000000u) check(net_wait(0));
    }
    snprintf(buf, sizeof buf, "4 sent, %d received", got);
    puts_cr(buf);
}

/* ---------------- connections ---------------- */

static nsock_t *sock_of(cell fid, const stream_ops_t *ops) {
    nsock_t *s = (nsock_t *)file_stream(fid, ops);
    if (!s) forth_throw(ERR_ARG_TYPE);
    return s;
}

/* a connection, listener or UDP file id */
static nsock_t *any_sock(cell fid) {
    nsock_t *s = (nsock_t *)file_stream(fid, &net_tcp_ops);
    if (!s) s = (nsock_t *)file_stream(fid, &net_listen_ops);
    if (!s) s = (nsock_t *)file_stream(fid, &net_udp_ops);
    if (!s) forth_throw(ERR_ARG_TYPE);
    return s;
}

static void connect_word(bool tls) { /* ( c-addr u port -- fileid ior ) */
    cell port = pop();
    char host[129];
    snprintf(host, sizeof host, "%s", str_arg());
    nsock_t *s;
    cell fid = 0;
    int r = net_connect(host, (int)port, tls, &s);
    if (!r) r = net_register(s, &net_tcp_ops, &fid);
    push(r ? 0 : fid);
    push(r);
}
static void w_tcp_connect(void) { connect_word(false); }
static void w_tls_connect(void) { connect_word(true); }

static void w_tcp_listen(void) { /* ( port -- fileid ior ) */
    cell port = pop();
    nsock_t *s;
    cell fid = 0;
    int r = net_listen((int)port, &s);
    if (!r) r = net_register(s, &net_listen_ops, &fid);
    push(r ? 0 : fid);
    push(r);
}

static void w_tcp_accept(void) { /* ( fileid1 -- fileid2 ior ) */
    nsock_t *ls = sock_of(pop(), &net_listen_ops), *s;
    cell fid = 0;
    int r = net_accept(ls, &s);
    if (!r) r = net_register(s, &net_tcp_ops, &fid);
    push(r ? 0 : fid);
    push(r);
}

static void w_tcp_accept_q(void) { push(FLAG(net_accept_ready(sock_of(pop(), &net_listen_ops)))); }
static void w_socket_available(void) {
    cell fid = pop();
    void *ssh = file_stream(fid, &ssh_ops);
    push(ssh ? ssh_stream_available(ssh) : net_available(any_sock(fid)));
}
static void w_socket_timeout(void) { /* ( ms fileid -- ) */
    cell fid = pop();
    void *ssh = file_stream(fid, &ssh_ops);
    nsock_t *s = ssh ? ssh_stream_socket(ssh) : any_sock(fid);
    cell ms = pop();
    net_set_timeout(s, ms < 0 ? 0 : (uint32_t)ms);
}
static void w_socket_peer(void) { /* ( fileid -- ipaddr port ) */
    uint32_t ip;
    int port;
    net_peer(any_sock(pop()), &ip, &port);
    push((cell)ip);
    push(port);
}

static void w_udp_open(void) { /* ( port -- fileid ior ) */
    cell port = pop();
    nsock_t *s;
    cell fid = 0;
    int r = net_udp_open((int)port, &s);
    if (!r) r = net_register(s, &net_udp_ops, &fid);
    push(r ? 0 : fid);
    push(r);
}

static void w_udp_send(void) { /* ( c-addr u ipaddr port fileid -- ior ) */
    nsock_t *s = sock_of(pop(), &net_udp_ops);
    cell port = pop(), ip = pop(), n = pop();
    const void *buf = (const void *)pop();
    push(n < 0 ? ERR_RANGE : net_udp_send(s, buf, (uint32_t)n, (uint32_t)ip, (int)port));
}

static void w_udp_receive(void) { /* ( c-addr u fileid -- u2 ipaddr port ior ) */
    nsock_t *s = sock_of(pop(), &net_udp_ops);
    cell n = pop();
    void *buf = (void *)pop();
    uint32_t got, ip;
    int port;
    int r = net_udp_recv(s, buf, n < 0 ? 0 : (uint32_t)n, &got, &ip, &port);
    push((cell)got);
    push((cell)ip);
    push(port);
    push(r);
}

/* ---------------- HTTP ---------------- */

/* One buffer serves every HTTP word: the client copies the URL before it
 * does anything else, and only one word runs at a time. A URL too long for
 * it is an error, not a shorter URL that goes somewhere else: it becomes
 * "", which the client refuses as it does any other bad URL (and so drops
 * the headers set for the request), or NULL from url_text. */
static char url_buf[HTTP_MAX_URL];

static const char *url_text(const char *s, cell n) {
    if (n < 0) n = 0;
    if ((size_t)n >= sizeof url_buf) return NULL;
    memcpy(url_buf, s, (size_t)n);
    url_buf[n] = 0;
    return url_buf;
}

static const char *url_arg(void) { /* ( c-addr u -- ) */
    cell n = pop();
    const char *url = url_text((const char *)pop(), n);
    return url ? url : "";
}

static void w_http_get(void) { /* ( c-addr u -- fileid ior ) */
    const char *url = url_arg();
    cell fid;
    int status;
    int r = http_open("GET", url, NULL, 0, NULL, &fid, &status);
    push(r ? 0 : fid);
    push(r);
}

static void w_http_post(void) { /* ( body u type u url u -- fileid ior ) */
    static char type[80];
    const char *url = url_arg();
    snprintf(type, sizeof type, "%s", str_arg());
    cell n = pop();
    const void *body = (const void *)pop();
    cell fid;
    int status;
    int r = http_open("POST", url, body, n < 0 ? 0 : (uint32_t)n, type, &fid, &status);
    push(r ? 0 : fid);
    push(r);
}

static void w_http_status(void) { push(http_last_status()); }

static void w_http_header(void) { /* ( c-addr u -- ) a header line, "Name: value", for the next request */
    cell n = pop();
    const char *h = (const char *)pop();
    int r = http_add_header(h, n < 0 ? 0 : (int)n);
    if (r) forth_throw(r);
}

static void w_http_request(void) { /* ( body u type u url u method u -- fileid ior ) */
    static char type[80], method[16];
    snprintf(method, sizeof method, "%s", str_arg());
    const char *url = url_arg();
    snprintf(type, sizeof type, "%s", str_arg());
    cell n = pop();
    const void *body = (const void *)pop();
    for (char *m = method; *m; m++) *m = (char)upcase((unsigned char)*m);
    cell fid;
    int status;
    int r = http_open(method, url, n > 0 ? body : NULL, n > 0 ? (uint32_t)n : 0, type, &fid, &status);
    push(r ? 0 : fid);
    push(r);
}

static void w_http_type(void) { /* ( -- c-addr u ) the last response's Content-Type, lower case, as image/png */
    const char *t = http_last_type();
    push((cell)t);
    push((cell)strlen(t));
}

static void w_http_length(void) { /* ( -- n ) the last response's length, -1 if it did not say */
    int64_t l = http_last_length();
    push(l < 0 || l > (int64_t)CELL_MAX ? -1 : (cell)l);
}

/* Text from the web is UTF-8; the console has Latin-1 glyphs plus a few
 * box-drawing characters, so map what can be shown. */
static uint32_t u8cp;
static int u8need;
static void show_cp(uint32_t c) {
    static const uint16_t gfx[11] = {0x2500, 0x2502, 0x250C, 0x2510, 0x2514, 0x2518,
                                     0x251C, 0x2524, 0x252C, 0x2534, 0x253C};
    if (c < 0x80 || (c >= 0xA1 && c <= 0xFF)) {
        forth_emit((int)c);
        return;
    }
    for (int i = 0; i < 11; i++)
        if (c == gfx[i]) {
            forth_emit(128 + i);
            return;
        }
    switch (c) {
    case 0xA0: forth_emit(' '); return;
    case 0x2018: case 0x2019: case 0x2032: forth_emit('\''); return;
    case 0x201C: case 0x201D: case 0x2033: forth_emit('"'); return;
    case 0x2013: case 0x2014: case 0x2212: forth_emit('-'); return;
    case 0x2026: forth_puts("..."); return;
    case 0x2022: case 0x25CF: forth_emit(152); return;
    case 0x2588: forth_emit(139); return;
    case 0x2190: forth_emit(147); return;
    case 0x2191: forth_emit(148); return;
    case 0x2192: forth_emit(149); return;
    case 0x2193: forth_emit(150); return;
    case 0x2713: case 0x2714: forth_emit(157); return;
    case 0xFEFF: return; /* byte order mark */
    default: forth_emit('?');
    }
}
static void show_utf8(const uint8_t *s, uint32_t n) {
    for (uint32_t i = 0; i < n; i++) {
        uint8_t b = s[i];
        if (u8need && (b & 0xC0) == 0x80) {
            u8cp = (u8cp << 6) | (b & 0x3F);
            if (--u8need == 0) show_cp(u8cp);
            continue;
        }
        u8need = 0;
        if (b < 0x80)
            forth_emit(b);
        else if ((b & 0xE0) == 0xC0)
            u8cp = b & 0x1F, u8need = 1;
        else if ((b & 0xF0) == 0xE0)
            u8cp = b & 0x0F, u8need = 2;
        else if ((b & 0xF8) == 0xF0)
            u8cp = b & 0x07, u8need = 3;
        else
            forth_emit('?');
    }
}

static int open_url(const char *url, cell *fid, int *status) {
    return http_open("GET", url, NULL, 0, NULL, fid, status);
}

/* the next word in the input, as a URL */
static const char *url_word(void) {
    char *s;
    cell n = parse_name(&s);
    if (!n) forth_throw(ERR_ZERO_NAME);
    const char *url = url_text(s, n);
    if (!url) {
        static char msg[48];
        snprintf(msg, sizeof msg, "URL longer than %u characters", (unsigned)(sizeof url_buf - 1));
        forth_throw_msg(ERR_HTTP, msg);
    }
    return url;
}

static void w_curl(void) {
    const char *url = url_word();
    cell fid;
    int status;
    int r = open_url(url, &fid, &status);
    if (r) fail(r, url);
    if (vm.out_col) forth_cr();
    if (status < 200 || status > 299) {
        char b[24];
        snprintf(b, sizeof b, "HTTP %d", status);
        puts_cr(b);
    }
    static uint8_t buf[512];
    u8need = 0;
    for (;;) {
        cell got;
        int ior = file_read(fid, buf, sizeof buf, &got);
        if (ior || got == 0) {
            hal_file_close_fid(fid);
            if (ior) forth_throw(ior);
            break;
        }
        show_utf8(buf, (uint32_t)got);
    }
    if (vm.out_col) forth_cr();
}

static void w_wget(void) {
    const char *url = url_word();
    static char file[256];
    const char *f = parse_arg();
    if (f)
        snprintf(file, sizeof file, "%s", f);
    else {
        /* the last part of the path, without any query */
        const char *end = url + strcspn(url, "?#");
        const char *p = strstr(url, "://");
        p = p && p < end ? memchr(p + 3, '/', (size_t)(end - (p + 3))) : NULL;
        const char *last = NULL;
        for (const char *c = p; c && c < end; c++)
            if (*c == '/') last = c + 1;
        size_t len = last ? (size_t)(end - last) : 0;
        if (len >= sizeof file) len = sizeof file - 1;
        if (len) {
            memcpy(file, last, len);
            file[len] = 0;
        } else
            snprintf(file, sizeof file, "index.html");
    }
    if (!fs_ready()) forth_throw(ERR_NO_MEDIA);
    cell fid;
    int status;
    int r = open_url(url, &fid, &status);
    if (r) fail(r, url);
    if (status < 200 || status > 299) {
        hal_file_close_fid(fid);
        static char msg[40];
        snprintf(msg, sizeof msg, "HTTP status %d", status);
        forth_throw_msg(ERR_HTTP, msg);
    }
    void *h;
    r = fs_open(file, FS_WRITE | FS_CREATE | FS_TRUNC, &h);
    if (r) {
        hal_file_close_fid(fid);
        fail(ERR_CREATE_FILE, file);
    }
    static uint8_t buf[1024];
    uint32_t total = 0, shown = 0;
    if (vm.out_col) forth_cr();
    for (;;) {
        cell got;
        int ior = file_read(fid, buf, sizeof buf, &got);
        if (ior || got == 0) {
            hal_file_close_fid(fid);
            fs_close(h);
            if (ior) forth_throw(ior);
            break;
        }
        uint32_t put;
        if (fs_write(h, buf, (uint32_t)got, &put) || put != (uint32_t)got) {
            hal_file_close_fid(fid);
            fs_close(h);
            fail(ERR_WRITE_FILE, file);
        }
        total += (uint32_t)got;
        if (total - shown >= 8192) {
            char b[24];
            snprintf(b, sizeof b, "\r%lu KB", (unsigned long)(total >> 10));
            forth_puts(b);
            shown = total;
        }
    }
    static char b[300];
    snprintf(b, sizeof b, "\rSaved %lu bytes in %s", (unsigned long)total, file);
    puts_cr(b);
}

/* ---------------- TLS, time and telnet ---------------- */

/* the certificates in a PEM file on the card become the trusted ones: 0, or an ior */
static int load_ca(const char *path, int *count) {
    void *h;
    if (!fs_ready()) return ERR_NO_MEDIA;
    fs_stat_t st;
    if (fs_stat(path, &st) || !st.exists || st.size > 64 * 1024) return ERR_NO_FILE;
    char *pem = (char *)heap_alloc((size_t)st.size + 1);
    if (!pem) return ERR_ALLOCATE;
    uint32_t got = 0;
    if (fs_open(path, FS_READ, &h)) {
        heap_free(pem);
        return ERR_NO_FILE;
    }
    fs_read(h, pem, (uint32_t)st.size, &got);
    fs_close(h);
    pem[got] = 0;
    int r = net_tls_set_ca(pem, got, count);
    heap_free(pem);
    return r;
}

static void w_tls_ca(void) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    const char *path = cstr_tmp(s, n);
    int count = 0;
    int r = load_ca(path, &count);
    if (r == ERR_NO_FILE) fail(r, path);
    if (r) fail(r, "no certificates could be read from that file");
    char b[64];
    snprintf(b, sizeof b, "%d certificate%s loaded", count, count == 1 ? "" : "s");
    if (vm.out_col) forth_cr();
    puts_cr(b);
}

static void w_tls_ca_off(void) { check(net_tls_set_ca(NULL, 0, NULL)); }
/* TLS-CA-FILE ( c-addr u -- ior ) TLS-CA without the words, for programs */
static void w_tls_ca_file(void) {
    int count = 0;
    push(load_ca(str_arg(), &count));
}
static void w_tls_ca_q(void) { push(FLAG(net_tls_verifying())); }   /* TLS-CA? ( -- flag ) */

static void w_ntp_sync(void) { push(net_ntp_sync(true)); }
static void w_ntp_server(void) {
    char *s = str_arg();
    if (!*s || strlen(s) > 63) forth_throw(ERR_ARG_TYPE);
    net_set_ntp_server(s);
}

static void span_text(uint64_t us, char *b, size_t n) {
    unsigned long s = (unsigned long)(us / 1000000u);
    if (s < 60)
        snprintf(b, n, "%lu s", s);
    else if (s < 3600)
        snprintf(b, n, "%lu min", s / 60);
    else
        snprintf(b, n, "%lu h %lu min", s / 3600, s / 60 % 60);
}

static void w_dot_ntp(void) {
    ntp_info_t i;
    char line[96], t[24], a[20];
    net_ntp_info(&i);
    if (vm.out_col) forth_cr();
    snprintf(line, sizeof line, "NTP server: %s", i.server);
    puts_cr(line);
    if (i.synced) {
        span_text(i.ago_us, t, sizeof t);
        ip_text(i.from, a, sizeof a);
        snprintf(line, sizeof line, "Last sync:  %s ago from %s", t, a);
        puts_cr(line);
        unsigned long rtt = (unsigned long)(i.rtt_us / 1000u);
        if (i.was_set) {
            int64_t ms = i.moved_us / 1000;
            unsigned long m = (unsigned long)(ms < 0 ? -ms : ms);
            snprintf(line, sizeof line, "Clock moved %c%lu.%03lu s, round trip %lu ms", ms < 0 ? '-' : '+',
                     m / 1000, m % 1000, rtt);
        } else
            snprintf(line, sizeof line, "Clock set, round trip %lu ms", rtt);
        puts_cr(line);
    } else
        puts_cr("Last sync:  none since start-up");
    if (i.busy)
        puts_cr("Asking the server now...");
    else {
        if (i.last_ior < 0) {
            snprintf(line, sizeof line, "Last try:   failed, %s", throw_message(i.last_ior));
            puts_cr(line);
        }
        if (!net_up())
            puts_cr("Next sync:  when Wi-Fi connects");
        else if (i.next_in_us >= 0) {
            span_text((uint64_t)i.next_in_us, t, sizeof t);
            snprintf(line, sizeof line, "Next sync:  in %s", t);
            puts_cr(line);
        }
    }
}

static void w_ntp_server_fetch(void) {
    const char *s = net_ntp_server();
    push((cell)s);
    push((cell)strlen(s));
}

static void w_telnet_on(void) { check(telnet_start(23)); }
static void w_telnet_off(void) { telnet_stop(); }
static void w_telnet_password(void) {
    char *s = str_arg();
    if (strlen(s) > 32) forth_throw(ERR_ARG_TYPE);
    telnet_set_password(s);
}

const cword_t net_words[] = {
    {"WIFI-ON", w_wifi_on, 0},
    {"WIFI-OFF", w_wifi_off, 0},
    {"WIFI-SCAN", w_wifi_scan, 0},
    {"WIFI-SETUP", w_wifi_setup, 0},
    {"WIFI-FORGET", w_wifi_forget, 0},
    {"WIFI-JOIN", w_wifi_join, 0},
    {"WIFI-CONNECT", w_wifi_connect, 0},
    {"WIFI-WAIT", w_wifi_wait, 0},
    {"WIFI-DISCONNECT", w_wifi_disconnect, 0},
    {"WIFI-STATUS", w_wifi_status, 0},
    {"WIFI?", w_wifi_q, 0},
    {".WIFI", w_dot_wifi, 0},
    {"RSSI", w_rssi, 0},
    {"WIFI-COUNTRY", w_wifi_country, 0},
    {"WIFI-HOSTNAME", w_wifi_hostname, 0},
    {"IP-ADDRESS", w_ip_address, 0},
    {".IP", w_dot_ip, 0},
    {"RESOLVE", w_resolve, 0},
    {"PING", w_ping, 0},
    {"TCP-CONNECT", w_tcp_connect, 0},
    {"TLS-CONNECT", w_tls_connect, 0},
    {"TCP-LISTEN", w_tcp_listen, 0},
    {"TCP-ACCEPT", w_tcp_accept, 0},
    {"TCP-ACCEPT?", w_tcp_accept_q, 0},
    {"SOCKET-AVAILABLE", w_socket_available, 0},
    {"SOCKET-TIMEOUT", w_socket_timeout, 0},
    {"SOCKET-PEER", w_socket_peer, 0},
    {"UDP-OPEN", w_udp_open, 0},
    {"UDP-SEND", w_udp_send, 0},
    {"UDP-RECEIVE", w_udp_receive, 0},
    {"HTTP-GET", w_http_get, 0},
    {"HTTP-POST", w_http_post, 0},
    {"HTTP-STATUS", w_http_status, 0},
    {"HTTP-HEADER", w_http_header, 0},
    {"HTTP-REQUEST", w_http_request, 0},
    {"HTTP-LENGTH", w_http_length, 0},
    {"HTTP-TYPE", w_http_type, 0},
    {"CURL", w_curl, 0},
    {"WGET", w_wget, 0},
    {"TLS-CA", w_tls_ca, 0},
    {"TLS-CA-OFF", w_tls_ca_off, 0},
    {"TLS-CA-FILE", w_tls_ca_file, 0},
    {"TLS-CA?", w_tls_ca_q, 0},
    {"NTP-SYNC", w_ntp_sync, 0},
    {"NTP-SERVER", w_ntp_server, 0},
    {"NTP-SERVER@", w_ntp_server_fetch, 0},
    {".NTP", w_dot_ntp, 0},
    {"TELNET-ON", w_telnet_on, 0},
    {"TELNET-OFF", w_telnet_off, 0},
    {"TELNET-PASSWORD", w_telnet_password, 0},
    {0, 0, 0}};
