/* Ed25519 signature checking, for SSH host keys.  SPDX-License-Identifier: MIT */
#ifndef CF_ED25519_H
#define CF_ED25519_H
#include <stddef.h>
#include <stdint.h>
/* 0 if sig is pk's signature of msg, else -1 */
int ed25519_verify(const uint8_t sig[64], const uint8_t *msg, size_t n, const uint8_t pk[32]);
#endif
