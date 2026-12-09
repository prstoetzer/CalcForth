/*
 * CalcForth Floating-Point word set (IEEE double precision, separate
 * floating-point stack).
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include <stdlib.h>
#include <math.h>
#include <ctype.h>
#include "forth.h"

/* REPRESENT core: fills buf with u digits, returns validity */
int represent(fcell r, char *buf, int u, cell *exp, bool *neg, bool *valid) {
    *neg = signbit(r) != 0;
    if (!isfinite(r)) {
        const char *t = isnan(r) ? "nan" : "inf";
        for (int i = 0; i < u; i++) buf[i] = i < 3 ? t[i] : ' ';
        *exp = 0;
        *valid = false;
        return 0;
    }
    if (u <= 0) {
        *exp = 0;
        *valid = true;
        return 0;
    }
    char tmp[400];
    int prec = u - 1;
    if (prec > 340) prec = 340;
    snprintf(tmp, sizeof tmp, "%.*e", prec, fabs(r));
    /* tmp: d.ddd...e+XX */
    int k = 0;
    const char *p = tmp;
    while (*p && *p != 'e') {
        if (isdigit((unsigned char)*p) && k < u) buf[k++] = *p;
        p++;
    }
    while (k < u) buf[k++] = '0';
    int e = 0;
    if (*p == 'e') e = atoi(p + 1);
    if (r == 0.0)
        *exp = 1;
    else
        *exp = e + 1;
    *valid = true;
    return u;
}

/* format for F. (mode 0), FE. (1), FS. (2) */
void fmt_float(fcell r, char *out, int outlen, int mode) {
    char dig[40];
    int prec = (int)vm.precision;
    if (prec < 1) prec = 1;
    if (prec > 17) prec = 17;
    cell n;
    bool neg, valid;
    represent(r, dig, prec, &n, &neg, &valid);
    int k = 0;
#define PUT(c)                        \
    do {                              \
        if (k < outlen - 1) out[k++] = (c); \
    } while (0)
    if (!valid) {
        if (neg) PUT('-');
        for (int i = 0; i < 3; i++) PUT(dig[i]);
        out[k] = 0;
        return;
    }
    if (neg) PUT('-');
    if (mode == 0) {
        int last = prec; /* trim trailing zeros */
        while (last > 0 && dig[last - 1] == '0') last--;
        if (r == 0.0) {
            PUT('0');
            PUT('.');
            out[k] = 0;
            return;
        }
        if (n <= 0) {
            PUT('0');
            PUT('.');
            for (cell i = 0; i < -n && k < outlen - 2; i++) PUT('0');
            for (int i = 0; i < last; i++) PUT(dig[i]);
        } else {
            for (cell i = 0; i < n && k < outlen - 2; i++) PUT(i < prec ? dig[i] : '0');
            PUT('.');
            for (int i = (int)n; i < last; i++) PUT(dig[i]);
        }
    } else {
        int lead = 1;
        cell e = n - 1;
        if (mode == 1) {
            cell m = e % 3;
            if (m < 0) m += 3;
            lead = 1 + (int)m;
            e -= m;
            if (r == 0.0) lead = 1, e = 0;
        }
        for (int i = 0; i < lead; i++) PUT(i < prec ? dig[i] : '0');
        PUT('.');
        for (int i = lead; i < prec; i++) PUT(dig[i]);
        PUT('E');
        char eb[24];
        snprintf(eb, sizeof eb, "%ld", (long)e);
        for (char *q = eb; *q; q++) PUT(*q);
    }
    out[k] = 0;
#undef PUT
}

/* >FLOAT conversion with Forth syntax */
bool to_float(const char *s, cell len, fcell *out) {
    cell i = 0;
    bool blank = true;
    for (cell j = 0; j < len; j++)
        if (s[j] != ' ') blank = false;
    if (blank) {
        *out = 0.0;
        return true;
    }
    char buf[400];
    int k = 0;
    if (len > 350) return false;
    if (s[i] == '+' || s[i] == '-') buf[k++] = s[i++];
    int nd = 0;
    while (i < len && isdigit((unsigned char)s[i])) buf[k++] = s[i++], nd++;
    if (i < len && s[i] == '.') {
        buf[k++] = s[i++];
        while (i < len && isdigit((unsigned char)s[i])) buf[k++] = s[i++], nd++;
    }
    if (nd == 0) return false;
    if (i < len) {
        char c = s[i];
        if (c == 'E' || c == 'e' || c == 'D' || c == 'd') {
            i++;
            buf[k++] = 'e';
            if (i < len && (s[i] == '+' || s[i] == '-')) buf[k++] = s[i++];
        } else if (c == '+' || c == '-') {
            buf[k++] = 'e';
            buf[k++] = s[i++];
        } else
            return false;
        int ne = 0;
        while (i < len && isdigit((unsigned char)s[i])) buf[k++] = s[i++], ne++;
        if (ne == 0) buf[k++] = '0';
    }
    if (i != len) return false;
    buf[k] = 0;
    *out = strtod(buf, NULL);
    return true;
}

static void w_to_float(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    fcell f;
    if (to_float(s, n, &f)) {
        fpush(f);
        push(FTRUE);
    } else
        push(FFALSE);
}

static void w_represent(void) {
    cell u = pop();
    char *buf = (char *)pop();
    fcell r = fpop();
    cell n;
    bool neg, valid;
    represent(r, buf, (int)u, &n, &neg, &valid);
    push(n);
    push(FLAG(neg));
    push(FLAG(valid));
}

static void out_float(int mode) {
    char buf[400];
    fmt_float(fpop(), buf, sizeof buf, mode);
    forth_puts(buf);
    forth_space();
}
static void w_fdot(void) { out_float(0); }
static void w_fedot(void) { out_float(1); }
static void w_fsdot(void) { out_float(2); }
static void w_precision(void) { push(vm.precision); }
static void w_set_precision(void) {
    cell p = pop();
    if (p < 1) p = 1;
    if (p > 17) p = 17;
    vm.precision = p;
}

static void w_fconstant(void) {
    fcell f = fpop();
    extern cell create_word(cell token);
    create_word(T_DOFCON);
    cell tmp[4] = {0};
    memcpy(tmp, &f, sizeof f);
    for (cell i = 0; i < (FLOATSZ + CELLSZ - 1) / CELLSZ; i++) comma(tmp[i]);
}
static void w_fvalue(void) {
    fcell f = fpop();
    extern cell create_word(cell token);
    create_word(T_DOFVALUE);
    cell tmp[4] = {0};
    memcpy(tmp, &f, sizeof f);
    for (cell i = 0; i < (FLOATSZ + CELLSZ - 1) / CELLSZ; i++) comma(tmp[i]);
}
static void w_fvariable(void) {
    extern cell create_word(cell token);
    create_word(T_DOCREATE);
    comma(0);
    cell tmp[4] = {0};
    for (cell i = 0; i < (FLOATSZ + CELLSZ - 1) / CELLSZ; i++) comma(tmp[i]);
}
static void w_fliteral(void) { compile_fliteral(fpop()); }
static void w_fcomma(void) {
    fcell f = fpop();
    align_here();
    allot(FLOATSZ);
    memcpy(vm.here - FLOATSZ, &f, sizeof f);
}
static void w_falign(void) { align_here(); }
static void w_faligned(void) { push((cell)ALIGN_UP(pop(), CELLSZ)); }
static void w_sfalign(void) {
    while ((ucell)vm.here & 3) ccomma(0);
}
static void w_sfaligned(void) { push((cell)ALIGN_UP(pop(), 4)); }
static void w_sfloat_plus(void) { push(pop() + 4); }
static void w_dfloat_plus(void) { push(pop() + 8); }
static void w_dfloats(void) { push(pop() * 8); }
static void w_sfloats(void) { push(pop() * 4); }
static void w_dffetch(void) {
    fcell f;
    memcpy(&f, (void *)pop(), sizeof f);
    fpush(f);
}
static void w_dfstore(void) {
    void *p = (void *)pop();
    fcell f = fpop();
    memcpy(p, &f, sizeof f);
}
static void w_fplus_store(void) {
    void *p = (void *)pop();
    fcell f, a = fpop();
    memcpy(&f, p, sizeof f);
    f += a;
    memcpy(p, &f, sizeof f);
}

#define F1(name, expr)            \
    static void name(void) {      \
        fcell x = fpop();         \
        fpush(expr);              \
    }
F1(w_fexp, exp(x))
F1(w_fexpm1, expm1(x))
F1(w_fln, log(x))
F1(w_flnp1, log1p(x))
F1(w_flog, log10(x))
F1(w_falog, pow(10.0, x))
F1(w_fsin, sin(x))
F1(w_fcos, cos(x))
F1(w_ftan, tan(x))
F1(w_fasin, asin(x))
F1(w_facos, acos(x))
F1(w_fatan, atan(x))
F1(w_fsinh, sinh(x))
F1(w_fcosh, cosh(x))
F1(w_ftanh, tanh(x))
F1(w_fasinh, asinh(x))
F1(w_facosh, acosh(x))
F1(w_fatanh, atanh(x))
F1(w_f2star, x * 2.0)
F1(w_f2slash, x / 2.0)
F1(w_one_over_f, 1.0 / x)
F1(w_fsquare, x * x)
F1(w_fcbrt, cbrt(x))

static void w_fsincos(void) {
    fcell x = fpop();
    fpush(sin(x));
    fpush(cos(x));
}
static void w_fatan2(void) {
    fcell x = fpop(), y = fpop();
    fpush(atan2(y, x));
}
static void w_fpow(void) {
    fcell y = fpop(), x = fpop();
    fpush(pow(x, y));
}
static void w_fhypot(void) {
    fcell y = fpop(), x = fpop();
    fpush(hypot(x, y));
}
static void w_fmod(void) {
    fcell y = fpop(), x = fpop();
    fpush(fmod(x, y));
}
static void w_fproximate(void) {
    fcell r3 = fpop(), r2 = fpop(), r1 = fpop();
    bool f;
    if (r3 > 0)
        f = fabs(r1 - r2) < r3;
    else if (r3 == 0)
        f = memcmp(&r1, &r2, sizeof r1) == 0;
    else
        f = fabs(r1 - r2) < fabs(r3) * (fabs(r1) + fabs(r2));
    push(FLAG(f));
}
static void w_fround_to_s(void) { push((cell)llround(fpop())); }
static void w_ffrac(void) {
    fcell x = fpop();
    fpush(x - trunc(x));
}
static void w_fnip(void) {
    fcell a = fpop();
    fpop();
    fpush(a);
}
static void w_ftuck(void) {
    fcell b = fpop(), a = fpop();
    fpush(b);
    fpush(a);
    fpush(b);
}
static void w_f_to_r_dot(void) { /* F.R? not standard: ( r width prec -- ) */
    cell prec = pop(), width = pop();
    char buf[64];
    snprintf(buf, sizeof buf, "%*.*f", (int)width, (int)prec, fpop());
    forth_puts(buf);
}

const cword_t float_words[] = {
    {">FLOAT", w_to_float, 0},
    {"REPRESENT", w_represent, 0},
    {"F.", w_fdot, 0},
    {"FE.", w_fedot, 0},
    {"FS.", w_fsdot, 0},
    {"F.R", w_f_to_r_dot, 0},
    {"PRECISION", w_precision, 0},
    {"SET-PRECISION", w_set_precision, 0},
    {"FCONSTANT", w_fconstant, 0},
    {"FVALUE", w_fvalue, 0},
    {"FVARIABLE", w_fvariable, 0},
    {"FLITERAL", w_fliteral, F_IMMEDIATE | F_COMPILE_ONLY},
    {"F,", w_fcomma, 0},
    {"FALIGN", w_falign, 0},
    {"FALIGNED", w_faligned, 0},
    {"DFALIGN", w_falign, 0},
    {"DFALIGNED", w_faligned, 0},
    {"SFALIGN", w_sfalign, 0},
    {"SFALIGNED", w_sfaligned, 0},
    {"SFLOAT+", w_sfloat_plus, 0},
    {"SFLOATS", w_sfloats, 0},
    {"DFLOAT+", w_dfloat_plus, 0},
    {"DFLOATS", w_dfloats, 0},
    {"DF@", w_dffetch, 0},
    {"DF!", w_dfstore, 0},
    {"F+!", w_fplus_store, 0},
    {"FEXP", w_fexp, 0},
    {"FEXPM1", w_fexpm1, 0},
    {"FLN", w_fln, 0},
    {"FLNP1", w_flnp1, 0},
    {"FLOG", w_flog, 0},
    {"FALOG", w_falog, 0},
    {"FSIN", w_fsin, 0},
    {"FCOS", w_fcos, 0},
    {"FTAN", w_ftan, 0},
    {"FASIN", w_fasin, 0},
    {"FACOS", w_facos, 0},
    {"FATAN", w_fatan, 0},
    {"FSINH", w_fsinh, 0},
    {"FCOSH", w_fcosh, 0},
    {"FTANH", w_ftanh, 0},
    {"FASINH", w_fasinh, 0},
    {"FACOSH", w_facosh, 0},
    {"FATANH", w_fatanh, 0},
    {"FSINCOS", w_fsincos, 0},
    {"FATAN2", w_fatan2, 0},
    {"F**", w_fpow, 0},
    {"FHYPOT", w_fhypot, 0},
    {"FMOD", w_fmod, 0},
    {"F~", w_fproximate, 0},
    {"FROUND>S", w_fround_to_s, 0},
    {"FFRAC", w_ffrac, 0},
    {"F2*", w_f2star, 0},
    {"F2/", w_f2slash, 0},
    {"1/F", w_one_over_f, 0},
    {"FSQUARE", w_fsquare, 0},
    {"FCBRT", w_fcbrt, 0},
    {"FNIP", w_fnip, 0},
    {"FTUCK", w_ftuck, 0},
    {0, 0, 0}};
