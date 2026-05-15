#include "repeater.h"

#include <string.h>
#include "pico/stdlib.h"
#include "tusb.h"
#include "config_store.h"

enum { STATE_IDLE, STATE_DOWN, STATE_UP };

static struct {
    uint8_t  state;
    uint64_t cycle_start_us;
    bool     was_enabled;
} g_rep;

void repeater_init(void) {
    memset(&g_rep, 0, sizeof(g_rep));
    g_rep.state = STATE_IDLE;
}

static bool send_key(uint8_t keycode) {
    if (!tud_hid_n_ready(ITF_KEYBOARD_INSTANCE)) return false;
    uint8_t keys[6] = {0};
    if (keycode != 0) keys[0] = keycode;
    return tud_hid_n_keyboard_report(ITF_KEYBOARD_INSTANCE, 0, 0, keys);
}

void repeater_force_release(void) {
    send_key(0);
    g_rep.state = STATE_IDLE;
    g_rep.cycle_start_us = 0;
}

void repeater_tick(void) {
    if (!tud_mounted()) {
        g_rep.was_enabled = false;
        return;
    }
    const app_config_t *cfg = config_get();
    bool en = cfg->enabled != 0;

    if (!en) {
        if (g_rep.was_enabled) repeater_force_release();
        g_rep.was_enabled = false;
        return;
    }
    g_rep.was_enabled = true;

    uint64_t now = time_us_64();
    uint64_t elapsed_us = now - g_rep.cycle_start_us;

    switch (g_rep.state) {
      case STATE_IDLE:
        if (send_key(cfg->keycode)) {
            g_rep.cycle_start_us = now;
            g_rep.state = STATE_DOWN;
        }
        break;
      case STATE_DOWN:
        if (elapsed_us >= (uint64_t)cfg->press_ms * 1000) {
            if (send_key(0)) {
                g_rep.state = STATE_UP;
            }
        }
        break;
      case STATE_UP:
        if (elapsed_us >= (uint64_t)cfg->interval_ms * 1000) {
            g_rep.state = STATE_IDLE;
        }
        break;
    }
}
