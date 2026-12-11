/*
 * Remote console over telnet: TELNET-ON listens on port 23, and one
 * client at a time shares the console with the keyboard and the serial
 * ports.  The client is put in character mode (the PicoCalc echoes), so
 * line editing and the screen editor work as on a serial terminal.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include <stdio.h>
#include "lwip/tcp.h"
#include "lwip/altcp.h"
#include "lwip/altcp_tcp.h"
#include "net.h"
#if CALCFORTH_BT
#include "bt.h"
#endif

#define OUTSZ 4096

extern bool remote_console; /* io.c: mirror output to telnet */
bool io_idle(void);
void sys_status_update(void);

static bool enabled;
static int port = 23;
static struct altcp_pcb *lpcb, *cpcb;
static char password[33];
static bool authed;
static char pwline[33];
static int pwlen, tries;
static int iac_state;
static uint8_t iac_cmd;
static bool last_cr;
static uint8_t out[OUTSZ];
static int out_head, out_count;
static bool kick; /* close once the pending output has gone */
static struct pbuf *held; /* what the client sent that the console has not taken yet */

static void status(void) {
    if (io_idle()) sys_status_update();
}

static void queue(const void *p, int n) {
    const uint8_t *b = (const uint8_t *)p;
    for (int i = 0; i < n && out_count < OUTSZ; i++) {
        out[(out_head + out_count) % OUTSZ] = b[i];
        out_count++;
    }
}
static void queue_str(const char *s) { queue(s, (int)strlen(s)); }

static void flush_out(void) {
    if (!cpcb) {
        out_count = 0;
        return;
    }
    while (out_count) {
        int room = altcp_sndbuf(cpcb);
        int k = out_count;
        if (k > OUTSZ - out_head) k = OUTSZ - out_head;
        if (k > room) k = room;
        if (k <= 0 || altcp_write(cpcb, out + out_head, (u16_t)k, TCP_WRITE_FLAG_COPY) != ERR_OK) break;
        out_head = (out_head + k) % OUTSZ;
        out_count -= k;
    }
    altcp_output(cpcb);
}

static void detach(void) {
#if CALCFORTH_BT
    remote_console = bt_console_connected(); /* a Bluetooth terminal may still share it */
#else
    remote_console = false;
#endif
    authed = false;
    out_count = 0;
    if (held) {
        pbuf_free(held);
        held = NULL;
    }
    status();
}

static void drop_client(void) {
    if (!cpcb) return;
    struct altcp_pcb *p = cpcb;
    cpcb = NULL;
    altcp_arg(p, NULL);
    altcp_recv(p, NULL);
    altcp_err(p, NULL);
    if (altcp_close(p) != ERR_OK) altcp_abort(p);
    detach();
}

static void attach(void) {
    authed = true;
    remote_console = true;
    queue_str("\r\nConnected to CalcForth.  Close your telnet client to leave.\r\n");
    status();
}

/* telnet option negotiation: we echo and suppress go-ahead, nothing else */
static void option(uint8_t cmd, uint8_t opt) {
    uint8_t r[3] = {255, 0, opt};
    if (cmd == 253 && opt != 1 && opt != 3) r[1] = 252;      /* DO x   -> WONT x */
    else if (cmd == 251 && opt != 3) r[1] = 254;             /* WILL x -> DONT x */
    if (r[1]) queue(r, 3);
}

static void data_byte(uint8_t b) {
    if (last_cr) {
        last_cr = false;
        if (b == 0 || b == '\n') return; /* CR NUL and CR LF are one Enter */
    }
    if (b == '\r') last_cr = true;
    if (authed) {
        io_serial_rx(b);
        return;
    }
    if (b == '\r' || b == '\n') {
        pwline[pwlen] = 0;
        if (strcmp(pwline, password) == 0) {
            attach();
        } else if (++tries >= 3) {
            queue_str("\r\nWrong password.\r\n");
            kick = true;
        } else
            queue_str("\r\nWrong password.\r\nPassword: ");
        pwlen = 0;
    } else if (b == 8 || b == 127) {
        if (pwlen) pwlen--;
    } else if (pwlen < (int)sizeof pwline - 1 && b >= ' ')
        pwline[pwlen++] = (char)b;
}

static void in_byte(uint8_t b) {
    switch (iac_state) {
    case 0:
        if (b == 255)
            iac_state = 1;
        else
            data_byte(b);
        break;
    case 1: /* after IAC */
        iac_state = 0;
        if (b == 255)
            data_byte(255);
        else if (b >= 251)
            iac_cmd = b, iac_state = 2;
        else if (b == 250)
            iac_state = 3; /* subnegotiation */
        break;
    case 2:
        option(iac_cmd, b);
        iac_state = 0;
        break;
    case 3:
        if (b == 255) iac_state = 4;
        break;
    case 4:
        iac_state = b == 240 ? 0 : 3;
        break;
    }
}

/* The client's bytes, as far as the console has room for them.  The rest
 * waits, and TCP holds the client back meanwhile (its window fills), so a
 * long paste into a busy PicoCalc arrives whole. */
static void take_input(void) {
    u16_t n = 0;
    while (held && n < held->tot_len && (!authed || io_serial_room() > 0)) in_byte(pbuf_get_at(held, n++));
    if (!held || !n) return;
    held = pbuf_free_header(held, n);
    if (cpcb) altcp_recved(cpcb, n);
}

/* Data that has to wait is copied out of the network's receive buffers,
 * which are few and needed for everything else. */
static struct pbuf *to_ram(struct pbuf *p) {
    for (struct pbuf *q = p; q; q = q->next)
        if (pbuf_get_allocsrc(q) == PBUF_TYPE_ALLOC_SRC_MASK_STD_MEMP_PBUF_POOL) {
            struct pbuf *c = pbuf_clone(PBUF_RAW, PBUF_RAM, p);
            if (!c) return p;
            pbuf_free(p);
            return c;
        }
    return p;
}

static err_t client_recv(void *arg, struct altcp_pcb *pcb, struct pbuf *p, err_t err) {
    if (!p) {
        /* the client went away */
        if (pcb == cpcb) {
            cpcb = NULL;
            altcp_recv(pcb, NULL);
            altcp_err(pcb, NULL);
            detach();
        }
        if (altcp_close(pcb) != ERR_OK) {
            altcp_abort(pcb);
            return ERR_ABRT;
        }
        return ERR_OK;
    }
    if (pcb != cpcb) { /* not the console's client (any more) */
        altcp_recved(pcb, p->tot_len);
        pbuf_free(p);
        return ERR_OK;
    }
    if (held)
        pbuf_cat(held, to_ram(p)); /* behind what already waits */
    else
        held = p;
    take_input();
    if (held) held = to_ram(held);
    flush_out();
    return ERR_OK;
}

static void client_err(void *arg, err_t err) {
    cpcb = NULL;
    detach();
}

static err_t accept_cb(void *arg, struct altcp_pcb *pcb, err_t err) {
    if (err != ERR_OK || !pcb) return ERR_VAL;
    if (cpcb) {
        static const char busy[] = "CalcForth: another telnet session is active.\r\n";
        altcp_write(pcb, busy, sizeof busy - 1, TCP_WRITE_FLAG_COPY);
        altcp_output(pcb);
        if (altcp_close(pcb) != ERR_OK) {
            altcp_abort(pcb);
            return ERR_ABRT;
        }
        return ERR_OK;
    }
    cpcb = pcb;
    altcp_arg(pcb, NULL);
    altcp_recv(pcb, client_recv);
    altcp_err(pcb, client_err);
    iac_state = 0;
    last_cr = false;
    pwlen = tries = 0;
    kick = false;
    out_head = out_count = 0;
    authed = false;
    static const uint8_t neg[] = {255, 251, 1, 255, 251, 3, 255, 253, 3}; /* WILL ECHO, WILL SGA, DO SGA */
    queue(neg, sizeof neg);
    if (password[0])
        queue_str("\r\nCalcForth\r\nPassword: ");
    else
        attach();
    flush_out();
    return ERR_OK;
}

static int open_listener(void) {
    if (lpcb) return 0;
    struct altcp_pcb *pcb = altcp_tcp_new_ip_type(IPADDR_TYPE_V4);
    if (!pcb) return ERR_NET_NOMEM;
    ip_set_option((struct tcp_pcb *)pcb->state, SOF_REUSEADDR);
    if (altcp_bind(pcb, IP_ANY_TYPE, (u16_t)port) != ERR_OK) {
        altcp_close(pcb);
        return ERR_NET_INUSE;
    }
    lpcb = altcp_listen_with_backlog(pcb, 1);
    if (!lpcb) {
        altcp_close(pcb);
        return ERR_NET_NOMEM;
    }
    altcp_accept(lpcb, accept_cb);
    return 0;
}

int telnet_start(int p) {
    if (p <= 0 || p > 65535) return ERR_RANGE;
    if (lpcb && p != port) telnet_stop();
    port = p;
    enabled = true;
    /* without a network yet, the listener opens when it comes up */
    return net_up() ? open_listener() : 0;
}

void telnet_stop(void) {
    enabled = false;
    drop_client();
    if (lpcb) {
        altcp_accept(lpcb, NULL);
        if (altcp_close(lpcb) != ERR_OK) altcp_abort(lpcb);
        lpcb = NULL;
    }
}

void telnet_link_changed(bool up) {
    if (up && enabled)
        open_listener();
    else if (!up)
        drop_client();
}

void telnet_set_password(const char *pw) { snprintf(password, sizeof password, "%s", pw); }

bool telnet_connected(void) { return cpcb && authed; }

void telnet_poll(void) {
    if (!cpcb) return;
    if (held) take_input();
    if (out_count) flush_out();
    if (kick && !out_count) drop_client();
}

/* every byte of console output, after CR LF and UTF-8 translation */
void telnet_console_byte(uint8_t b) {
    if (!cpcb || !authed) return;
    if (out_count >= OUTSZ - 2) {
        flush_out();
        /* a slow client: give it a moment, then drop output rather than hang */
        uint64_t until = hal_us() + 300000u;
        while (cpcb && out_count >= OUTSZ - 2 && hal_us() < until) net_poll();
        if (out_count >= OUTSZ - 2) return;
    }
    if (b == 255) queue(&b, 1);
    queue(&b, 1);
    if (out_count > 1024) flush_out();
}
