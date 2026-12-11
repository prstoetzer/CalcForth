/*
 * An SSH client (RFC 4251-4254), enough for a terminal session:
 *
 *   key exchange  curve25519-sha256 (and @libssh.org), ecdh-sha2-nistp256,
 *                 with OpenSSH's strict key exchange (kex-strict-c-v00)
 *   host keys     ssh-ed25519, ecdsa-sha2-nistp256, rsa-sha2-512, rsa-sha2-256
 *   ciphers       aes128-gcm@openssh.com, aes256-gcm@openssh.com,
 *                 aes128-ctr, aes256-ctr with hmac-sha2-256(-etm@openssh.com)
 *   login         password, then keyboard-interactive answered with it
 *   channel       one session with a pty and a shell
 *
 * The connection is a file id, so READ-FILE, WRITE-FILE, SOCKET-AVAILABLE
 * and CLOSE-FILE work on it as on a TCP connection.  The words:
 *   SSH-OPEN      ( c-addr u port -- fileid ior )  connect and agree keys
 *   SSH-HOST-KEY  ( fileid -- c-addr u )            "ssh-ed25519 SHA256:..."
 *   SSH-LOGIN     ( pass u user u fileid -- ior )
 *   SSH-SHELL     ( cols rows term-addr u fileid -- ior )
 *   SSH-RESIZE    ( cols rows fileid -- )
 * Checking the host key against the ones trusted is left to the program
 * (apps/net/terminal.fs keeps them in apps/net/known_hosts).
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
    case MSG_KEXINIT: return do_kex(s, s->pl, s->pl_len);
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
    uint8_t tmp[200];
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

static int ssh_shell(ssh_t *s, int cols, int rows, const char *term) {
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

const stream_ops_t ssh_ops = {ops_read, ops_write, ops_flush, ops_close};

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
    {0, 0, 0}};
