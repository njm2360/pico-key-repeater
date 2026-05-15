#ifndef CONFIG_STORE_H_
#define CONFIG_STORE_H_

#include <stdint.h>
#include <stdbool.h>
#include "hid_protocol.h"

typedef struct {
    uint8_t  keycode;
    uint8_t  enabled;
    uint16_t interval_ms;
    uint16_t press_ms;
    uint16_t watchdog_ms;     // 0 = disabled
    char     label[LABEL_MAX_LEN];
} app_config_t;

void config_store_init(void);
const app_config_t *config_get(void);
void config_set_key(uint8_t keycode);
bool config_set_interval(uint16_t interval_ms);
bool config_set_press(uint16_t press_ms);
void config_set_enabled(bool enabled);
void config_set_label(const char *label);
bool config_set_watchdog(uint16_t watchdog_ms);
void config_load_defaults(void);
bool config_is_dirty(void);
bool config_save(void);

#endif
