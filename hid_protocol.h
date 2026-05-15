#ifndef HID_PROTOCOL_H_
#define HID_PROTOCOL_H_

#include <stdint.h>

#define HID_FRAME_SIZE        64
#define HID_FRAME_HEADER_SIZE 4
#define HID_PAYLOAD_SIZE      (HID_FRAME_SIZE - HID_FRAME_HEADER_SIZE)

#define LABEL_MAX_LEN         32

#define FW_VERSION_MAJOR      1
#define FW_VERSION_MINOR      0

#define CMD_GET_STATUS        0x01
#define CMD_GET_DEVINFO       0x02
#define CMD_SET_KEY           0x10
#define CMD_SET_INTERVAL      0x11
#define CMD_SET_PRESS         0x12
#define CMD_SET_ENABLED       0x13
#define CMD_SET_LABEL         0x14
#define CMD_SET_WATCHDOG      0x15
#define CMD_SAVE_CONFIG       0x20
#define CMD_LOAD_DEFAULTS     0x21
#define CMD_IDENTIFY          0x30
#define CMD_RESET             0x31
#define CMD_HEARTBEAT         0x40

#define STATUS_OK             0x00
#define STATUS_ERR_UNKNOWN    0x01
#define STATUS_ERR_BAD_PARAM  0x02
#define STATUS_ERR_BUSY       0x03

#define INTERVAL_MIN_MS       10
#define INTERVAL_MAX_MS       10000
#define PRESS_MIN_MS          1
#define PRESS_MAX_MS          500
#define IDENTIFY_MAX_SEC      10
#define WATCHDOG_MAX_MS       60000

typedef struct __attribute__((packed)) {
    uint8_t cmd;
    uint8_t seq;
    uint8_t status;
    uint8_t len;
    uint8_t payload[HID_PAYLOAD_SIZE];
} hid_frame_t;

typedef struct __attribute__((packed)) {
    uint8_t  enabled;
    uint8_t  keycode;
    uint16_t interval_ms;
    uint16_t press_ms;
    uint8_t  fw_major;
    uint8_t  fw_minor;
    uint8_t  config_dirty;
    uint16_t watchdog_ms;     // 0 = disabled
    uint16_t watchdog_remain_ms; // remaining time until trip (0 if disabled or already tripped)
    uint8_t  reserved[3];
} status_payload_t;

typedef struct __attribute__((packed)) {
    uint16_t remain_ms;       // remaining time until trip after this heartbeat
} heartbeat_payload_t;

typedef struct __attribute__((packed)) {
    uint8_t unique_id[8];
    char    serial_hex[17];
    char    label[LABEL_MAX_LEN];
    uint8_t fw_major;
    uint8_t fw_minor;
    uint8_t reserved[1];
} devinfo_payload_t;

_Static_assert(sizeof(hid_frame_t) == HID_FRAME_SIZE, "frame size");
_Static_assert(sizeof(status_payload_t) <= HID_PAYLOAD_SIZE, "status payload fits");
_Static_assert(sizeof(devinfo_payload_t) <= HID_PAYLOAD_SIZE, "devinfo payload fits");

#endif
