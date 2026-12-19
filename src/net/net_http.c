/*
 * HTTP/1.1 client for http:// and https:// URLs: GET and POST, redirects,
 * Content-Length and chunked bodies.  A response is handed back as a
 * read-only file id positioned at the start of the body, so READ-LINE,
 * READ-FILE and INCLUDE-FILE work on it; the decoding happens as it is
 * read.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include <strings.h>
/* URLs and paths are cut to the buffer sizes on purpose */
#pragma GCC diagnostic ignored "-Wformat-truncation"
#include <stdio.h>
#include <stdlib.h>
#include "net.h"

#define MAX_URL HTTP_MAX_URL   /* net.h */
#define NHTTP 4
#define HTTP_TIMEOUT_MS 20000

typedef struct {
    bool https;
    char host[128];
    int port;
    char path[MAX_URL];   /* with the query */
} url_t;

typedef struct {
    bool used;
    nsock_t *s;
    int mode; /* 0 until the connection closes, 1 by length, 2 chunked */
    uint64_t remain;
    bool need_crlf, done;
} http_t;

static http_t streams[NHTTP];
static int last_status;

int http_last_status(void) { return last_status; }

__attribute__((noinline)) static int parse_url(const char *u, url_t *o) {
    memset(o, 0, sizeof *o);
    const char *p = u;
    if (!strncasecmp(p, "https://", 8)) {
        o->https = true;
        p += 8;
    } else if (!strncasecmp(p, "http://", 7))
        p += 7;
    else if (strstr(p, "://"))
        return ERR_HTTP; /* ftp:// and friends */
    const char *h = p;
    while (*p && *p != '/' && *p != ':' && *p != '?' && *p != '#') p++;
    size_t hl = (size_t)(p - h);
    if (!hl || hl >= sizeof o->host) return ERR_HTTP;
    memcpy(o->host, h, hl);
    o->port = o->https ? 443 : 80;
    if (*p == ':') {
        char *e;
        long port = strtol(p + 1, &e, 10);
        if (port <= 0 || port > 65535) return ERR_HTTP;
        o->port = (int)port;
        p = e;
    }
    const char *start = *p == '/' ? p : NULL;
    size_t n = 0;
    if (!start) o->path[n++] = '/';
    for (const char *q = start ? start : p; *q && *q != '#' && n < sizeof o->path - 1; q++) o->path[n++] = *q;
    o->path[n] = 0;
    return 0;
}

static void host_header(const url_t *u, char *buf, size_t n) {
    if (u->port == (u->https ? 443 : 80))
        snprintf(buf, n, "%s", u->host);
    else
        snprintf(buf, n, "%s:%d", u->host, u->port);
}

/* RFC 3986 remove_dot_segments, in place, on a path that starts with /.
 * What is written never gets ahead of what is read, so one buffer does. */
__attribute__((noinline)) static void remove_dots(char *path) {
    char *q = strpbrk(path, "?#"), qc = 0;
    if (q) {
        qc = *q;
        *q = 0;
    }
    size_t n = 0;
    const char *in = path;
    while (*in) {
        if (!strncmp(in, "/./", 3))
            in += 2;
        else if (!strcmp(in, "/."))
            in = "/";
        else if (!strncmp(in, "/../", 4) || !strcmp(in, "/..")) {
            in = in[3] == '/' ? in + 3 : "/";
            while (n > 0 && path[--n] != '/') {
            }
        } else {
            do
                path[n++] = *in;
            while (*++in && *in != '/');
        }
    }
    if (!n) path[n++] = '/';
    if (q) {
        path[n++] = qc;
        memmove(path + n, q + 1, strlen(q + 1) + 1);
    } else
        path[n] = 0;
}

/* does a reference start with a scheme, as https: does? (RFC 3986 3.1) */
static bool has_scheme(const char *s) {
    if (!((*s | 32) >= 'a' && (*s | 32) <= 'z')) return false;
    while (((*s | 32) >= 'a' && (*s | 32) <= 'z') || (*s >= '0' && *s <= '9') || *s == '+' || *s == '-' || *s == '.')
        s++;
    return *s == ':';
}

/* a Location header resolved against the URL that sent it (RFC 3986 5.2);
 * false if the address would not fit in out, which then holds no address
 * to follow */
__attribute__((noinline)) static bool resolve_location(const url_t *base, const char *loc, char *out, size_t n) {
    const char *scheme = base->https ? "https" : "http";
    int k;
    if (has_scheme(loc))
        k = snprintf(out, n, "%s", loc);
    else if (loc[0] == '/' && loc[1] == '/')
        k = snprintf(out, n, "%s:%s", scheme, loc);
    else {
        /* a path, a query or a fragment, put together with the base's where they go */
        char hp[140];
        host_header(base, hp, sizeof hp);
        k = snprintf(out, n, "%s://%s", scheme, hp);
        if (k < 0 || (size_t)k >= n) return false;
        char *path = out + k;
        size_t room = n - (size_t)k;
        path[0] = 0;
        if (loc[0] != '/') {   /* the base's path: all of it for a fragment, less the query for a query, */
            if ((size_t)snprintf(path, room, "%s", base->path) >= room) return false;
            if (loc[0] != '#') {
                char *q = strchr(path, '?');
                if (q) *q = 0;
            }
            if (loc[0] != '#' && loc[0] != '?') {   /* and only its folder for a path */
                char *slash = strrchr(path, '/');
                if (slash) slash[1] = 0;
            }
        }
        size_t used = strlen(path), more = strlen(loc);
        if (used + more >= room) return false;
        memcpy(path + used, loc, more + 1);
        if (loc[0] != '#' && loc[0] != '?') remove_dots(path);
        return true;
    }
    return k >= 0 && (size_t)k < n;
}

/* one header or status line, without the CR LF, cut to fit the buffer;
 * the whole line's length (max or more if it was cut), or an ior */
static int read_line(nsock_t *s, char *buf, int max) {
    int n = 0, len = 0;
    for (;;) {
        int c = net_getc(s);
        if (c == -1) {
            if (len == 0) return ERR_HTTP;
            break;
        }
        if (c < -1) return c;
        if (c == '\n') break;
        if (c == '\r') continue;
        if (n < max - 1) buf[n++] = (char)c;
        if (len < 1 << 30) len++;
    }
    buf[n] = 0;
    return len;
}

/* ---------------- the response body as a stream ---------------- */

static int body_read(void *h, void *buf, uint32_t n, uint32_t *got) {
    http_t *t = (http_t *)h;
    *got = 0;
    if (t->done || n == 0) return 0;
    if (t->mode == 0) return net_read(t->s, buf, n, got);
    if (t->mode == 2 && t->remain == 0) {
        char line[80];
        int r;
        if (t->need_crlf) {
            r = read_line(t->s, line, sizeof line);
            if (r < 0) return r;
            t->need_crlf = false;
        }
        r = read_line(t->s, line, sizeof line);
        if (r < 0) return r;
        t->remain = strtoull(line, NULL, 16);
        if (t->remain == 0) {
            /* last chunk: skip any trailer lines */
            while (read_line(t->s, line, sizeof line) > 0) {
            }
            t->done = true;
            return 0;
        }
    }
    if (t->mode == 1 && t->remain == 0) {
        t->done = true;
        return 0;
    }
    if (n > t->remain) n = (uint32_t)t->remain;
    int r = net_read(t->s, buf, n, got);
    if (r) return r;
    if (*got == 0) {
        t->done = true;
        return ERR_HTTP; /* the body ended early */
    }
    t->remain -= *got;
    if (t->mode == 2 && t->remain == 0) t->need_crlf = true;
    return 0;
}

static int body_write(void *h, const void *buf, uint32_t n) { return ERR_UNSUPPORTED; }

static int body_close(void *h) {
    http_t *t = (http_t *)h;
    net_close(t->s);
    t->used = false;
    return 0;
}

static int body_timeout(void *h, uint32_t ms) {
    net_set_timeout(((http_t *)h)->s, ms);
    return 0;
}

static const stream_ops_t http_ops = {body_read, body_write, NULL, body_close, body_timeout, NULL};

/* ---------------- requests ---------------- */

/* header lines added with HTTP-HEADER for the next request only */
static char extra[640];
static int64_t last_length = -1;
static char last_type[64];   /* the last response's Content-Type, without parameters */

int http_add_header(const char *h, int n) {
    size_t used = strlen(extra);
    if (n <= 0) return 0;
    if (used + (size_t)n + 3 > sizeof extra || memchr(h, '\n', (size_t)n) || memchr(h, '\r', (size_t)n))
        return ERR_HTTP;
    memcpy(extra + used, h, (size_t)n);
    memcpy(extra + used + n, "\r\n", 3);
    return 0;
}

int64_t http_last_length(void) { return last_length; }
const char *http_last_type(void) { return last_type; }

/* a redirect to another host must not carry credentials there */
static void drop_credentials(void) {
    char *p = extra;
    while (*p) {
        char *e = strstr(p, "\r\n");
        size_t len = e ? (size_t)(e - p) + 2 : strlen(p);
        if (!strncasecmp(p, "Authorization:", 14) || !strncasecmp(p, "Cookie:", 7) ||
            !strncasecmp(p, "Proxy-Authorization:", 20))
            memmove(p, p + len, strlen(p + len) + 1);
        else
            p += len;
    }
}

static int http_open_hops(const char *method, const char *url, const void *body, uint32_t blen, const char *ctype,
                          cell *fid, int *status);

int http_open(const char *method, const char *url, const void *body, uint32_t blen, const char *ctype,
              cell *fid, int *status) {
    *fid = 0;
    *status = 0;
    last_status = 0;
    last_length = -1;
    last_type[0] = 0;
    int r0 = http_open_hops(method, url, body, blen, ctype, fid, status);
    extra[0] = 0;   /* the added headers were for this request only */
    return r0;
}

static int http_open_hops(const char *method, const char *url, const void *body, uint32_t blen, const char *ctype,
                          cell *fid, int *status) {
    /* cur is the URL to ask for, and once parsed into u it holds the next
     * one: the Location of a redirect, as it comes and then worked out */
    static char cur[MAX_URL];
    static char from_host[128];   /* the host that sent the last redirect */
    snprintf(cur, sizeof cur, "%s", url);
    from_host[0] = 0;
    for (int hops = 0; hops < 6; hops++) {
        static url_t u;
        int r = parse_url(cur, &u);
        if (from_host[0] && (r || strcasecmp(from_host, u.host))) drop_credentials();
        if (r) return r;
        nsock_t *s;
        r = net_connect(u.host, u.port, u.https, &s);
        if (r) return r;
        net_set_timeout(s, HTTP_TIMEOUT_MS);

        /* the request, and then the response's lines: one buffer for both, as
         * the request is sent before a line comes back. Static: TLS handshakes
         * need the stack */
        static char io[MAX_URL + 400 + sizeof extra];
        char *req = io;
        char hh[140];
        host_header(&u, hh, sizeof hh);
        /* each part is added only while the last fitted, so nothing can run off the end */
        size_t room = sizeof io;
        int n = snprintf(req, room,
                         "%s %s HTTP/1.1\r\nHost: %s\r\nUser-Agent: CalcForth/" CALCFORTH_VERSION
                         " (PicoCalc)\r\nAccept: */*\r\nAccept-Encoding: identity\r\nConnection: close\r\n",
                         method, u.path, hh);
        if (body && n >= 0 && (size_t)n < room)
            n += snprintf(req + n, room - (size_t)n, "Content-Type: %s\r\nContent-Length: %lu\r\n",
                          ctype && *ctype ? ctype : "application/octet-stream", (unsigned long)blen);
        if (n >= 0 && (size_t)n < room) n += snprintf(req + n, room - (size_t)n, "%s\r\n", extra);
        if (n < 0 || (size_t)n >= room) {
            net_close(s);
            extra[0] = 0;
            return ERR_HTTP;
        }
        r = net_write(s, req, (uint32_t)n);
        if (!r && body && blen) r = net_write(s, body, blen);
        if (r) {
            net_close(s);
            return r;
        }

        /* status line and headers; 1xx responses come before the real one */
        char *line = io;
        int code;
        bool chunked;
        bool have_len;
        bool moved, moved_cut;   /* a Location came, and was too long to follow */
        uint64_t len;
        do {
            r = read_line(s, line, sizeof io);
            char *sp = r > 0 ? strchr(line, ' ') : NULL;
            if (r < 0 || strncmp(line, "HTTP/", 5) || !sp) {
                net_close(s);
                return r < 0 ? r : ERR_HTTP;
            }
            code = atoi(sp + 1);
            chunked = have_len = moved = moved_cut = false;
            len = 0;
            last_type[0] = 0;
            while ((r = read_line(s, line, sizeof io)) > 0) {
                if (!strncasecmp(line, "Content-Length:", 15)) {
                    len = strtoull(line + 15, NULL, 10);
                    have_len = true;
                } else if (!strncasecmp(line, "Transfer-Encoding:", 18)) {
                    for (char *c = line + 18; *c; c++)
                        if (!strncasecmp(c, "chunked", 7)) chunked = true;
                } else if (!strncasecmp(line, "Content-Type:", 13)) {
                    char *v = line + 13;
                    while (*v == ' ' || *v == '\t') v++;
                    size_t k = 0;
                    while (v[k] && v[k] != ';' && v[k] != ' ' && k < sizeof last_type - 1) {
                        last_type[k] = (char)(v[k] >= 'A' && v[k] <= 'Z' ? v[k] + 32 : v[k]);
                        k++;
                    }
                    last_type[k] = 0;
                } else if (!strncasecmp(line, "Location:", 9)) {
                    char *v = line + 9;
                    while (*v == ' ' || *v == '\t') v++;
                    moved = *v != 0;
                    moved_cut = r >= (int)sizeof io || strlen(v) >= sizeof cur;
                    snprintf(cur, sizeof cur, "%s", v);
                }
            }
            if (r < 0) {
                net_close(s);
                return r;
            }
        } while (code >= 100 && code < 200);
        *status = last_status = code;

        if ((code == 301 || code == 302 || code == 303 || code == 307 || code == 308) && moved) {
            net_close(s);
            /* the headers are read, so io is free; a cut address would only
             * lead somewhere else, so it is not followed */
            if (moved_cut || !resolve_location(&u, cur, io, sizeof io) || strlen(io) >= sizeof cur) return ERR_HTTP;
            memcpy(cur, io, strlen(io) + 1);
            snprintf(from_host, sizeof from_host, "%s", u.host);
            if (code == 303 || ((code == 301 || code == 302) && strcmp(method, "GET") && strcmp(method, "HEAD"))) {
                method = "GET";
                body = NULL;
                blen = 0;
            }
            continue;
        }

        extra[0] = 0;
        last_length = have_len && !chunked ? (int64_t)len : -1;
        http_t *t = NULL;
        for (int i = 0; i < NHTTP; i++)
            if (!streams[i].used) t = &streams[i];
        if (!t) {
            net_close(s);
            return ERR_NET_NOMEM;
        }
        memset(t, 0, sizeof *t);
        t->used = true;
        t->s = s;
        t->mode = chunked ? 2 : have_len ? 1 : 0;
        t->remain = have_len ? len : 0;
        if (code == 204 || code == 304 || !strcmp(method, "HEAD")) {
            t->mode = 1;
            t->remain = 0;
        }
        r = file_open_stream(&http_ops, t, fid);
        if (r) {
            body_close(t);
            return r;
        }
        return 0;
    }
    return ERR_HTTP; /* too many redirects */
}

/* INCLUDE https://... : the source has to arrive with a 2xx status */
int http_url_include(const char *url, cell *fid) {
    int status;
    int r = http_open("GET", url, NULL, 0, NULL, fid, &status);
    if (r) return r;
    if (status < 200 || status > 299) {
        hal_file_close_fid(*fid);
        *fid = 0;
        static char msg[24];
        snprintf(msg, sizeof msg, "HTTP status %d", status);
        forth_ior_msg(ERR_HTTP, msg);
        return ERR_HTTP;
    }
    return 0;
}

/* let INCLUDE, INCLUDED and REQUIRE fetch http:// and https:// names */
__attribute__((constructor)) static void install_url_hook(void) { url_open_hook = http_url_include; }
