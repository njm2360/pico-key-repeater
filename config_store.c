#include "config_store.h"

#include <string.h>
#include "pico/stdlib.h"
#include "hardware/flash.h"
#include "hardware/sync.h"

#define PERSIST_MAGIC    0x32524B50u  // 'PKR2' little-endian (bumped for watchdog field)
#define PERSIST_VERSION  2

#define FLASH_TARGET_OFFSET  (PICO_FLASH_SIZE_BYTES - FLASH_SECTOR_SIZE)

typedef struct __attribute__((packed)) {
    uint32_t magic;
    uint16_t version;
    uint8_t  keycode;
    uint8_t  enabled;
    uint16_t interval_ms;
    uint16_t press_ms;
    uint16_t watchdog_ms;
    char     label[LABEL_MAX_LEN];
    uint8_t  reserved[14];
    uint32_t crc32;
} persist_t;

_Static_assert(sizeof(persist_t) <= FLASH_PAGE_SIZE, "persist fits in a flash page");

static app_config_t g_cfg;
static bool g_dirty;

static uint32_t crc32_calc(const void *data, size_t len) {
    const uint8_t *p = (const uint8_t *)data;
    uint32_t crc = 0xFFFFFFFFu;
    for (size_t i = 0; i < len; i++) {
        crc ^= p[i];
        for (int b = 0; b < 8; b++) {
            uint32_t mask = -(int32_t)(crc & 1);
            crc = (crc >> 1) ^ (0xEDB88320u & mask);
        }
    }
    return ~crc;
}

static void apply_defaults(void) {
    g_cfg.keycode     = 0x29;   // Escape
    g_cfg.enabled     = 0;
    g_cfg.interval_ms = 100;
    g_cfg.press_ms    = 20;
    g_cfg.watchdog_ms = 5000;   // 5 sec
    memset(g_cfg.label, 0, sizeof(g_cfg.label));
}

static bool load_from_flash(void) {
    const persist_t *p = (const persist_t *)(XIP_BASE + FLASH_TARGET_OFFSET);
    if (p->magic != PERSIST_MAGIC) return false;
    if (p->version != PERSIST_VERSION) return false;

    persist_t copy = *p;
    uint32_t saved_crc = copy.crc32;
    copy.crc32 = 0;
    if (crc32_calc(&copy, sizeof(copy)) != saved_crc) return false;

    g_cfg.keycode     = p->keycode;
    g_cfg.enabled     = 0;  // runtime state; always start stopped
    g_cfg.interval_ms = p->interval_ms;
    g_cfg.press_ms    = p->press_ms;
    g_cfg.watchdog_ms = p->watchdog_ms;
    memcpy(g_cfg.label, p->label, sizeof(g_cfg.label));
    g_cfg.label[LABEL_MAX_LEN - 1] = '\0';

    if (g_cfg.interval_ms < INTERVAL_MIN_MS || g_cfg.interval_ms > INTERVAL_MAX_MS) return false;
    if (g_cfg.press_ms < PRESS_MIN_MS || g_cfg.press_ms > PRESS_MAX_MS) return false;
    if (g_cfg.press_ms >= g_cfg.interval_ms) return false;
    if (g_cfg.watchdog_ms > WATCHDOG_MAX_MS) return false;
    return true;
}

void config_store_init(void) {
    if (!load_from_flash()) apply_defaults();
    g_dirty = false;
}

const app_config_t *config_get(void) {
    return &g_cfg;
}

void config_set_key(uint8_t keycode) {
    if (g_cfg.keycode != keycode) {
        g_cfg.keycode = keycode;
        g_dirty = true;
    }
}

bool config_set_interval(uint16_t interval_ms) {
    if (interval_ms < INTERVAL_MIN_MS || interval_ms > INTERVAL_MAX_MS) return false;
    if (interval_ms <= g_cfg.press_ms) return false;
    if (g_cfg.interval_ms != interval_ms) {
        g_cfg.interval_ms = interval_ms;
        g_dirty = true;
    }
    return true;
}

bool config_set_press(uint16_t press_ms) {
    if (press_ms < PRESS_MIN_MS || press_ms > PRESS_MAX_MS) return false;
    if (press_ms >= g_cfg.interval_ms) return false;
    if (g_cfg.press_ms != press_ms) {
        g_cfg.press_ms = press_ms;
        g_dirty = true;
    }
    return true;
}

void config_set_enabled(bool enabled) {
    g_cfg.enabled = enabled ? 1 : 0;
}

bool config_set_watchdog(uint16_t watchdog_ms) {
    if (watchdog_ms > WATCHDOG_MAX_MS) return false;
    if (g_cfg.watchdog_ms != watchdog_ms) {
        g_cfg.watchdog_ms = watchdog_ms;
        g_dirty = true;
    }
    return true;
}

void config_set_label(const char *label) {
    char buf[LABEL_MAX_LEN];
    memset(buf, 0, sizeof(buf));
    strncpy(buf, label, LABEL_MAX_LEN - 1);
    if (memcmp(g_cfg.label, buf, LABEL_MAX_LEN) != 0) {
        memcpy(g_cfg.label, buf, LABEL_MAX_LEN);
        g_dirty = true;
    }
}

void config_load_defaults(void) {
    apply_defaults();
    g_dirty = true;
}

bool config_is_dirty(void) {
    return g_dirty;
}

bool config_save(void) {
    persist_t rec;
    memset(&rec, 0, sizeof(rec));
    rec.magic       = PERSIST_MAGIC;
    rec.version     = PERSIST_VERSION;
    rec.keycode     = g_cfg.keycode;
    rec.enabled     = 0;  // runtime state; always persist as stopped
    rec.interval_ms = g_cfg.interval_ms;
    rec.press_ms    = g_cfg.press_ms;
    rec.watchdog_ms = g_cfg.watchdog_ms;
    memcpy(rec.label, g_cfg.label, sizeof(rec.label));
    rec.crc32       = 0;
    rec.crc32       = crc32_calc(&rec, sizeof(rec));

    static uint8_t page_buf[FLASH_PAGE_SIZE];
    memset(page_buf, 0xFF, sizeof(page_buf));
    memcpy(page_buf, &rec, sizeof(rec));

    uint32_t ints = save_and_disable_interrupts();
    flash_range_erase(FLASH_TARGET_OFFSET, FLASH_SECTOR_SIZE);
    flash_range_program(FLASH_TARGET_OFFSET, page_buf, FLASH_PAGE_SIZE);
    restore_interrupts(ints);

    g_dirty = false;
    return true;
}
