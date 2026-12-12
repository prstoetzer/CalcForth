/*
 * An SSH client (RFC 4251-4254), enough for a terminal session:
 *
 *   key exchange  curve25519-sha256 (and @libssh.org), ecdh-sha2-nistp256,
 *                 with OpenSSH's strict key exchange (kex-strict-c-v00)
 *   host keys     ssh-ed25519, ecdsa-sha2-nistp256, rsa-sha2-512, rsa-sha2-256
 *   ciphers       aes128-gcm@openssh.com, aes256-gcm@openssh.com,
 *                 aes128-ctr, aes256-ctr with hmac-sha2-256(-etm@openssh.com)
 *   login         password, then keyboard-interactive answered with it
 *   channel       one session: a pty and a shell, a command, or a subsystem (sftp)
 *
 * The connection is a file id, so READ-FILE, WRITE-FILE, SOCKET-AVAILABLE
 * and CLOSE-FILE work on it as on a TCP connection.  The words:
 *   SSH-OPEN      ( c-addr u port -- fileid ior )  connect and agree keys
 *   SSH-HOST-KEY  ( fileid -- c-addr u )            "ssh-ed25519 SHA256:..."
 *   SSH-LOGIN     ( pass u user u fileid -- ior )
 *   SSH-SHELL     ( cols rows term-addr u fileid -- ior )
 *   SSH-RESIZE    ( cols rows fileid -- )
 *   SSH-EXEC      ( c-addr u fileid -- ior )        a command instead of a shell
 *   SSH-SUBSYSTEM ( c-addr u fileid -- ior )        such as sftp (apps/lib/sftp.fs)
 * Checking the host key against the ones trusted is left to the program
 * (apps/net/terminal.fs keeps them in apps/net/known_hosts).
 *
 * And a server for SFTP only, on the card (Share files uses it):
 *   SFTPD-KEY     ( c-addr u -- ior )  its ECDSA host key, from that file or made there
 *   SFTPD-FINGERPRINT ( -- c-addr u ) "ecdsa-sha2-nistp256 SHA256:..." for the screen
 *   SFTPD-PASSWORD ( c-addr u -- )   SFTPD-ROOT ( c-addr u -- )  the folder seen as /
 *   SFTPD-SESSION ( fileid -- ior )   one client, on a connection TCP-ACCEPT gave
 *   SFTPD-COUNTS  ( -- files-read files-written )
 *
 * The cryptography is mbedTLS's, apart from Ed25519 (ed25519.c).
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include <stdio.h>
#include <stdlib.h>
#include "mbedtls/sha256.h"
#include "mbedtls/sha512.h"
#include "mbedtls/aes.h"
#include "mbedtls/gcm.h"
#include "mbedtls/md.h"
#include "mbedtls/ecp.h"
#include "mbedtls/ecdh.h"
#include "mbedtls/ecdsa.h"
#include "mbedtls/rsa.h"
#include "mbedtls/bignum.h"
#include "mbedtls/entropy.h"
#include "mbedtls/ctr_drbg.h"
#include "mbedtls/base64.h"
#include "net.h"
#include "ed25519.h"

#define MAX_PACKET 12288 /* the biggest packet taken in; data packets are kept to CHAN_PACKET */
#define CHAN_WINDOW 8192 /* how much the server may send before we read it */
#define CHAN_PACKET 4096
#define OUT_SIZE 4608

/* message numbers */
enum {
    MSG_DISCONNECT = 1, MSG_IGNORE = 2, MSG_UNIMPLEMENTED = 3, MSG_DEBUG = 4, MSG_SERVICE_REQUEST = 5,
    MSG_SERVICE_ACCEPT = 6, MSG_EXT_INFO = 7, MSG_KEXINIT = 20, MSG_NEWKEYS = 21, MSG_KEX_ECDH_INIT = 30,
    MSG_KEX_ECDH_REPLY = 31, MSG_USERAUTH_REQUEST = 50, MSG_USERAUTH_FAILURE = 51, MSG_USERAUTH_SUCCESS = 52,
    MSG_USERAUTH_BANNER = 53, MSG_USERAUTH_INFO_REQUEST = 60, MSG_USERAUTH_INFO_RESPONSE = 61,
    MSG_GLOBAL_REQUEST = 80, MSG_REQUEST_FAILURE = 82, MSG_CHANNEL_OPEN = 90, MSG_CHANNEL_OPEN_CONFIRMATION = 91,
    MSG_CHANNEL_OPEN_FAILURE = 92, MSG_CHANNEL_WINDOW_ADJUST = 93, MSG_CHANNEL_DATA = 94,
    MSG_CHANNEL_EXTENDED_DATA = 95, MSG_CHANNEL_EOF = 96, MSG_CHANNEL_CLOSE = 97, MSG_CHANNEL_REQUEST = 98,
    MSG_CHANNEL_SUCCESS = 99, MSG_CHANNEL_FAILURE = 100
};

static const char KEX_ALGS[] = "curve25519-sha256,curve25519-sha256@libssh.org,ecdh-sha2-nistp256,kex-strict-c-v00@openssh.com";
static const char HOSTKEY_ALGS[] = "ssh-ed25519,ecdsa-sha2-nistp256,rsa-sha2-512,rsa-sha2-256";
static const char CIPHER_ALGS[] = "aes128-gcm@openssh.com,aes256-gcm@openssh.com,aes128-ctr,aes256-ctr";
static const char MAC_ALGS[] = "hmac-sha2-256-etm@openssh.com,hmac-sha2-256";

enum { C_NONE, C_CTR, C_GCM };

typedef struct {
    int kind;
    int key_len;
    bool etm, mac;
    mbedtls_aes_context aes;
    uint8_t ctr[16];
    mbedtls_gcm_context gcm;
    uint8_t iv[12];
    mbedtls_md_context_t hmac;
} dir_t;

typedef struct {
    nsock_t *sock;
    dir_t in, out;
    uint32_t seq_in, seq_out;
    bool strict, kexed;
    uint8_t session_id[32];
    uint8_t *ib;           /* the packet being read, as it came */
    uint32_t ib_len, need; /* bytes in ib; bytes the packet takes (0: not known yet) */
    uint8_t *pl;           /* the last packet's payload (in ib) */
    uint32_t pl_len;
    uint8_t *ob;           /* a packet being sent */
    char version[256];     /* the server's identification */
    char key_text[100];    /* its host key: type and SHA-256 fingerprint */
    /* the session channel */
    bool chan, eof, closed;
    uint32_t rchan, rwin, rmax, lwin;
    uint8_t *data;         /* channel data not yet read */
    uint32_t data_len;
    bool server;           /* the server's side of a connection (SFTPD-SESSION) */
} ssh_t;

static const char OUR_VERSION[] = "SSH-2.0-CalcForth_" CALCFORTH_VERSION;

/* ---------------- random numbers ---------------- */
static mbedtls_entropy_context entropy;
static mbedtls_ctr_drbg_context drbg;
static bool rng_ready;

static int rng_init(void) {
    if (rng_ready) return 0;
    mbedtls_entropy_init(&entropy);
    mbedtls_ctr_drbg_init(&drbg);
    if (mbedtls_ctr_drbg_seed(&drbg, mbedtls_entropy_func, &entropy, (const uint8_t *)"CalcForth SSH", 13))
        return ERR_SSH_PROTOCOL;
    rng_ready = true;
    return 0;
}

static void random_bytes(uint8_t *p, size_t n) { mbedtls_ctr_drbg_random(&drbg, p, n); }

/* ---------------- building and reading messages ---------------- */
typedef struct {
    uint8_t *p;
    uint32_t n, cap;
    bool over;
} buf_t;

static void put(buf_t *b, const void *d, uint32_t n) {
    if (b->n + n > b->cap) {
        b->over = true;
        return;
    }
    memcpy(b->p + b->n, d, n);
    b->n += n;
}
static void put_u8(buf_t *b, uint8_t v) { put(b, &v, 1); }
static void put_be32(uint8_t *p, uint32_t v) {
    p[0] = (uint8_t)(v >> 24);
    p[1] = (uint8_t)(v >> 16);
    p[2] = (uint8_t)(v >> 8);
    p[3] = (uint8_t)v;
}
static uint32_t be32(const uint8_t *p) { return (uint32_t)p[0] << 24 | (uint32_t)p[1] << 16 | (uint32_t)p[2] << 8 | p[3]; }
static void put_u32(buf_t *b, uint32_t v) {
    uint8_t t[4];
    put_be32(t, v);
    put(b, t, 4);
}
static void put_str(buf_t *b, const void *d, uint32_t n) {
    put_u32(b, n);
    put(b, d, n);
}
static void put_cstr(buf_t *b, const char *s) { put_str(b, s, (uint32_t)strlen(s)); }
/* an mpint from a big-endian number */
static void put_mpint(buf_t *b, const uint8_t *d, uint32_t n) {
    while (n && !*d) d++, n--;
    bool pad = n && (*d & 0x80);
    put_u32(b, n + pad);
    if (pad) put_u8(b, 0);
    put(b, d, n);
}

typedef struct {
    const uint8_t *p;
    uint32_t n, i;
    bool bad;
} rd_t;

static uint8_t get_u8(rd_t *r) {
    if (r->i + 1 > r->n) {
        r->bad = true;
        return 0;
    }
    return r->p[r->i++];
}
static uint32_t get_u32(rd_t *r) {
    if (r->i + 4 > r->n) {
        r->bad = true;
        return 0;
    }
    uint32_t v = be32(r->p + r->i);
    r->i += 4;
    return v;
}
static const uint8_t *get_str(rd_t *r, uint32_t *len) {
    uint32_t n = get_u32(r);
    if (r->bad || n > r->n - r->i) {
        r->bad = true;
        *len = 0;
        return (const uint8_t *)"";
    }
    const uint8_t *s = r->p + r->i;
    r->i += n;
    *len = n;
    return s;
}
static bool str_is(const uint8_t *s, uint32_t n, const char *z) { return strlen(z) == n && !memcmp(s, z, n); }

/* is name in a comma-separated list? */
static bool in_list(const uint8_t *list, uint32_t ln, const char *name, size_t nn) {
    uint32_t i = 0;
    while (i <= ln) {
        uint32_t j = i;
        while (j < ln && list[j] != ',') j++;
        if (j - i == nn && !memcmp(list + i, name, nn)) return true;
        i = j + 1;
    }
    return false;
}

/* the first of ours that the server also has; 0, or ERR_SSH_ALGO */
static int choose(const char *ours, const uint8_t *theirs, uint32_t tn, char *out, size_t outn) {
    const char *p = ours;
    while (*p) {
        const char *e = strchr(p, ',');
        size_t n = e ? (size_t)(e - p) : strlen(p);
        if (strncmp(p, "kex-strict", 10) && in_list(theirs, tn, p, n) && n < outn) {
            memcpy(out, p, n);
            out[n] = 0;
            return 0;
        }
        p += n + (e != NULL);
    }
    return ERR_SSH_ALGO;
}

/* ---------------- packets ---------------- */
static void ctr_crypt(dir_t *d, uint8_t *p, uint32_t n) { /* n a multiple of 16 */
    uint8_t ks[16];
    for (uint32_t i = 0; i < n; i += 16) {
        mbedtls_aes_crypt_ecb(&d->aes, MBEDTLS_AES_ENCRYPT, d->ctr, ks);
        for (int k = 0; k < 16; k++) p[i + k] ^= ks[k];
        for (int k = 15; k >= 0 && ++d->ctr[k] == 0; k--)
            ;
    }
}

static void gcm_next_iv(dir_t *d) { /* the invocation counter: the last 8 bytes, big-endian */
    for (int k = 11; k >= 4 && ++d->iv[k] == 0; k--)
        ;
}

static void mac_of(dir_t *d, uint32_t seq, const uint8_t *p, uint32_t n, uint8_t out[32]) {
    uint8_t s[4];
    put_be32(s, seq);
    mbedtls_md_hmac_reset(&d->hmac);
    mbedtls_md_hmac_update(&d->hmac, s, 4);
    mbedtls_md_hmac_update(&d->hmac, p, n);
    mbedtls_md_hmac_finish(&d->hmac, out);
}

static bool same32(const uint8_t *a, const uint8_t *b) {
    uint8_t x = 0;
    for (int i = 0; i < 32; i++) x |= a[i] ^ b[i];
    return x == 0;
}

static uint32_t mac_len(const dir_t *d) { return d->kind == C_GCM ? 16 : d->mac ? 32 : 0; }

/* ib up to want bytes; 1 if they have not come and wait is false */
static int fill(ssh_t *s, uint32_t want, bool wait) {
    while (s->ib_len < want) {
        if (!wait) {
            int a = net_available(s->sock);
            if (a < 0) return ERR_NET_CLOSED;
            if (a == 0) return 1;
        }
        uint32_t got;
        int r = net_read(s->sock, s->ib + s->ib_len, want - s->ib_len, &got);
        if (r) return r;
        if (!got) return ERR_NET_CLOSED;
        s->ib_len += got;
    }
    return 0;
}

/* the next packet, its payload in pl; 1 if it has not all come and wait is false */
static int read_packet(ssh_t *s, bool wait) {
    dir_t *d = &s->in;
    bool clear_len = d->kind != C_CTR || d->etm;
    if (!s->need) {
        int r = fill(s, clear_len ? 4 : 16, wait);
        if (r) return r;
        if (!clear_len) ctr_crypt(d, s->ib, 16);
        uint32_t len = be32(s->ib);
        uint32_t block = d->kind == C_NONE ? 8 : 16;
        if (len < 5 || len > MAX_PACKET - 64 || (clear_len && d->kind != C_NONE ? len : len + 4) % block)
            return ERR_SSH_PROTOCOL;
        s->need = 4 + len + mac_len(d);
    }
    int r = fill(s, s->need, wait);
    if (r) return r;
    uint8_t *p = s->ib;
    uint32_t len = be32(p);
    uint8_t mac[32];
    switch (d->kind) {
    case C_CTR:
        if (d->etm) {
            mac_of(d, s->seq_in, p, 4 + len, mac);
            if (!same32(mac, p + 4 + len)) return ERR_SSH_PROTOCOL;
            ctr_crypt(d, p + 4, len);
        } else {
            ctr_crypt(d, p + 16, 4 + len - 16);
            mac_of(d, s->seq_in, p, 4 + len, mac);
            if (!same32(mac, p + 4 + len)) return ERR_SSH_PROTOCOL;
        }
        break;
    case C_GCM:
        if (mbedtls_gcm_auth_decrypt(&d->gcm, len, d->iv, 12, p, 4, p + 4 + len, 16, p + 4, p + 4))
            return ERR_SSH_PROTOCOL;
        gcm_next_iv(d);
        break;
    }
    uint8_t pad = p[4];
    if (pad < 4 || pad > len - 1) return ERR_SSH_PROTOCOL;
    s->pl = p + 5;
    s->pl_len = len - 1 - pad;
    s->seq_in++;
    s->need = 0;
    s->ib_len = 0;
    if (!s->pl_len) return ERR_SSH_PROTOCOL;
    return 0;
}

static int send_packet(ssh_t *s, const uint8_t *payload, uint32_t n) {
    dir_t *d = &s->out;
    bool clear_len = d->kind != C_CTR || d->etm;
    uint32_t block = d->kind == C_NONE ? 8 : 16;
    uint32_t pad = block - ((clear_len && d->kind != C_NONE ? 1 : 5) + n) % block;
    if (pad < 4) pad += block;
    uint32_t len = 1 + n + pad, ml = mac_len(d);
    if (4 + len + ml > OUT_SIZE) return ERR_SSH_PROTOCOL;
    uint8_t *p = s->ob;
    put_be32(p, len);
    p[4] = (uint8_t)pad;
    memmove(p + 5, payload, n);
    random_bytes(p + 5 + n, pad);
    switch (d->kind) {
    case C_CTR:
        if (d->etm) {
            ctr_crypt(d, p + 4, len);
            mac_of(d, s->seq_out, p, 4 + len, p + 4 + len);
        } else {
            mac_of(d, s->seq_out, p, 4 + len, p + 4 + len);
            ctr_crypt(d, p, 4 + len);
        }
        break;
    case C_GCM:
        mbedtls_gcm_crypt_and_tag(&d->gcm, MBEDTLS_GCM_ENCRYPT, len, d->iv, 12, p, 4, p + 4, p + 4, 16, p + 4 + len);
        gcm_next_iv(d);
        break;
    }
    s->seq_out++;
    return net_write(s->sock, p, 4 + len + ml);
}

static int send_buf(ssh_t *s, buf_t *b) { return b->over ? ERR_SSH_PROTOCOL : send_packet(s, b->p, b->n); }

/* ---------------- key exchange ---------------- */
static void dir_free(dir_t *d) {
    if (d->kind == C_CTR) mbedtls_aes_free(&d->aes);
    if (d->kind == C_GCM) mbedtls_gcm_free(&d->gcm);
    if (d->mac) mbedtls_md_free(&d->hmac);
    memset(d, 0, sizeof *d);
}

typedef struct {
    char kex[40], hostkey[24], enc_cs[32], enc_sc[32], mac_cs[32], mac_sc[32];
} algs_t;

/* a key from K, H and a letter (RFC 4253 7.2), as long as need */
static void derive(const uint8_t *k, uint32_t kn, const uint8_t h[32], const uint8_t sid[32], char letter,
                   uint8_t *out, uint32_t need) {
    uint8_t blk[64]; /* room for two hashes */
    mbedtls_sha256_context c;
    mbedtls_sha256_init(&c);
    mbedtls_sha256_starts(&c, 0);
    mbedtls_sha256_update(&c, k, kn);
    mbedtls_sha256_update(&c, h, 32);
    mbedtls_sha256_update(&c, (const uint8_t *)&letter, 1);
    mbedtls_sha256_update(&c, sid, 32);
    mbedtls_sha256_finish(&c, blk);
    if (need > 32) {
        mbedtls_sha256_starts(&c, 0);
        mbedtls_sha256_update(&c, k, kn);
        mbedtls_sha256_update(&c, h, 32);
        mbedtls_sha256_update(&c, blk, 32);
        mbedtls_sha256_finish(&c, blk + 32);
    }
    mbedtls_sha256_free(&c);
    memcpy(out, blk, need);
}

static int set_dir(dir_t *d, const char *enc, const char *mac, const uint8_t *k, uint32_t kn, const uint8_t h[32],
                   const uint8_t sid[32], char iv_l, char key_l, char mac_l) {
    uint8_t iv[32], key[32], mk[32];
    dir_t n;
    memset(&n, 0, sizeof n);
    bool gcm = strstr(enc, "gcm") != NULL;
    n.key_len = strstr(enc, "256") ? 32 : 16;
    derive(k, kn, h, sid, iv_l, iv, gcm ? 12 : 16);
    derive(k, kn, h, sid, key_l, key, (uint32_t)n.key_len);
    if (gcm) {
        n.kind = C_GCM;
        mbedtls_gcm_init(&n.gcm);
        if (mbedtls_gcm_setkey(&n.gcm, MBEDTLS_CIPHER_ID_AES, key, (unsigned)n.key_len * 8)) return ERR_SSH_PROTOCOL;
        memcpy(n.iv, iv, 12);
    } else {
        n.kind = C_CTR;
        mbedtls_aes_init(&n.aes);
        mbedtls_aes_setkey_enc(&n.aes, key, (unsigned)n.key_len * 8);
        memcpy(n.ctr, iv, 16);
        n.etm = strstr(mac, "etm") != NULL;
        n.mac = true;
        derive(k, kn, h, sid, mac_l, mk, 32);
        mbedtls_md_init(&n.hmac);
        if (mbedtls_md_setup(&n.hmac, mbedtls_md_info_from_type(MBEDTLS_MD_SHA256), 1) ||
            mbedtls_md_hmac_starts(&n.hmac, mk, 32))
            return ERR_SSH_PROTOCOL;
    }
    dir_free(d);
    *d = n;
    memset(key, 0, sizeof key);
    memset(mk, 0, sizeof mk);
    return 0;
}

static void hash_str(mbedtls_sha256_context *c, const void *d, uint32_t n) {
    uint8_t l[4];
    put_be32(l, n);
    mbedtls_sha256_update(c, l, 4);
    mbedtls_sha256_update(c, d, n);
}

/* the host key's type and fingerprint, as OpenSSH shows them */
static void describe_key(ssh_t *s, const uint8_t *ks, uint32_t kn) {
    uint8_t h[32], b64[48];
    size_t bl = 0;
    rd_t r = {ks, kn, 0, false};
    uint32_t tn;
    const uint8_t *t = get_str(&r, &tn);
    mbedtls_sha256(ks, kn, h, 0);
    mbedtls_base64_encode(b64, sizeof b64, &bl, h, 32);
    while (bl && b64[bl - 1] == '=') bl--;
    snprintf(s->key_text, sizeof s->key_text, "%.*s SHA256:%.*s", (int)(tn > 40 ? 40 : tn), t, (int)bl, b64);
}

/* is sig the host key ks's signature of h? */
static int check_signature(const char *alg, const uint8_t *ks, uint32_t kn, const uint8_t *sig, uint32_t sn,
                           const uint8_t h[32]) {
    rd_t k = {ks, kn, 0, false}, g = {sig, sn, 0, false};
    uint32_t tn, sgn, bn;
    const uint8_t *t = get_str(&k, &tn), *st = get_str(&g, &sgn), *blob = get_str(&g, &bn);
    if (k.bad || g.bad || !str_is(st, sgn, alg)) return ERR_SSH_HOSTKEY;
    if (!strcmp(alg, "ssh-ed25519")) {
        uint32_t pn;
        const uint8_t *pk = get_str(&k, &pn);
        if (!str_is(t, tn, "ssh-ed25519") || pn != 32 || bn != 64) return ERR_SSH_HOSTKEY;
        return ed25519_verify(blob, h, 32, pk) ? ERR_SSH_HOSTKEY : 0;
    }
    if (!strcmp(alg, "ecdsa-sha2-nistp256")) {
        uint32_t cn, qn, rn, sn2;
        const uint8_t *curve = get_str(&k, &cn), *q = get_str(&k, &qn);
        rd_t rs = {blob, bn, 0, false};
        const uint8_t *rr = get_str(&rs, &rn), *ss = get_str(&rs, &sn2);
        if (!str_is(t, tn, alg) || !str_is(curve, cn, "nistp256") || k.bad || rs.bad) return ERR_SSH_HOSTKEY;
        uint8_t dig[32];
        mbedtls_sha256(h, 32, dig, 0);
        mbedtls_ecp_group grp;
        mbedtls_ecp_point Q;
        mbedtls_mpi r, sv;
        mbedtls_ecp_group_init(&grp);
        mbedtls_ecp_point_init(&Q);
        mbedtls_mpi_init(&r);
        mbedtls_mpi_init(&sv);
        int e = mbedtls_ecp_group_load(&grp, MBEDTLS_ECP_DP_SECP256R1) || mbedtls_ecp_point_read_binary(&grp, &Q, q, qn) ||
                mbedtls_ecp_check_pubkey(&grp, &Q) || mbedtls_mpi_read_binary(&r, rr, rn) ||
                mbedtls_mpi_read_binary(&sv, ss, sn2) || mbedtls_ecdsa_verify(&grp, dig, 32, &Q, &r, &sv);
        mbedtls_mpi_free(&r);
        mbedtls_mpi_free(&sv);
        mbedtls_ecp_point_free(&Q);
        mbedtls_ecp_group_free(&grp);
        return e ? ERR_SSH_HOSTKEY : 0;
    }
    /* rsa-sha2-256 and rsa-sha2-512: the key is ssh-rsa */
    uint32_t en, nn;
    const uint8_t *ev = get_str(&k, &en), *nv = get_str(&k, &nn);
    if (!str_is(t, tn, "ssh-rsa") || k.bad) return ERR_SSH_HOSTKEY;
    bool big = strstr(alg, "512") != NULL;
    uint8_t dig[64];
    if (big)
        mbedtls_sha512(h, 32, dig, 0);
    else
        mbedtls_sha256(h, 32, dig, 0);
    mbedtls_rsa_context rsa;
    mbedtls_rsa_init(&rsa);
    int e = mbedtls_rsa_import_raw(&rsa, nv, nn, NULL, 0, NULL, 0, NULL, 0, ev, en) || mbedtls_rsa_complete(&rsa);
    size_t klen = mbedtls_rsa_get_len(&rsa);
    uint8_t *full = NULL;
    if (!e && bn <= klen && klen <= 1024) { /* a signature with its leading zeros left out is padded again */
        full = calloc(1, klen);
        if (full) {
            memcpy(full + klen - bn, blob, bn);
            e = mbedtls_rsa_pkcs1_verify(&rsa, big ? MBEDTLS_MD_SHA512 : MBEDTLS_MD_SHA256, big ? 64 : 32, dig, full);
        } else
            e = 1;
    } else
        e = 1;
    free(full);
    mbedtls_rsa_free(&rsa);
    return e ? ERR_SSH_HOSTKEY : 0;
}

static int handle_generic(ssh_t *s, bool *handled);
static int do_kex(ssh_t *s, const uint8_t *their_init, uint32_t their_len);
static int srv_kex(ssh_t *s, const uint8_t *their_init, uint32_t their_len);

/* the next message for the caller, the transport's own ones dealt with */
static int next_msg(ssh_t *s) {
    for (;;) {
        int r = read_packet(s, true);
        if (r) return r;
        bool handled;
        r = handle_generic(s, &handled);
        if (r) return r;
        if (!handled) return 0;
    }
}

static int send_kexinit(ssh_t *s, buf_t *b) {
    uint8_t cookie[16];
    random_bytes(cookie, 16);
    put_u8(b, MSG_KEXINIT);
    put(b, cookie, 16);
    put_cstr(b, s->kexed ? "curve25519-sha256,curve25519-sha256@libssh.org,ecdh-sha2-nistp256" : KEX_ALGS);
    put_cstr(b, HOSTKEY_ALGS);
    put_cstr(b, CIPHER_ALGS);
    put_cstr(b, CIPHER_ALGS);
    put_cstr(b, MAC_ALGS);
    put_cstr(b, MAC_ALGS);
    put_cstr(b, "none");
    put_cstr(b, "none");
    put_cstr(b, "");
    put_cstr(b, "");
    put_u8(b, 0);
    put_u32(b, 0);
    return send_buf(s, b);
}

/* the exchange itself, once both KEXINITs are known (ours is in mine) */
static int kex_finish(ssh_t *s, const uint8_t *mine, uint32_t mine_len, const uint8_t *theirs, uint32_t theirs_len) {
    algs_t a;
    rd_t r = {theirs, theirs_len, 17, false};
    uint32_t n[10];
    const uint8_t *l[10];
    for (int i = 0; i < 10; i++) l[i] = get_str(&r, &n[i]);
    bool follows = get_u8(&r) != 0;
    if (r.bad) return ERR_SSH_PROTOCOL;
    if (choose(KEX_ALGS, l[0], n[0], a.kex, sizeof a.kex) || choose(HOSTKEY_ALGS, l[1], n[1], a.hostkey, sizeof a.hostkey) ||
        choose(CIPHER_ALGS, l[2], n[2], a.enc_cs, sizeof a.enc_cs) || choose(CIPHER_ALGS, l[3], n[3], a.enc_sc, sizeof a.enc_sc) ||
        !in_list(l[6], n[6], "none", 4) || !in_list(l[7], n[7], "none", 4))
        return ERR_SSH_ALGO;
    a.mac_cs[0] = a.mac_sc[0] = 0;
    if (!strstr(a.enc_cs, "gcm") && choose(MAC_ALGS, l[4], n[4], a.mac_cs, sizeof a.mac_cs)) return ERR_SSH_ALGO;
    if (!strstr(a.enc_sc, "gcm") && choose(MAC_ALGS, l[5], n[5], a.mac_sc, sizeof a.mac_sc)) return ERR_SSH_ALGO;
    if (!s->kexed) {
        s->strict = in_list(l[0], n[0], "kex-strict-s-v00@openssh.com", 28);
        if (s->strict && s->seq_in != 1) return ERR_SSH_PROTOCOL; /* its KEXINIT must come first */
    }
    /* a guessed first exchange packet that guessed wrong is thrown away */
    bool skip = false;
    if (follows) {
        uint32_t i = 0;
        while (i < n[0] && l[0][i] != ',') i++;
        uint32_t j = 0;
        while (j < n[1] && l[1][j] != ',') j++;
        skip = !(i == strlen(a.kex) && !memcmp(l[0], a.kex, i) && j == strlen(a.hostkey) && !memcmp(l[1], a.hostkey, j));
    }

    bool x25519 = strncmp(a.kex, "curve25519", 10) == 0;
    mbedtls_ecp_group grp;
    mbedtls_mpi d, z;
    mbedtls_ecp_point Q, Qp;
    mbedtls_ecp_group_init(&grp);
    mbedtls_mpi_init(&d);
    mbedtls_mpi_init(&z);
    mbedtls_ecp_point_init(&Q);
    mbedtls_ecp_point_init(&Qp);
    uint8_t qc[65], k[32], h[32];
    size_t qcn = 0;
    int e = 0;
    if (mbedtls_ecp_group_load(&grp, x25519 ? MBEDTLS_ECP_DP_CURVE25519 : MBEDTLS_ECP_DP_SECP256R1) ||
        mbedtls_ecp_gen_keypair(&grp, &d, &Q, mbedtls_ctr_drbg_random, &drbg) ||
        mbedtls_ecp_point_write_binary(&grp, &Q, MBEDTLS_ECP_PF_UNCOMPRESSED, &qcn, qc, sizeof qc))
        e = ERR_SSH_PROTOCOL;
    uint8_t tmp[80];
    buf_t b = {tmp, 0, sizeof tmp, false};
    put_u8(&b, MSG_KEX_ECDH_INIT);
    put_str(&b, qc, (uint32_t)qcn);
    if (!e) e = send_buf(s, &b);
    /* the reply */
    while (!e) {
        e = read_packet(s, true);
        if (e) break;
        if (skip) {
            skip = false;
            continue;
        }
        if (s->pl[0] == MSG_KEX_ECDH_REPLY) break;
        if (s->strict || (s->pl[0] != MSG_IGNORE && s->pl[0] != MSG_DEBUG)) e = ERR_SSH_PROTOCOL;
    }
    uint32_t ksn = 0, qsn = 0, sgn = 0;
    const uint8_t *ks = NULL, *qs = NULL, *sig = NULL;
    if (!e) {
        rd_t rr = {s->pl, s->pl_len, 1, false};
        ks = get_str(&rr, &ksn);
        qs = get_str(&rr, &qsn);
        sig = get_str(&rr, &sgn);
        if (rr.bad || (x25519 && qsn != 32) || (!x25519 && qsn != 65)) e = ERR_SSH_PROTOCOL;
    }
    if (!e && (mbedtls_ecp_point_read_binary(&grp, &Qp, qs, qsn) || mbedtls_ecp_check_pubkey(&grp, &Qp) ||
               mbedtls_ecdh_compute_shared(&grp, &z, &Qp, &d, mbedtls_ctr_drbg_random, &drbg)))
        e = ERR_SSH_PROTOCOL;
    if (!e) {
        /* K: X25519's 32 bytes as a big-endian number (RFC 8731), or P-256's x */
        if (x25519)
            mbedtls_mpi_write_binary_le(&z, k, 32);
        else
            mbedtls_mpi_write_binary(&z, k, 32);
        uint8_t kenc[40];
        buf_t kb = {kenc, 0, sizeof kenc, false};
        put_mpint(&kb, k, 32);
        mbedtls_sha256_context c;
        mbedtls_sha256_init(&c);
        mbedtls_sha256_starts(&c, 0);
        hash_str(&c, OUR_VERSION, (uint32_t)strlen(OUR_VERSION));
        hash_str(&c, s->version, (uint32_t)strlen(s->version));
        hash_str(&c, mine, mine_len);
        hash_str(&c, theirs, theirs_len);
        hash_str(&c, ks, ksn);
        hash_str(&c, qc, (uint32_t)qcn);
        hash_str(&c, qs, qsn);
        mbedtls_sha256_update(&c, kenc, kb.n);
        mbedtls_sha256_finish(&c, h);
        mbedtls_sha256_free(&c);
        if (!s->kexed) {
            describe_key(s, ks, ksn);
            memcpy(s->session_id, h, 32);
        } else {
            /* the key must not change in a later exchange */
            char was[100];
            memcpy(was, s->key_text, sizeof was);
            describe_key(s, ks, ksn);
            if (strcmp(was, s->key_text)) e = ERR_SSH_HOSTKEY;
        }
        if (!e) e = check_signature(a.hostkey, ks, ksn, sig, sgn, h);
        /* NEWKEYS each way, and the new keys with them */
        uint8_t nk = MSG_NEWKEYS;
        if (!e) e = send_packet(s, &nk, 1);
        if (!e) e = set_dir(&s->out, a.enc_cs, a.mac_cs, kenc, kb.n, h, s->session_id, 'A', 'C', 'E');
        if (!e && s->strict) s->seq_out = 0;
        while (!e) {
            e = read_packet(s, true);
            if (e) break;
            if (s->pl[0] == MSG_NEWKEYS) break;
            if (s->strict || (s->pl[0] != MSG_IGNORE && s->pl[0] != MSG_DEBUG)) e = ERR_SSH_PROTOCOL;
        }
        if (!e) e = set_dir(&s->in, a.enc_sc, a.mac_sc, kenc, kb.n, h, s->session_id, 'B', 'D', 'F');
        if (!e && s->strict) s->seq_in = 0;
        memset(kenc, 0, sizeof kenc);
    }
    memset(k, 0, sizeof k);
    mbedtls_ecp_point_free(&Q);
    mbedtls_ecp_point_free(&Qp);
    mbedtls_mpi_free(&d);
    mbedtls_mpi_free(&z);
    mbedtls_ecp_group_free(&grp);
    if (!e) s->kexed = true;
    return e;
}

/* a key exchange the server starts with its KEXINIT (in their_init) */
static int do_kex(ssh_t *s, const uint8_t *their_init, uint32_t their_len) {
    uint8_t *theirs = malloc(their_len), *mine = malloc(1024);
    int e = (!theirs || !mine) ? ERR_NET_NOMEM : 0;
    if (!e) {
        memcpy(theirs, their_init, their_len);
        buf_t b = {mine, 0, 1024, false};
        e = send_kexinit(s, &b);
        if (!e) e = kex_finish(s, mine, b.n, theirs, their_len);
    }
    free(theirs);
    free(mine);
    return e;
}

/* messages any part of the conversation can bring */
static int handle_generic(ssh_t *s, bool *handled) {
    *handled = true;
    uint8_t t = s->pl[0];
    switch (t) {
    case MSG_IGNORE: case MSG_DEBUG: case MSG_UNIMPLEMENTED: case MSG_EXT_INFO: return 0;
    case MSG_DISCONNECT: s->closed = true; return ERR_NET_CLOSED;
    case MSG_KEXINIT: return s->server ? srv_kex(s, s->pl, s->pl_len) : do_kex(s, s->pl, s->pl_len);
    case MSG_GLOBAL_REQUEST: {
        rd_t r = {s->pl, s->pl_len, 1, false};
        uint32_t n;
        get_str(&r, &n);
        if (get_u8(&r)) {
            uint8_t f = MSG_REQUEST_FAILURE;
            return send_packet(s, &f, 1);
        }
        return 0;
    }
    }
    *handled = false;
    return 0;
}

/* ---------------- the connection ---------------- */
static void ssh_free(ssh_t *s) {
    if (!s) return;
    dir_free(&s->in);
    dir_free(&s->out);
    if (s->sock) net_close(s->sock);
    free(s->ib);
    free(s->ob);
    free(s->data);
    memset(s, 0, sizeof *s);
    free(s);
}

static int read_version(ssh_t *s) {
    for (int lines = 0; lines < 50; lines++) {
        int n = 0;
        for (;;) {
            int c = net_getc(s->sock);
            if (c == -1) return ERR_NET_CLOSED;
            if (c < -1) return c;
            if (c == '\n') break;
            if (n < (int)sizeof s->version - 1) s->version[n++] = (char)c;
        }
        if (n && s->version[n - 1] == '\r') n--;
        s->version[n] = 0;
        if (!strncmp(s->version, "SSH-2.0-", 8) || !strncmp(s->version, "SSH-1.99-", 9)) return 0;
        if (!strncmp(s->version, "SSH-", 4)) return ERR_SSH_ALGO; /* SSH 1 only */
    }
    return ERR_SSH_PROTOCOL;
}

static int ssh_open(const char *host, int port, ssh_t **out) {
    *out = NULL;
    int e = rng_init();
    if (e) return e;
    ssh_t *s = calloc(1, sizeof *s);
    if (!s) return ERR_NET_NOMEM;
    s->ib = malloc(MAX_PACKET);
    s->ob = malloc(OUT_SIZE);
    if (!s->ib || !s->ob) {
        ssh_free(s);
        return ERR_NET_NOMEM;
    }
    e = net_connect(host, port, false, &s->sock);
    if (e) {
        s->sock = NULL;
        ssh_free(s);
        return e;
    }
    char line[64];
    snprintf(line, sizeof line, "%s\r\n", OUR_VERSION);
    e = net_write(s->sock, line, (uint32_t)strlen(line));
    if (!e) e = read_version(s);
    /* our KEXINIT, then theirs: in strict mode it must be their first packet */
    uint8_t *mine = malloc(1024);
    if (!mine) e = e ? e : ERR_NET_NOMEM;
    buf_t b = {mine, 0, 1024, false};
    if (!e) e = send_kexinit(s, &b);
    while (!e) {
        e = read_packet(s, true);
        if (e) break;
        if (s->pl[0] == MSG_KEXINIT) break;
        if (s->pl[0] != MSG_IGNORE && s->pl[0] != MSG_DEBUG) e = ERR_SSH_PROTOCOL;
    }
    if (!e) {
        uint8_t *theirs = malloc(s->pl_len);
        if (!theirs) e = ERR_NET_NOMEM;
        else {
            uint32_t tn = s->pl_len;
            memcpy(theirs, s->pl, tn);
            e = kex_finish(s, mine, b.n, theirs, tn);
            free(theirs);
        }
    }
    free(mine);
    /* the user-authentication service */
    if (!e) {
        uint8_t tmp[32];
        buf_t r = {tmp, 0, sizeof tmp, false};
        put_u8(&r, MSG_SERVICE_REQUEST);
        put_cstr(&r, "ssh-userauth");
        e = send_buf(s, &r);
    }
    if (!e) e = next_msg(s);
    if (!e && s->pl[0] != MSG_SERVICE_ACCEPT) e = ERR_SSH_PROTOCOL;
    if (e) {
        ssh_free(s);
        return e;
    }
    *out = s;
    return 0;
}

static int ssh_login(ssh_t *s, const char *user, const char *pass) {
    uint8_t tmp[400];
    buf_t b = {tmp, 0, sizeof tmp, false};
    put_u8(&b, MSG_USERAUTH_REQUEST);
    put_cstr(&b, user);
    put_cstr(&b, "ssh-connection");
    put_cstr(&b, "password");
    put_u8(&b, 0);
    put_cstr(&b, pass);
    int e = send_buf(s, &b);
    memset(tmp, 0, sizeof tmp);
    bool kbd = false;
    while (!e) {
        e = next_msg(s);
        if (e) break;
        rd_t r = {s->pl, s->pl_len, 1, false};
        switch (s->pl[0]) {
        case MSG_USERAUTH_SUCCESS: return 0;
        case MSG_USERAUTH_BANNER: break;
        case MSG_USERAUTH_FAILURE: {
            uint32_t n;
            const uint8_t *methods = get_str(&r, &n);
            if (kbd || !in_list(methods, n, "keyboard-interactive", 20)) return ERR_SSH_AUTH;
            kbd = true;
            b.n = 0;
            put_u8(&b, MSG_USERAUTH_REQUEST);
            put_cstr(&b, user);
            put_cstr(&b, "ssh-connection");
            put_cstr(&b, "keyboard-interactive");
            put_cstr(&b, "");
            put_cstr(&b, "");
            e = send_buf(s, &b);
            break;
        }
        case MSG_USERAUTH_INFO_REQUEST: {
            if (!kbd) return ERR_SSH_AUTH; /* the password has to be changed */
            uint32_t n;
            get_str(&r, &n);
            get_str(&r, &n);
            get_str(&r, &n);
            uint32_t prompts = get_u32(&r);
            if (r.bad || prompts > 8) return ERR_SSH_PROTOCOL;
            b.n = 0;
            put_u8(&b, MSG_USERAUTH_INFO_RESPONSE);
            put_u32(&b, prompts);
            for (uint32_t i = 0; i < prompts; i++) put_cstr(&b, pass); /* the password answers each question */
            e = send_buf(s, &b);
            memset(tmp, 0, sizeof tmp);
            break;
        }
        default: e = ERR_SSH_PROTOCOL;
        }
    }
    return e;
}

/* ---------------- the session channel ---------------- */
static int send_adjust(ssh_t *s) { /* let the server send more, as what came is read */
    uint32_t room = CHAN_WINDOW - s->data_len - s->lwin;
    if (!s->chan || s->closed || room < CHAN_WINDOW / 2) return 0;
    uint8_t tmp[16];
    buf_t b = {tmp, 0, sizeof tmp, false};
    put_u8(&b, MSG_CHANNEL_WINDOW_ADJUST);
    put_u32(&b, s->rchan);
    put_u32(&b, room);
    s->lwin += room;
    return send_buf(s, &b);
}

/* what the channel's messages bring; *other is set for a message for the caller */
static int handle_channel(ssh_t *s, bool *other) {
    rd_t r = {s->pl, s->pl_len, 1, false};
    *other = false;
    switch (s->pl[0]) {
    case MSG_CHANNEL_DATA: case MSG_CHANNEL_EXTENDED_DATA: {
        get_u32(&r);
        if (s->pl[0] == MSG_CHANNEL_EXTENDED_DATA) get_u32(&r);
        uint32_t n;
        const uint8_t *d = get_str(&r, &n);
        if (r.bad || !s->data || n > s->lwin || s->data_len + n > CHAN_WINDOW) return ERR_SSH_PROTOCOL;
        memcpy(s->data + s->data_len, d, n);
        s->data_len += n;
        s->lwin -= n;
        return 0;
    }
    case MSG_CHANNEL_WINDOW_ADJUST:
        get_u32(&r);
        s->rwin += get_u32(&r);
        return 0;
    case MSG_CHANNEL_EOF: s->eof = true; return 0;
    case MSG_CHANNEL_CLOSE:
        if (!s->closed) {
            uint8_t tmp[8];
            buf_t b = {tmp, 0, sizeof tmp, false};
            put_u8(&b, MSG_CHANNEL_CLOSE);
            put_u32(&b, s->rchan);
            s->closed = true;
            return send_buf(s, &b);
        }
        return 0;
    case MSG_CHANNEL_REQUEST: { /* exit-status and the like: none needs an answer but a refusal */
        get_u32(&r);
        uint32_t n;
        get_str(&r, &n);
        if (get_u8(&r)) {
            uint8_t tmp[8];
            buf_t b = {tmp, 0, sizeof tmp, false};
            put_u8(&b, MSG_CHANNEL_FAILURE);
            put_u32(&b, s->rchan);
            return send_buf(s, &b);
        }
        return 0;
    }
    case MSG_CHANNEL_OPEN: { /* the server may not open channels to us */
        uint32_t n;
        get_str(&r, &n);
        uint32_t theirs = get_u32(&r);
        uint8_t tmp[32];
        buf_t b = {tmp, 0, sizeof tmp, false};
        put_u8(&b, MSG_CHANNEL_OPEN_FAILURE);
        put_u32(&b, theirs);
        put_u32(&b, 1);
        put_cstr(&b, "");
        put_cstr(&b, "");
        return send_buf(s, &b);
    }
    }
    *other = true;
    return 0;
}

/* the next message that is not channel traffic */
static int next_reply(ssh_t *s) {
    for (;;) {
        int e = next_msg(s);
        if (e) return e;
        bool other;
        e = handle_channel(s, &other);
        if (e) return e;
        if (other) return 0;
        if (s->closed) return ERR_NET_CLOSED;
    }
}

static int chan_request(ssh_t *s, const char *what, buf_t *extra) {
    uint8_t tmp[400];
    buf_t b = {tmp, 0, sizeof tmp, false};
    put_u8(&b, MSG_CHANNEL_REQUEST);
    put_u32(&b, s->rchan);
    put_cstr(&b, what);
    put_u8(&b, 1);
    if (extra) put(&b, extra->p, extra->n);
    int e = send_buf(s, &b);
    if (!e) e = next_reply(s);
    if (!e && s->pl[0] != MSG_CHANNEL_SUCCESS) e = ERR_SSH_PROTOCOL;
    return e;
}

/* the session channel, opened */
static int ssh_channel(ssh_t *s) {
    if (s->chan) return ERR_SSH_PROTOCOL;
    s->data = malloc(CHAN_WINDOW);
    if (!s->data) return ERR_NET_NOMEM;
    uint8_t tmp[64];
    buf_t b = {tmp, 0, sizeof tmp, false};
    put_u8(&b, MSG_CHANNEL_OPEN);
    put_cstr(&b, "session");
    put_u32(&b, 0);
    put_u32(&b, CHAN_WINDOW);
    put_u32(&b, CHAN_PACKET);
    int e = send_buf(s, &b);
    if (!e) e = next_reply(s);
    if (!e && s->pl[0] != MSG_CHANNEL_OPEN_CONFIRMATION) e = ERR_SSH_PROTOCOL;
    if (e) return e;
    rd_t r = {s->pl, s->pl_len, 1, false};
    get_u32(&r);
    s->rchan = get_u32(&r);
    s->rwin = get_u32(&r);
    s->rmax = get_u32(&r);
    s->lwin = CHAN_WINDOW;
    s->chan = true;
    if (r.bad) return ERR_SSH_PROTOCOL;
    return 0;
}

/* a command run instead of a shell ("exec"), or a subsystem such as sftp */
static int ssh_command(ssh_t *s, const char *kind, const char *what) {
    int e = ssh_channel(s);
    if (e) return e;
    uint8_t tmp[300];
    buf_t b = {tmp, 0, sizeof tmp, false};
    put_cstr(&b, what);
    if (b.over) return ERR_ARG_TYPE;
    return chan_request(s, kind, &b);
}

static int ssh_shell(ssh_t *s, int cols, int rows, const char *term) {
    int e = ssh_channel(s);
    if (e) return e;
    /* a pseudo-terminal: the type, the size, and Backspace as DEL (^?) or BS (^H) */
    uint8_t ptmp[96];
    buf_t p = {ptmp, 0, sizeof ptmp, false};
    put_cstr(&p, term);
    put_u32(&p, (uint32_t)cols);
    put_u32(&p, (uint32_t)rows);
    put_u32(&p, (uint32_t)cols * 6);
    put_u32(&p, (uint32_t)rows * 12);
    uint8_t modes[6] = {3, 0, 0, 0, 127, 0}; /* VERASE, TTY_OP_END */
    if (!strcmp(term, "vt52") || !strcmp(term, "dumb")) modes[4] = 8;
    put_str(&p, modes, sizeof modes);
    e = chan_request(s, "pty-req", &p);
    if (!e) e = chan_request(s, "shell", NULL);
    return e;
}

static int ssh_pump(ssh_t *s, bool wait) { /* one packet; 1 if none has come (and wait is false) */
    int e = read_packet(s, wait);
    if (e) return e;
    bool handled, other;
    e = handle_generic(s, &handled);
    if (e || handled) return e;
    e = handle_channel(s, &other);
    return e;
}

static int ssh_write_data(ssh_t *s, const uint8_t *p, uint32_t n) {
    while (n) {
        if (s->closed) return ERR_NET_CLOSED;
        while (!s->rwin) {
            int e = ssh_pump(s, true);
            if (e) return e;
            if (s->closed) return ERR_NET_CLOSED;
        }
        uint32_t k = n;
        if (k > s->rwin) k = s->rwin;
        if (k > s->rmax) k = s->rmax;
        if (k > OUT_SIZE - 100) k = OUT_SIZE - 100;
        uint8_t *msg = malloc(k + 12);
        if (!msg) return ERR_NET_NOMEM;
        buf_t b = {msg, 0, k + 12, false};
        put_u8(&b, MSG_CHANNEL_DATA);
        put_u32(&b, s->rchan);
        put_str(&b, p, k);
        int e = send_buf(s, &b);
        free(msg);
        if (e) return e;
        s->rwin -= k;
        p += k;
        n -= k;
    }
    return 0;
}

static int ssh_available(ssh_t *s) {
    for (int i = 0; i < 16; i++) {
        int e = ssh_pump(s, false);
        if (e) {
            if (e != 1 && e != ERR_INTERRUPT) s->closed = true;
            break;
        }
    }
    if (s->data_len) return (int)s->data_len;
    return (s->closed || s->eof) ? -1 : 0;
}

/* ---------------- the server: SFTP on the PicoCalc's card ----------------
 * SFTPD-SESSION runs one SSH session on a TCP connection a program has
 * accepted: the key exchange (as the client's, but signing with the
 * PicoCalc's own ECDSA P-256 host key), a password login (any user name,
 * the password set with SFTPD-PASSWORD), one session channel, and in it
 * the sftp subsystem only (version 3), on the files under SFTPD-ROOT.
 * There is no shell: pty, shell and exec requests are refused. */
static mbedtls_ecp_group srv_grp;
static mbedtls_mpi srv_d;
static mbedtls_ecp_point srv_Q;
static bool srv_key_ready;
static uint8_t srv_blob[120];
static uint32_t srv_blob_len;
static char srv_id[100];
static char srv_pass[65];
static char srv_root[200];
static uint32_t srv_reads, srv_writes;

static const char SRV_KEX_ALGS[] = "curve25519-sha256,curve25519-sha256@libssh.org,ecdh-sha2-nistp256,kex-strict-s-v00@openssh.com";

/* the first of the client's that we have too (the client's order wins) */
static int choose_theirs(const char *ours, const uint8_t *theirs, uint32_t tn, char *out, size_t outn) {
    uint32_t i = 0;
    while (i < tn) {
        uint32_t j = i;
        while (j < tn && theirs[j] != ',') j++;
        size_t n = j - i;
        const char *p = ours;
        while (*p) {
            const char *e = strchr(p, ',');
            size_t m = e ? (size_t)(e - p) : strlen(p);
            if (m == n && !memcmp(p, theirs + i, n) && strncmp(p, "kex-strict", 10) && n < outn) {
                memcpy(out, p, n);
                out[n] = 0;
                return 0;
            }
            p += m + (e != NULL);
        }
        i = j + 1;
    }
    return ERR_SSH_ALGO;
}

static int srv_send_kexinit(ssh_t *s, buf_t *b) {
    uint8_t cookie[16];
    random_bytes(cookie, 16);
    put_u8(b, MSG_KEXINIT);
    put(b, cookie, 16);
    put_cstr(b, s->kexed ? "curve25519-sha256,curve25519-sha256@libssh.org,ecdh-sha2-nistp256" : SRV_KEX_ALGS);
    put_cstr(b, "ecdsa-sha2-nistp256");
    put_cstr(b, CIPHER_ALGS);
    put_cstr(b, CIPHER_ALGS);
    put_cstr(b, MAC_ALGS);
    put_cstr(b, MAC_ALGS);
    put_cstr(b, "none");
    put_cstr(b, "none");
    put_cstr(b, "");
    put_cstr(b, "");
    put_u8(b, 0);
    put_u32(b, 0);
    return send_buf(s, b);
}

/* the exchange, the server's half: theirs is the client's KEXINIT, mine ours */
static int srv_kex_finish(ssh_t *s, const uint8_t *mine, uint32_t mine_len, const uint8_t *theirs, uint32_t theirs_len) {
    algs_t a;
    rd_t r = {theirs, theirs_len, 17, false};
    uint32_t n[10];
    const uint8_t *l[10];
    for (int i = 0; i < 10; i++) l[i] = get_str(&r, &n[i]);
    bool follows = get_u8(&r) != 0;
    if (r.bad) return ERR_SSH_PROTOCOL;
    if (choose_theirs(SRV_KEX_ALGS, l[0], n[0], a.kex, sizeof a.kex) ||
        choose_theirs("ecdsa-sha2-nistp256", l[1], n[1], a.hostkey, sizeof a.hostkey) ||
        choose_theirs(CIPHER_ALGS, l[2], n[2], a.enc_cs, sizeof a.enc_cs) ||
        choose_theirs(CIPHER_ALGS, l[3], n[3], a.enc_sc, sizeof a.enc_sc) ||
        !in_list(l[6], n[6], "none", 4) || !in_list(l[7], n[7], "none", 4))
        return ERR_SSH_ALGO;
    a.mac_cs[0] = a.mac_sc[0] = 0;
    if (!strstr(a.enc_cs, "gcm") && choose_theirs(MAC_ALGS, l[4], n[4], a.mac_cs, sizeof a.mac_cs)) return ERR_SSH_ALGO;
    if (!strstr(a.enc_sc, "gcm") && choose_theirs(MAC_ALGS, l[5], n[5], a.mac_sc, sizeof a.mac_sc)) return ERR_SSH_ALGO;
    if (!s->kexed) {
        s->strict = in_list(l[0], n[0], "kex-strict-c-v00@openssh.com", 28);
        if (s->strict && s->seq_in != 1) return ERR_SSH_PROTOCOL;
    }
    bool skip = false; /* a first exchange packet the client guessed wrong */
    if (follows) {
        uint32_t i = 0;
        while (i < n[0] && l[0][i] != ',') i++;
        skip = !(i == strlen(a.kex) && !memcmp(l[0], a.kex, i));
    }
    int e = 0;
    while (!e) { /* the client's ECDH_INIT */
        e = read_packet(s, true);
        if (e) break;
        if (skip) {
            skip = false;
            continue;
        }
        if (s->pl[0] == MSG_KEX_ECDH_INIT) break;
        if (s->strict || (s->pl[0] != MSG_IGNORE && s->pl[0] != MSG_DEBUG)) e = ERR_SSH_PROTOCOL;
    }
    if (e) return e;
    bool x25519 = strncmp(a.kex, "curve25519", 10) == 0;
    rd_t ri = {s->pl, s->pl_len, 1, false};
    uint32_t qcn;
    const uint8_t *qcp = get_str(&ri, &qcn);
    uint8_t qc[65];
    if (ri.bad || qcn != (x25519 ? 32u : 65u)) return ERR_SSH_PROTOCOL;
    memcpy(qc, qcp, qcn);
    mbedtls_ecp_group grp;
    mbedtls_mpi d, z, rr, ss;
    mbedtls_ecp_point Q, Qp;
    mbedtls_ecp_group_init(&grp);
    mbedtls_mpi_init(&d);
    mbedtls_mpi_init(&z);
    mbedtls_mpi_init(&rr);
    mbedtls_mpi_init(&ss);
    mbedtls_ecp_point_init(&Q);
    mbedtls_ecp_point_init(&Qp);
    uint8_t qs[65], k[32], h[32], dig[32];
    size_t qsn = 0;
    if (mbedtls_ecp_group_load(&grp, x25519 ? MBEDTLS_ECP_DP_CURVE25519 : MBEDTLS_ECP_DP_SECP256R1) ||
        mbedtls_ecp_gen_keypair(&grp, &d, &Q, mbedtls_ctr_drbg_random, &drbg) ||
        mbedtls_ecp_point_write_binary(&grp, &Q, MBEDTLS_ECP_PF_UNCOMPRESSED, &qsn, qs, sizeof qs) ||
        mbedtls_ecp_point_read_binary(&grp, &Qp, qc, qcn) || mbedtls_ecp_check_pubkey(&grp, &Qp) ||
        mbedtls_ecdh_compute_shared(&grp, &z, &Qp, &d, mbedtls_ctr_drbg_random, &drbg))
        e = ERR_SSH_PROTOCOL;
    uint8_t kenc[40];
    buf_t kb = {kenc, 0, sizeof kenc, false};
    if (!e) {
        if (x25519)
            mbedtls_mpi_write_binary_le(&z, k, 32);
        else
            mbedtls_mpi_write_binary(&z, k, 32);
        put_mpint(&kb, k, 32);
        mbedtls_sha256_context c;
        mbedtls_sha256_init(&c);
        mbedtls_sha256_starts(&c, 0);
        hash_str(&c, s->version, (uint32_t)strlen(s->version)); /* V_C */
        hash_str(&c, OUR_VERSION, (uint32_t)strlen(OUR_VERSION)); /* V_S */
        hash_str(&c, theirs, theirs_len);                         /* I_C */
        hash_str(&c, mine, mine_len);                             /* I_S */
        hash_str(&c, srv_blob, srv_blob_len);                     /* K_S */
        hash_str(&c, qc, qcn);                                    /* Q_C */
        hash_str(&c, qs, (uint32_t)qsn);                          /* Q_S */
        mbedtls_sha256_update(&c, kenc, kb.n);                    /* K */
        mbedtls_sha256_finish(&c, h);
        mbedtls_sha256_free(&c);
        if (!s->kexed) memcpy(s->session_id, h, 32);
        mbedtls_sha256(h, 32, dig, 0);
        if (mbedtls_ecdsa_sign(&srv_grp, &rr, &ss, &srv_d, dig, 32, mbedtls_ctr_drbg_random, &drbg)) e = ERR_SSH_PROTOCOL;
    }
    if (!e) {
        uint8_t rb[32], sb[32], sig[100], reply[300];
        mbedtls_mpi_write_binary(&rr, rb, 32);
        mbedtls_mpi_write_binary(&ss, sb, 32);
        buf_t inner = {sig, 0, sizeof sig, false};
        put_mpint(&inner, rb, 32);
        put_mpint(&inner, sb, 32);
        buf_t b = {reply, 0, sizeof reply, false};
        put_u8(&b, MSG_KEX_ECDH_REPLY);
        put_str(&b, srv_blob, srv_blob_len);
        put_str(&b, qs, (uint32_t)qsn);
        uint8_t sigb[140];
        buf_t sgb = {sigb, 0, sizeof sigb, false};
        put_cstr(&sgb, "ecdsa-sha2-nistp256");
        put_str(&sgb, sig, inner.n);
        put_str(&b, sigb, sgb.n);
        e = send_buf(s, &b);
        uint8_t nk = MSG_NEWKEYS;
        if (!e) e = send_packet(s, &nk, 1);
        if (!e) e = set_dir(&s->out, a.enc_sc, a.mac_sc, kenc, kb.n, h, s->session_id, 'B', 'D', 'F');
        if (!e && s->strict) s->seq_out = 0;
        while (!e) {
            e = read_packet(s, true);
            if (e) break;
            if (s->pl[0] == MSG_NEWKEYS) break;
            if (s->strict || (s->pl[0] != MSG_IGNORE && s->pl[0] != MSG_DEBUG)) e = ERR_SSH_PROTOCOL;
        }
        if (!e) e = set_dir(&s->in, a.enc_cs, a.mac_cs, kenc, kb.n, h, s->session_id, 'A', 'C', 'E');
        if (!e && s->strict) s->seq_in = 0;
    }
    memset(kenc, 0, sizeof kenc);
    memset(k, 0, sizeof k);
    mbedtls_ecp_point_free(&Q);
    mbedtls_ecp_point_free(&Qp);
    mbedtls_mpi_free(&d);
    mbedtls_mpi_free(&z);
    mbedtls_mpi_free(&rr);
    mbedtls_mpi_free(&ss);
    mbedtls_ecp_group_free(&grp);
    if (!e) s->kexed = true;
    return e;
}

/* a new exchange the client starts with its KEXINIT */
static int srv_kex(ssh_t *s, const uint8_t *their_init, uint32_t their_len) {
    uint8_t *theirs = malloc(their_len), *mine = malloc(1024);
    int e = (!theirs || !mine) ? ERR_NET_NOMEM : 0;
    if (!e) {
        memcpy(theirs, their_init, their_len);
        buf_t b = {mine, 0, 1024, false};
        e = srv_send_kexinit(s, &b);
        if (!e) e = srv_kex_finish(s, mine, b.n, theirs, their_len);
    }
    free(theirs);
    free(mine);
    return e;
}

/* the host key: its blob (string type, string curve, string point) and fingerprint */
static int srv_key_publish(void) {
    uint8_t q[65];
    size_t qn = 0;
    if (mbedtls_ecp_point_write_binary(&srv_grp, &srv_Q, MBEDTLS_ECP_PF_UNCOMPRESSED, &qn, q, sizeof q))
        return ERR_SSH_PROTOCOL;
    buf_t b = {srv_blob, 0, sizeof srv_blob, false};
    put_cstr(&b, "ecdsa-sha2-nistp256");
    put_cstr(&b, "nistp256");
    put_str(&b, q, (uint32_t)qn);
    srv_blob_len = b.n;
    ssh_t tmp;
    describe_key(&tmp, srv_blob, srv_blob_len);
    memcpy(srv_id, tmp.key_text, sizeof srv_id);
    return 0;
}

/* load the host key from a file of 64 hex digits, or make one and keep it there */
static int srv_load_key(const char *path) {
    int e = rng_init();
    if (e) return e;
    if (srv_key_ready) {
        mbedtls_mpi_free(&srv_d);
        mbedtls_ecp_point_free(&srv_Q);
        mbedtls_ecp_group_free(&srv_grp);
        srv_key_ready = false;
    }
    mbedtls_ecp_group_init(&srv_grp);
    mbedtls_mpi_init(&srv_d);
    mbedtls_ecp_point_init(&srv_Q);
    if (mbedtls_ecp_group_load(&srv_grp, MBEDTLS_ECP_DP_SECP256R1)) return ERR_SSH_PROTOCOL;
    if (!fs_ready()) return ERR_NO_MEDIA;
    void *h;
    char hex[80];
    uint32_t got = 0;
    bool have = false;
    if (!fs_open(path, FS_READ, &h)) {
        fs_read(h, hex, 64, &got);
        fs_close(h);
        uint8_t raw[32];
        if (got == 64) {
            have = true;
            for (int i = 0; i < 32 && have; i++) {
                int v = 0;
                for (int j = 0; j < 2; j++) {
                    char c = hex[2 * i + j];
                    int d = c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;
                    if (d < 0) have = false;
                    v = v * 16 + d;
                }
                raw[i] = (uint8_t)v;
            }
        }
        if (have && (mbedtls_mpi_read_binary(&srv_d, raw, 32) || mbedtls_ecp_check_privkey(&srv_grp, &srv_d) ||
                     mbedtls_ecp_mul(&srv_grp, &srv_Q, &srv_d, &srv_grp.G, mbedtls_ctr_drbg_random, &drbg)))
            have = false;
        memset(raw, 0, sizeof raw);
    }
    if (!have) { /* a new key, kept for next time */
        uint8_t raw[32];
        if (mbedtls_ecp_gen_keypair(&srv_grp, &srv_d, &srv_Q, mbedtls_ctr_drbg_random, &drbg)) return ERR_SSH_PROTOCOL;
        mbedtls_mpi_write_binary(&srv_d, raw, 32);
        for (int i = 0; i < 32; i++) snprintf(hex + 2 * i, 3, "%02x", raw[i]);
        hex[64] = '\n';
        memset(raw, 0, sizeof raw);
        uint32_t put_n = 0;
        if (fs_open(path, FS_WRITE | FS_CREATE | FS_TRUNC, &h)) return ERR_FILE_IO;
        fs_write(h, hex, 65, &put_n);
        fs_close(h);
        if (put_n != 65) return ERR_FILE_IO;
    }
    memset(hex, 0, sizeof hex);
    srv_key_ready = true;
    return srv_key_publish();
}

/* ---- SFTP version 3 (draft-ietf-secsh-filexfer-02) on the card ---- */
enum { FXP_INIT = 1, FXP_VERSION, FXP_OPEN, FXP_CLOSE, FXP_READ, FXP_WRITE, FXP_LSTAT, FXP_FSTAT, FXP_SETSTAT,
       FXP_FSETSTAT, FXP_OPENDIR, FXP_READDIR, FXP_REMOVE, FXP_MKDIR, FXP_RMDIR, FXP_REALPATH, FXP_STAT,
       FXP_RENAME, FXP_READLINK, FXP_SYMLINK, FXP_STATUS = 101, FXP_HANDLE, FXP_DATA, FXP_NAME, FXP_ATTRS };
enum { FX_OK, FX_EOF, FX_NO_SUCH_FILE, FX_PERMISSION_DENIED, FX_FAILURE, FX_BAD_MESSAGE, FX_NO_CONNECTION,
       FX_CONNECTION_LOST, FX_OP_UNSUPPORTED };
#define SFTP_BUF 34816 /* the biggest request taken: a 32 KB write and its header */
#define SFTP_HANDLES 8
typedef struct {
    bool used, dir, append;
    void *h;
    char path[256]; /* the real path */
} fxh_t;
typedef struct {
    ssh_t *s;
    uint8_t *in;
    uint32_t in_len;
    fxh_t hs[SFTP_HANDLES];
    uint8_t out[4600];
} sftpd_t;

static int fx_send(sftpd_t *f, buf_t *b) { /* the length first, then the packet as built */
    put_be32(b->p, b->n - 4);
    if (b->over) return ERR_SSH_PROTOCOL;
    return ssh_write_data(f->s, b->p, b->n);
}
static void fx_start(sftpd_t *f, buf_t *b, int type, uint32_t id) {
    b->p = f->out;
    b->n = 4;
    b->cap = sizeof f->out;
    b->over = false;
    put_u8(b, (uint8_t)type);
    put_u32(b, id);
}
static int fx_status(sftpd_t *f, uint32_t id, int code) {
    static const char *const why[] = {"ok", "end of file", "no such file", "not allowed", "failed",
                                      "bad message", "no connection", "connection lost", "not supported"};
    buf_t b;
    fx_start(f, &b, FXP_STATUS, id);
    put_u32(&b, (uint32_t)code);
    put_cstr(&b, why[code]);
    put_cstr(&b, "en");
    return fx_send(f, &b);
}

/* a client's path made plain ("/a/b"), its . and .. gone, never above / */
static void fx_vpath(const uint8_t *p, uint32_t n, char *out, size_t outn) {
    size_t o = 0;
    out[o++] = '/';
    uint32_t i = 0;
    while (i < n) {
        while (i < n && p[i] == '/') i++;
        uint32_t j = i;
        while (j < n && p[j] != '/') j++;
        uint32_t len = j - i;
        if (len == 1 && p[i] == '.') {
        } else if (len == 2 && p[i] == '.' && p[i + 1] == '.') {
            if (o > 1) {
                o--;
                while (o > 1 && out[o - 1] != '/') o--;
                if (o > 1) o--;
            }
        } else if (len) {
            if (o > 1 && o < outn - 1) out[o++] = '/';
            for (uint32_t k = i; k < j && o < outn - 1; k++) out[o++] = (char)(p[k] == '\\' ? '_' : p[k]);
        }
        i = j;
    }
    out[o] = 0;
}
static void fx_real(const char *vpath, char *out, size_t outn) { /* on the card */
    size_t rn = strlen(srv_root), vn = strcmp(vpath, "/") ? strlen(vpath) : (rn ? 0 : 1);
    if (rn + vn >= outn) vn = outn - 1 - rn; /* (a path too long for the card anyway) */
    memcpy(out, srv_root, rn);
    memcpy(out + rn, vpath, vn);
    out[rn + vn] = 0;
}
/* the host key's own file is not served: whoever has it could pass for the PicoCalc */
static bool fx_hidden(const char *path) {
    const char *b = strrchr(path, '/');
    return !strcmp(b ? b + 1 : path, "ssh_host_key");
}
static void fx_path(rd_t *r, char *real, size_t rn) {
    uint32_t n;
    const uint8_t *p = get_str(r, &n);
    char v[256];
    fx_vpath(p, n, v, sizeof v);
    fx_real(v, real, rn);
}

/* FAT's date and time as seconds since 1970 (taken as UTC) */
static uint32_t fat_to_unix(uint32_t t) {
    if (!t) return 0;
    int y = (int)(t >> 25) + 1980, m = (int)(t >> 21 & 15), d = (int)(t >> 16 & 31);
    int hh = (int)(t >> 11 & 31), mm = (int)(t >> 5 & 63), ss = (int)(t & 31) * 2;
    if (m < 1 || m > 12 || d < 1) return 0;
    y -= m <= 2;
    int era = y / 400, yoe = y - era * 400;
    int doy = (153 * (m + (m > 2 ? -3 : 9)) + 2) / 5 + d - 1;
    int doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
    long days = (long)era * 146097 + doe - 719468;
    return (uint32_t)(days * 86400 + hh * 3600 + mm * 60 + ss);
}
static void fx_attrs(buf_t *b, bool dir, uint64_t size, uint32_t mtime) {
    put_u32(b, 1 | 4 | 8);
    put_u32(b, (uint32_t)(size >> 32));
    put_u32(b, (uint32_t)size);
    put_u32(b, dir ? 040755 : 0100644);
    uint32_t t = fat_to_unix(mtime);
    put_u32(b, t);
    put_u32(b, t);
}
static void fx_longname(char *out, size_t n, const char *name, bool dir, uint64_t size, uint32_t mtime) {
    static const char *const mon[] = {"Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"};
    int m = (int)(mtime >> 21 & 15), d = (int)(mtime >> 16 & 31), hh = (int)(mtime >> 11 & 31), mm = (int)(mtime >> 5 & 63);
    snprintf(out, n, "%s    1 pico     pico     %9llu %s %2d %02d:%02d %s", dir ? "drwxr-xr-x" : "-rw-r--r--",
             (unsigned long long)size, mon[(m >= 1 && m <= 12) ? m - 1 : 0], d, hh, mm, name);
}
static int fx_new_handle(sftpd_t *f) {
    for (int i = 0; i < SFTP_HANDLES; i++)
        if (!f->hs[i].used) return i;
    return -1;
}
static fxh_t *fx_handle(sftpd_t *f, rd_t *r) {
    uint32_t n;
    const uint8_t *p = get_str(r, &n);
    if (r->bad || n != 1 || p[0] < 'A' || p[0] >= 'A' + SFTP_HANDLES || !f->hs[p[0] - 'A'].used) return NULL;
    return &f->hs[p[0] - 'A'];
}
static void fx_close_handle(fxh_t *x) {
    if (!x->used) return;
    if (x->dir)
        fs_closedir(x->h);
    else
        fs_close(x->h);
    x->used = false;
}
static int fx_handle_reply(sftpd_t *f, uint32_t id, int i) {
    buf_t b;
    fx_start(f, &b, FXP_HANDLE, id);
    char c = (char)('A' + i);
    put_str(&b, &c, 1);
    return fx_send(f, &b);
}

/* one request: its answer goes back at once */
static int fx_request(sftpd_t *f, const uint8_t *p, uint32_t n) {
    rd_t r = {p, n, 1, false};
    uint8_t type = p[0];
    if (type == FXP_INIT) {
        buf_t b;
        fx_start(f, &b, FXP_VERSION, 3); /* no request id: the version takes its place */
        return fx_send(f, &b);
    }
    uint32_t id = get_u32(&r);
    char path[256], path2[256];
    fs_stat_t st;
    if (type != FXP_REALPATH && type != FXP_CLOSE && type != FXP_READ && type != FXP_WRITE && type != FXP_FSTAT &&
        type != FXP_READDIR && type != FXP_FSETSTAT && type < FXP_STATUS) {
        rd_t peek = r; /* a request naming the key file: as if it were not there */
        fx_path(&peek, path, sizeof path);
        if (!peek.bad && fx_hidden(path)) return fx_status(f, id, FX_NO_SUCH_FILE);
        if (type == FXP_RENAME) {
            fx_path(&peek, path2, sizeof path2);
            if (!peek.bad && fx_hidden(path2)) return fx_status(f, id, FX_PERMISSION_DENIED);
        }
    }
    switch (type) {
    case FXP_OPEN: {
        fx_path(&r, path, sizeof path);
        uint32_t pf = get_u32(&r);
        if (r.bad) return fx_status(f, id, FX_BAD_MESSAGE);
        int i = fx_new_handle(f);
        if (i < 0) return fx_status(f, id, FX_FAILURE);
        bool exists = !fs_stat(path, &st) && st.exists;
        if (exists && st.is_dir) return fx_status(f, id, FX_FAILURE);
        if ((pf & 32) && exists) return fx_status(f, id, FX_FAILURE); /* EXCL */
        if (!exists && !(pf & 8)) return fx_status(f, id, FX_NO_SUCH_FILE);
        int mode = (pf & 1 ? FS_READ : 0) | (pf & 2 ? FS_WRITE : 0) | (pf & 8 ? FS_CREATE : 0) | (pf & 16 ? FS_TRUNC : 0);
        if (!(mode & (FS_READ | FS_WRITE))) mode |= FS_READ;
        if (fs_open(path, mode, &f->hs[i].h)) return fx_status(f, id, exists ? FX_PERMISSION_DENIED : FX_FAILURE);
        f->hs[i].used = true;
        f->hs[i].dir = false;
        f->hs[i].append = (pf & 4) != 0;
        snprintf(f->hs[i].path, sizeof f->hs[i].path, "%s", path);
        if (pf & 2)
            srv_writes++;
        else
            srv_reads++;
        return fx_handle_reply(f, id, i);
    }
    case FXP_CLOSE: {
        fxh_t *x = fx_handle(f, &r);
        if (!x) return fx_status(f, id, FX_FAILURE);
        fx_close_handle(x);
        return fx_status(f, id, FX_OK);
    }
    case FXP_READ: {
        fxh_t *x = fx_handle(f, &r);
        uint32_t hi = get_u32(&r), lo = get_u32(&r), len = get_u32(&r);
        if (!x || x->dir || r.bad) return fx_status(f, id, FX_FAILURE);
        if (len > 4000) len = 4000;
        buf_t b;
        fx_start(f, &b, FXP_DATA, id);
        put_u32(&b, 0);
        uint32_t got = 0;
        if (fs_seek(x->h, (uint64_t)hi << 32 | lo) || fs_read(x->h, b.p + b.n, len, &got)) return fx_status(f, id, FX_FAILURE);
        if (!got) return fx_status(f, id, FX_EOF);
        put_be32(b.p + b.n - 4, got);
        b.n += got;
        return fx_send(f, &b);
    }
    case FXP_WRITE: {
        fxh_t *x = fx_handle(f, &r);
        uint32_t hi = get_u32(&r), lo = get_u32(&r), dn;
        const uint8_t *d = get_str(&r, &dn);
        if (!x || x->dir || r.bad) return fx_status(f, id, FX_FAILURE);
        uint64_t at = x->append ? fs_size(x->h) : ((uint64_t)hi << 32 | lo);
        uint32_t put_n = 0;
        if (fs_seek(x->h, at) || fs_write(x->h, d, dn, &put_n) || put_n != dn) return fx_status(f, id, FX_FAILURE);
        return fx_status(f, id, FX_OK);
    }
    case FXP_LSTAT: case FXP_STAT: case FXP_FSTAT: {
        bool dir;
        uint64_t size;
        uint32_t mt;
        if (type == FXP_FSTAT) {
            fxh_t *x = fx_handle(f, &r);
            if (!x) return fx_status(f, id, FX_FAILURE);
            if (fs_stat(x->path, &st)) st.exists = false;
            dir = x->dir;
            size = x->dir ? 0 : fs_size(x->h);
            mt = st.exists ? st.mtime : 0;
        } else {
            fx_path(&r, path, sizeof path);
            if (r.bad) return fx_status(f, id, FX_BAD_MESSAGE);
            if (fs_stat(path, &st) || !st.exists) return fx_status(f, id, FX_NO_SUCH_FILE);
            dir = st.is_dir;
            size = st.size;
            mt = st.mtime;
        }
        buf_t b;
        fx_start(f, &b, FXP_ATTRS, id);
        fx_attrs(&b, dir, size, mt);
        return fx_send(f, &b);
    }
    case FXP_SETSTAT: case FXP_FSETSTAT: return fx_status(f, id, FX_OK); /* times and modes: the card keeps none */
    case FXP_OPENDIR: {
        fx_path(&r, path, sizeof path);
        int i = fx_new_handle(f);
        if (r.bad || i < 0) return fx_status(f, id, FX_FAILURE);
        if (fs_stat(path, &st) || !st.exists) return fx_status(f, id, FX_NO_SUCH_FILE);
        if (!st.is_dir) return fx_status(f, id, FX_FAILURE);
        void *dh = fs_opendir(path);
        if (!dh) return fx_status(f, id, FX_FAILURE);
        f->hs[i].used = true;
        f->hs[i].dir = true;
        f->hs[i].h = dh;
        snprintf(f->hs[i].path, sizeof f->hs[i].path, "%s", path);
        return fx_handle_reply(f, id, i);
    }
    case FXP_READDIR: {
        fxh_t *x = fx_handle(f, &r);
        if (!x || !x->dir) return fx_status(f, id, FX_FAILURE);
        buf_t b;
        fx_start(f, &b, FXP_NAME, id);
        put_u32(&b, 0);
        uint32_t count = 0;
        static fs_dirent_t de;
        char ln[340];
        while (b.n < 3600 && count < 16 && fs_readdir(x->h, &de)) {
            if (fx_hidden(de.name)) continue;
            fx_longname(ln, sizeof ln, de.name, de.is_dir, de.size, de.mtime);
            put_cstr(&b, de.name);
            put_cstr(&b, ln);
            fx_attrs(&b, de.is_dir, de.size, de.mtime);
            count++;
        }
        if (!count) return fx_status(f, id, FX_EOF);
        put_be32(b.p + 9, count);
        return fx_send(f, &b);
    }
    case FXP_REMOVE:
        fx_path(&r, path, sizeof path);
        if (fs_stat(path, &st) || !st.exists) return fx_status(f, id, FX_NO_SUCH_FILE);
        return fx_status(f, id, st.is_dir || fs_delete(path) ? FX_FAILURE : FX_OK);
    case FXP_MKDIR:
        fx_path(&r, path, sizeof path);
        return fx_status(f, id, fs_mkdir(path) ? FX_FAILURE : FX_OK);
    case FXP_RMDIR:
        fx_path(&r, path, sizeof path);
        if (fs_stat(path, &st) || !st.exists) return fx_status(f, id, FX_NO_SUCH_FILE);
        return fx_status(f, id, fs_rmdir(path) ? FX_FAILURE : FX_OK);
    case FXP_REALPATH: {
        uint32_t pn;
        const uint8_t *pp = get_str(&r, &pn);
        char v[256];
        fx_vpath(pp, pn, v, sizeof v);
        buf_t b;
        fx_start(f, &b, FXP_NAME, id);
        put_u32(&b, 1);
        put_cstr(&b, v);
        put_cstr(&b, v);
        put_u32(&b, 0);
        return fx_send(f, &b);
    }
    case FXP_RENAME:
        fx_path(&r, path, sizeof path);
        fx_path(&r, path2, sizeof path2);
        if (r.bad) return fx_status(f, id, FX_BAD_MESSAGE);
        if (fs_stat(path, &st) || !st.exists) return fx_status(f, id, FX_NO_SUCH_FILE);
        if (!fs_stat(path2, &st) && st.exists) return fx_status(f, id, FX_FAILURE);
        return fx_status(f, id, fs_rename(path, path2) ? FX_FAILURE : FX_OK);
    default: return fx_status(f, id, FX_OP_UNSUPPORTED);
    }
}

/* the channel's data, as SFTP requests, until the client closes it */
static int sftpd_run(ssh_t *s) {
    sftpd_t *f = calloc(1, sizeof *f);
    if (!f) return ERR_NET_NOMEM;
    f->s = s;
    f->in = malloc(SFTP_BUF);
    int e = f->in ? 0 : ERR_NET_NOMEM;
    while (!e) {
        uint32_t k = s->data_len < SFTP_BUF - f->in_len ? s->data_len : SFTP_BUF - f->in_len;
        if (k) {
            memcpy(f->in + f->in_len, s->data, k);
            memmove(s->data, s->data + k, s->data_len - k);
            s->data_len -= k;
            f->in_len += k;
            e = send_adjust(s);
            if (e) break;
        }
        while (!e && f->in_len >= 4) {
            uint32_t len = be32(f->in);
            if (len < 1 || len > SFTP_BUF - 4) {
                e = ERR_SSH_PROTOCOL;
                break;
            }
            if (f->in_len < 4 + len) break;
            e = fx_request(f, f->in + 4, len);
            memmove(f->in, f->in + 4 + len, f->in_len - 4 - len);
            f->in_len -= 4 + len;
        }
        if (e || ((s->eof || s->closed) && !s->data_len)) break;
        if (!s->data_len) e = ssh_pump(s, true);
    }
    for (int i = 0; i < SFTP_HANDLES; i++) fx_close_handle(&f->hs[i]);
    free(f->in);
    free(f);
    return (e == ERR_NET_CLOSED) ? 0 : e;
}

/* the connection: keys, login, the channel and its sftp subsystem */
static int srv_session(nsock_t *sock) {
    if (!srv_key_ready) return ERR_SSH_HOSTKEY;
    int e = rng_init();
    if (e) return e;
    ssh_t *s = calloc(1, sizeof *s);
    if (!s) return ERR_NET_NOMEM;
    s->server = true;
    s->sock = sock;
    s->ib = malloc(MAX_PACKET);
    s->ob = malloc(OUT_SIZE);
    s->data = malloc(CHAN_WINDOW);
    if (!s->ib || !s->ob || !s->data) e = ERR_NET_NOMEM;
    net_set_timeout(sock, 60000);
    char line[64];
    snprintf(line, sizeof line, "%s\r\n", OUR_VERSION);
    if (!e) e = net_write(sock, line, (uint32_t)strlen(line));
    if (!e) e = read_version(s);
    uint8_t *mine = malloc(1024);
    if (!mine && !e) e = ERR_NET_NOMEM;
    buf_t b = {mine, 0, 1024, false};
    if (!e) e = srv_send_kexinit(s, &b);
    while (!e) {
        e = read_packet(s, true);
        if (e) break;
        if (s->pl[0] == MSG_KEXINIT) break;
        if (s->pl[0] != MSG_IGNORE && s->pl[0] != MSG_DEBUG) e = ERR_SSH_PROTOCOL;
    }
    if (!e) {
        uint8_t *theirs = malloc(s->pl_len);
        uint32_t tn = s->pl_len;
        if (!theirs)
            e = ERR_NET_NOMEM;
        else {
            memcpy(theirs, s->pl, tn);
            e = srv_kex_finish(s, mine, b.n, theirs, tn);
            free(theirs);
        }
    }
    free(mine);
    /* the service, the login and the channel */
    int tries = 0;
    bool authed = false, sftp = false;
    uint8_t tmp[160];
    while (!e && !sftp) {
        e = next_msg(s);
        if (e) break;
        rd_t r = {s->pl, s->pl_len, 1, false};
        buf_t o = {tmp, 0, sizeof tmp, false};
        switch (s->pl[0]) {
        case MSG_SERVICE_REQUEST: {
            uint32_t n;
            const uint8_t *name = get_str(&r, &n);
            if (!str_is(name, n, "ssh-userauth")) {
                e = ERR_SSH_PROTOCOL;
                break;
            }
            put_u8(&o, MSG_SERVICE_ACCEPT);
            put_cstr(&o, "ssh-userauth");
            e = send_buf(s, &o);
            break;
        }
        case MSG_USERAUTH_REQUEST: {
            uint32_t un, sn, mn, pn = 0;
            get_str(&r, &un);
            get_str(&r, &sn);
            const uint8_t *method = get_str(&r, &mn);
            const uint8_t *pw = NULL;
            if (str_is(method, mn, "password")) {
                get_u8(&r);
                pw = get_str(&r, &pn);
            }
            if (authed) break;
            size_t want = strlen(srv_pass);
            if (pw && !r.bad && want && pn == want) {
                uint8_t diff = 0;
                for (uint32_t i = 0; i < pn; i++) diff |= pw[i] ^ (uint8_t)srv_pass[i];
                authed = diff == 0;
            }
            if (authed) {
                put_u8(&o, MSG_USERAUTH_SUCCESS);
            } else {
                if (pw && ++tries >= 6) {
                    e = ERR_SSH_AUTH;
                    break;
                }
                put_u8(&o, MSG_USERAUTH_FAILURE);
                put_cstr(&o, "password");
                put_u8(&o, 0);
            }
            e = send_buf(s, &o);
            break;
        }
        case MSG_CHANNEL_OPEN: {
            uint32_t tn2;
            const uint8_t *kind = get_str(&r, &tn2);
            uint32_t theirs = get_u32(&r), win = get_u32(&r), maxp = get_u32(&r);
            if (!authed || s->chan || !str_is(kind, tn2, "session") || r.bad) {
                put_u8(&o, MSG_CHANNEL_OPEN_FAILURE);
                put_u32(&o, theirs);
                put_u32(&o, 1);
                put_cstr(&o, "only one session, for sftp");
                put_cstr(&o, "");
            } else {
                s->chan = true;
                s->rchan = theirs;
                s->rwin = win;
                s->rmax = maxp ? maxp : 32768;
                s->lwin = CHAN_WINDOW;
                put_u8(&o, MSG_CHANNEL_OPEN_CONFIRMATION);
                put_u32(&o, theirs);
                put_u32(&o, 0);
                put_u32(&o, CHAN_WINDOW);
                put_u32(&o, CHAN_PACKET);
            }
            e = send_buf(s, &o);
            break;
        }
        case MSG_CHANNEL_REQUEST: {
            get_u32(&r);
            uint32_t wn, nn = 0;
            const uint8_t *what = get_str(&r, &wn);
            bool reply = get_u8(&r) != 0;
            const uint8_t *name = (const uint8_t *)"";
            if (str_is(what, wn, "subsystem")) name = get_str(&r, &nn);
            sftp = s->chan && str_is(what, wn, "subsystem") && str_is(name, nn, "sftp");
            if (reply) { /* pty, shell, exec and the rest: there is no shell here */
                put_u8(&o, sftp ? MSG_CHANNEL_SUCCESS : MSG_CHANNEL_FAILURE);
                put_u32(&o, s->rchan);
                e = send_buf(s, &o);
            }
            break;
        }
        case MSG_CHANNEL_WINDOW_ADJUST:
            get_u32(&r);
            s->rwin += get_u32(&r);
            break;
        case MSG_CHANNEL_EOF: case MSG_CHANNEL_CLOSE: e = ERR_NET_CLOSED; break;
        default:
            put_u8(&o, MSG_UNIMPLEMENTED);
            put_u32(&o, s->seq_in - 1);
            e = send_buf(s, &o);
        }
    }
    if (!e) e = sftpd_run(s);
    if (s->sock && s->kexed && s->chan && !s->closed && (!e || e == ERR_NET_CLOSED)) {
        /* goodbye: the subsystem's exit status (scp looks at it), the channel's end, and the client's */
        uint8_t bye[48];
        buf_t o = {bye, 0, sizeof bye, false};
        put_u8(&o, MSG_CHANNEL_REQUEST);
        put_u32(&o, s->rchan);
        put_cstr(&o, "exit-status");
        put_u8(&o, 0);
        put_u32(&o, 0);
        int g = send_buf(s, &o);
        o.n = 0;
        put_u8(&o, MSG_CHANNEL_EOF);
        put_u32(&o, s->rchan);
        if (!g) g = send_buf(s, &o);
        o.n = 0;
        put_u8(&o, MSG_CHANNEL_CLOSE);
        put_u32(&o, s->rchan);
        if (!g) g = send_buf(s, &o);
        net_set_timeout(sock, 3000);
        while (!g && !s->closed) { /* its CLOSE in answer, or a few seconds */
            g = read_packet(s, true);
            if (!g && s->pl[0] == MSG_CHANNEL_CLOSE) break;
            if (!g && s->pl[0] == MSG_DISCONNECT) break;
        }
    }
    s->sock = NULL; /* the program's connection: it closes it */
    ssh_free(s);
    return e == ERR_NET_CLOSED ? 0 : e;
}

/* ---------------- file ids ---------------- */
static int ops_read(void *h, void *buf, uint32_t n, uint32_t *got) {
    ssh_t *s = (ssh_t *)h;
    *got = 0;
    while (!s->data_len) {
        if (s->closed || s->eof || !s->chan) return 0;
        int e = ssh_pump(s, true);
        if (e) {
            if (e == ERR_INTERRUPT) return e;
            s->closed = true;
            return 0;
        }
    }
    uint32_t k = n < s->data_len ? n : s->data_len;
    memcpy(buf, s->data, k);
    memmove(s->data, s->data + k, s->data_len - k);
    s->data_len -= k;
    *got = k;
    return send_adjust(s);
}

static int ops_write(void *h, const void *buf, uint32_t n) {
    ssh_t *s = (ssh_t *)h;
    if (!s->chan) return ERR_SSH_PROTOCOL;
    return ssh_write_data(s, (const uint8_t *)buf, n);
}

static int ops_flush(void *h) { return 0; }

static int ops_close(void *h) {
    ssh_t *s = (ssh_t *)h;
    if (s->sock && s->kexed) {
        uint8_t tmp[64];
        buf_t b = {tmp, 0, sizeof tmp, false};
        if (s->chan && !s->closed) {
            put_u8(&b, MSG_CHANNEL_CLOSE);
            put_u32(&b, s->rchan);
            send_buf(s, &b);
            b.n = 0;
        }
        put_u8(&b, MSG_DISCONNECT);
        put_u32(&b, 11); /* by application */
        put_cstr(&b, "bye");
        put_cstr(&b, "");
        send_buf(s, &b);
    }
    ssh_free(s);
    return 0;
}

static int ops_timeout(void *h, uint32_t ms) {
    net_set_timeout(((ssh_t *)h)->sock, ms);
    return 0;
}
static int ops_available(void *h) { return ssh_available((ssh_t *)h); }

const stream_ops_t ssh_ops = {ops_read, ops_write, ops_flush, ops_close, ops_timeout, ops_available};

int ssh_stream_available(void *h) { return ssh_available((ssh_t *)h); }
nsock_t *ssh_stream_socket(void *h) { return ((ssh_t *)h)->sock; }

/* ---------------- words ---------------- */
static ssh_t *ssh_of(cell fid) {
    ssh_t *s = (ssh_t *)file_stream(fid, &ssh_ops);
    if (!s) forth_throw(ERR_ARG_TYPE);
    return s;
}

static char *string_arg(char *buf, size_t n) { /* ( c-addr u -- ) */
    cell u = pop();
    const char *a = (const char *)pop();
    if (u < 0 || (size_t)u >= n) forth_throw(ERR_ARG_TYPE);
    memcpy(buf, a, (size_t)u);
    buf[u] = 0;
    return buf;
}

static void w_ssh_open(void) { /* ( c-addr u port -- fileid ior ) */
    cell port = pop();
    char host[129];
    string_arg(host, sizeof host);
    ssh_t *s;
    cell fid = 0;
    int e = ssh_open(host, (int)port, &s);
    if (!e) {
        e = file_open_stream(&ssh_ops, s, &fid);
        if (e) ssh_free(s);
    }
    push(e ? 0 : fid);
    push(e);
}

static void w_ssh_host_key(void) { /* ( fileid -- c-addr u ) */
    ssh_t *s = ssh_of(pop());
    push((cell)s->key_text);
    push((cell)strlen(s->key_text));
}

static void w_ssh_login(void) { /* ( pass u user u fileid -- ior ) */
    ssh_t *s = ssh_of(pop());
    char user[65], pass[129];
    string_arg(user, sizeof user);
    string_arg(pass, sizeof pass);
    int e = ssh_login(s, user, pass);
    memset(pass, 0, sizeof pass);
    push(e);
}

static void w_ssh_shell(void) { /* ( cols rows term-addr u fileid -- ior ) */
    ssh_t *s = ssh_of(pop());
    char term[33];
    string_arg(term, sizeof term);
    for (char *p = term; *p; p++)
        if (*p >= 'A' && *p <= 'Z') *p = (char)(*p + 32);
    cell rows = pop(), cols = pop();
    push(ssh_shell(s, (int)cols, (int)rows, term));
}

static void w_ssh_exec(void) { /* ( c-addr u fileid -- ior ) a command, its output to read */
    ssh_t *s = ssh_of(pop());
    char cmd[256];
    string_arg(cmd, sizeof cmd);
    push(ssh_command(s, "exec", cmd));
}

static void w_ssh_subsystem(void) { /* ( c-addr u fileid -- ior ) such as S" sftp" */
    ssh_t *s = ssh_of(pop());
    char name[64];
    string_arg(name, sizeof name);
    push(ssh_command(s, "subsystem", name));
}

static void w_sftpd_key(void) { /* ( c-addr u -- ior ) load the host key, or make and keep one */
    char path[200];
    string_arg(path, sizeof path);
    push(srv_load_key(path));
}
static void w_sftpd_fingerprint(void) { /* ( -- c-addr u ) */
    push((cell)srv_id);
    push((cell)strlen(srv_id));
}
static void w_sftpd_password(void) { /* ( c-addr u -- ) */
    string_arg(srv_pass, sizeof srv_pass);
}
static void w_sftpd_root(void) { /* ( c-addr u -- ) the folder clients see as / */
    string_arg(srv_root, sizeof srv_root);
    size_t n = strlen(srv_root);
    while (n && srv_root[n - 1] == '/') srv_root[--n] = 0;
}
static void w_sftpd_session(void) { /* ( fileid -- ior ) one client, on an accepted connection */
    cell fid = pop();
    nsock_t *sock = (nsock_t *)file_stream(fid, &net_tcp_ops);
    if (!sock) forth_throw(ERR_ARG_TYPE);
    push(srv_session(sock));
}
static void w_sftpd_counts(void) { /* ( -- files-read files-written ) since the start */
    push((cell)srv_reads);
    push((cell)srv_writes);
}

static void w_ssh_resize(void) { /* ( cols rows fileid -- ) */
    ssh_t *s = ssh_of(pop());
    cell rows = pop(), cols = pop();
    if (!s->chan || s->closed) return;
    uint8_t tmp[48];
    buf_t b = {tmp, 0, sizeof tmp, false};
    put_u8(&b, MSG_CHANNEL_REQUEST);
    put_u32(&b, s->rchan);
    put_cstr(&b, "window-change");
    put_u8(&b, 0);
    put_u32(&b, (uint32_t)cols);
    put_u32(&b, (uint32_t)rows);
    put_u32(&b, (uint32_t)cols * 6);
    put_u32(&b, (uint32_t)rows * 12);
    send_buf(s, &b);
}

const cword_t ssh_words[] = {
    {"SSH-OPEN", w_ssh_open, 0},
    {"SSH-HOST-KEY", w_ssh_host_key, 0},
    {"SSH-LOGIN", w_ssh_login, 0},
    {"SSH-SHELL", w_ssh_shell, 0},
    {"SSH-RESIZE", w_ssh_resize, 0},
    {"SSH-EXEC", w_ssh_exec, 0},
    {"SSH-SUBSYSTEM", w_ssh_subsystem, 0},
    {"SFTPD-KEY", w_sftpd_key, 0},
    {"SFTPD-FINGERPRINT", w_sftpd_fingerprint, 0},
    {"SFTPD-PASSWORD", w_sftpd_password, 0},
    {"SFTPD-ROOT", w_sftpd_root, 0},
    {"SFTPD-SESSION", w_sftpd_session, 0},
    {"SFTPD-COUNTS", w_sftpd_counts, 0},
    {0, 0, 0}};
