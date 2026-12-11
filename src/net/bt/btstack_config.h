/*
 * BTstack's settings for CalcForth on the Pico 2 W (bt.c): Classic
 * (SPP, HID host, A2DP source) and Low Energy (central and peripheral,
 * GATT client, the Nordic UART service), memory from malloc so that
 * Bluetooth costs RAM only while it is on, and the limits the CYW43439's
 * shared bus needs.
 *
 * SPDX-License-Identifier: MIT
 */
#ifndef CALCFORTH_BTSTACK_CONFIG_H
#define CALCFORTH_BTSTACK_CONFIG_H

/* ENABLE_BLE and ENABLE_CLASSIC come from the pico_btstack_ble and
 * pico_btstack_classic libraries */
#define ENABLE_LE_PERIPHERAL
#define ENABLE_LE_CENTRAL
#define ENABLE_LE_SECURE_CONNECTIONS
#define ENABLE_MICRO_ECC_FOR_LE_SECURE_CONNECTIONS
#define ENABLE_SOFTWARE_AES128
#define ENABLE_LE_DATA_LENGTH_EXTENSION
#define ENABLE_GATT_CLIENT_PAIRING

/* memory: allocated while Bluetooth is on, freed when it goes off */
#define HAVE_MALLOC
#define HAVE_ASSERT
#define ENABLE_PRINTF_HEXDUMP /* the SDK builds BTstack's stdout HCI dump, which needs it */

/* buffers, and the CYW43439's shared bus: a 4-byte header before each
 * outgoing packet, chunks a multiple of 4, few packets in flight, and the
 * controller held back by flow control so the bus is never overrun */
#define HCI_OUTGOING_PRE_BUFFER_SIZE 4
#define HCI_ACL_PAYLOAD_SIZE (1021 + 4)
#define HCI_ACL_CHUNK_SIZE_ALIGNMENT 4
#define MAX_NR_CONTROLLER_ACL_BUFFERS 3
#define MAX_NR_CONTROLLER_SCO_PACKETS 3
#define ENABLE_HCI_CONTROLLER_TO_HOST_FLOW_CONTROL
#define HCI_HOST_ACL_PACKET_LEN (1021 + 4)
#define HCI_HOST_ACL_PACKET_NUM 3
#define HCI_HOST_SCO_PACKET_LEN 120
#define HCI_HOST_SCO_PACKET_NUM 3
#define HCI_RESET_RESEND_TIMEOUT_MS 1000

/* pairings kept in flash (bt.c's two sectors below OPTION's) */
#define NVM_NUM_DEVICE_DB_ENTRIES 16
#define NVM_NUM_LINK_KEYS 16

#define MAX_ATT_DB_SIZE 512
#endif
