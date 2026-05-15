#include <stdio.h>
#include <string.h>
#include "tusb.h"
#include "pico/unique_id.h"

#define USB_VID  0xCAFE
#define USB_PID  0x4001
#define USB_BCD  0x0200

enum {
    ITF_NUM_KEYBOARD = 0,
    ITF_NUM_GENERIC,
    ITF_NUM_TOTAL
};

#define EPNUM_KEYBOARD_IN   0x81
#define EPNUM_GENERIC_OUT   0x02
#define EPNUM_GENERIC_IN    0x82

#define HID_KBD_REPORT_LEN     8
#define HID_GENERIC_REPORT_LEN 64

uint8_t const desc_hid_kbd_report[] = {
    TUD_HID_REPORT_DESC_KEYBOARD()
};

uint8_t const desc_hid_generic_report[] = {
    TUD_HID_REPORT_DESC_GENERIC_INOUT(HID_GENERIC_REPORT_LEN)
};

tusb_desc_device_t const desc_device = {
    .bLength            = sizeof(tusb_desc_device_t),
    .bDescriptorType    = TUSB_DESC_DEVICE,
    .bcdUSB             = USB_BCD,
    .bDeviceClass       = 0x00,
    .bDeviceSubClass    = 0x00,
    .bDeviceProtocol    = 0x00,
    .bMaxPacketSize0    = CFG_TUD_ENDPOINT0_SIZE,
    .idVendor           = USB_VID,
    .idProduct          = USB_PID,
    .bcdDevice          = 0x0100,
    .iManufacturer      = 0x01,
    .iProduct           = 0x02,
    .iSerialNumber      = 0x03,
    .bNumConfigurations = 0x01
};

uint8_t const * tud_descriptor_device_cb(void) {
    return (uint8_t const *) &desc_device;
}

#define CONFIG_TOTAL_LEN  (TUD_CONFIG_DESC_LEN + TUD_HID_DESC_LEN + TUD_HID_INOUT_DESC_LEN)

uint8_t const desc_configuration[] = {
    TUD_CONFIG_DESCRIPTOR(1, ITF_NUM_TOTAL, 0, CONFIG_TOTAL_LEN, 0x00, 100),

    TUD_HID_DESCRIPTOR(ITF_NUM_KEYBOARD, 4, HID_ITF_PROTOCOL_KEYBOARD,
                       sizeof(desc_hid_kbd_report), EPNUM_KEYBOARD_IN,
                       HID_KBD_REPORT_LEN, 1),

    TUD_HID_INOUT_DESCRIPTOR(ITF_NUM_GENERIC, 5, HID_ITF_PROTOCOL_NONE,
                             sizeof(desc_hid_generic_report),
                             EPNUM_GENERIC_OUT, EPNUM_GENERIC_IN,
                             HID_GENERIC_REPORT_LEN, 1)
};

uint8_t const * tud_descriptor_configuration_cb(uint8_t index) {
    (void) index;
    return desc_configuration;
}

uint8_t const * tud_hid_descriptor_report_cb(uint8_t instance) {
    if (instance == ITF_NUM_KEYBOARD) return desc_hid_kbd_report;
    return desc_hid_generic_report;
}

static char serial_str[2 * PICO_UNIQUE_BOARD_ID_SIZE_BYTES + 1];

static char const *string_desc_arr[] = {
    (const char[]){0x09, 0x04},   // 0: Lang ID = English (US)
    "njm2360",                    // 1: Manufacturer
    "Pico Key Repeater",          // 2: Product
    serial_str,                   // 3: Serial (filled at init)
    "Keyboard",                   // 4: Keyboard interface
    "Control"                     // 5: Generic control interface
};

static uint16_t _desc_str[33];

void usb_descriptors_init(void) {
    pico_unique_board_id_t id;
    pico_get_unique_board_id(&id);
    for (int i = 0; i < PICO_UNIQUE_BOARD_ID_SIZE_BYTES; i++) {
        snprintf(&serial_str[i * 2], 3, "%02X", id.id[i]);
    }
    serial_str[2 * PICO_UNIQUE_BOARD_ID_SIZE_BYTES] = '\0';
}

const char *usb_serial_string(void) {
    return serial_str;
}

uint16_t const * tud_descriptor_string_cb(uint8_t index, uint16_t langid) {
    (void) langid;
    uint8_t chr_count;

    if (index == 0) {
        memcpy(&_desc_str[1], string_desc_arr[0], 2);
        chr_count = 1;
    } else {
        if (index >= sizeof(string_desc_arr) / sizeof(string_desc_arr[0])) return NULL;
        const char *str = string_desc_arr[index];
        chr_count = (uint8_t) strlen(str);
        if (chr_count > 31) chr_count = 31;
        for (uint8_t i = 0; i < chr_count; i++) {
            _desc_str[1 + i] = str[i];
        }
    }

    _desc_str[0] = (uint16_t)((TUSB_DESC_STRING << 8) | (2 * chr_count + 2));
    return _desc_str;
}
