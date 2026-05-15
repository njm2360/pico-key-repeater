#include <string.h>
#include <stdbool.h>

#include "pico/stdlib.h"
#include "pico/unique_id.h"
#include "hardware/watchdog.h"
#include "tusb.h"

#include "hid_protocol.h"
#include "config_store.h"
#include "repeater.h"
#include "bootsel_btn.h"
#include "led.h"

#define ITF_GENERIC_INSTANCE 1

#define LED_BLINK_PERIOD_MS 500
#define LED_IDENTIFY_TOGGLE_MS 100

void usb_descriptors_init(void);
const char *usb_serial_string(void);

static volatile bool g_rx_pending;
static volatile uint8_t g_rx_buf[HID_FRAME_SIZE];

static bool g_identify_active;
static uint32_t g_identify_until_ms;
static uint32_t g_identify_next_toggle_ms;
static bool g_identify_led_on;

static bool g_reset_pending;
static uint32_t g_reset_at_ms;

static uint32_t g_last_heartbeat_ms;
static bool g_prev_enabled;

static uint16_t watchdog_remaining_ms(uint32_t now_ms)
{
    const app_config_t *cfg = config_get();
    if (cfg->watchdog_ms == 0 || !cfg->enabled)
        return 0;
    uint32_t elapsed = now_ms - g_last_heartbeat_ms;
    if (elapsed >= cfg->watchdog_ms)
        return 0;
    return (uint16_t)(cfg->watchdog_ms - elapsed);
}

static void heartbeat_reset(void)
{
    g_last_heartbeat_ms = to_ms_since_boot(get_absolute_time());
}

static void watchdog_tick(void)
{
    const app_config_t *cfg = config_get();
    bool en = cfg->enabled != 0;
    if (en && !g_prev_enabled)
        heartbeat_reset();
    g_prev_enabled = en;

    if (!en || cfg->watchdog_ms == 0)
        return;
    uint32_t now = to_ms_since_boot(get_absolute_time());
    if ((now - g_last_heartbeat_ms) >= cfg->watchdog_ms)
    {
        config_set_enabled(false);
        repeater_force_release();
        g_prev_enabled = false;
    }
}

static void identify_tick(void)
{
    if (!g_identify_active)
        return;
    uint32_t now = to_ms_since_boot(get_absolute_time());
    if ((int32_t)(now - g_identify_until_ms) >= 0)
    {
        g_identify_active = false;
        g_identify_led_on = false;
        return;
    }
    if ((int32_t)(now - g_identify_next_toggle_ms) >= 0)
    {
        g_identify_led_on = !g_identify_led_on;
        led_set(g_identify_led_on);
        g_identify_next_toggle_ms = now + LED_IDENTIFY_TOGGLE_MS;
    }
}

static void start_identify(uint8_t seconds)
{
    if (seconds < 1)
        seconds = 1;
    if (seconds > IDENTIFY_MAX_SEC)
        seconds = IDENTIFY_MAX_SEC;
    uint32_t now = to_ms_since_boot(get_absolute_time());
    g_identify_active = true;
    g_identify_until_ms = now + (uint32_t)seconds * 1000;
    g_identify_next_toggle_ms = now;
    g_identify_led_on = false;
}

static void led_tick(void)
{
    if (g_identify_active)
        return;
    const app_config_t *cfg = config_get();
    if (cfg->enabled)
    {
        uint32_t now = to_ms_since_boot(get_absolute_time());
        bool on = ((now / LED_BLINK_PERIOD_MS) & 1u) == 0;
        led_set(on);
    }
    else
    {
        led_set(true);
    }
}

static void fill_status_payload(status_payload_t *out)
{
    const app_config_t *cfg = config_get();
    memset(out, 0, sizeof(*out));
    out->enabled = cfg->enabled;
    out->keycode = cfg->keycode;
    out->interval_ms = cfg->interval_ms;
    out->press_ms = cfg->press_ms;
    out->fw_major = FW_VERSION_MAJOR;
    out->fw_minor = FW_VERSION_MINOR;
    uint32_t now_ms = to_ms_since_boot(get_absolute_time());
    out->config_dirty = config_is_dirty() ? 1 : 0;
    out->watchdog_ms = cfg->watchdog_ms;
    out->watchdog_remain_ms = watchdog_remaining_ms(now_ms);
}

static void fill_devinfo_payload(devinfo_payload_t *out)
{
    memset(out, 0, sizeof(*out));
    pico_unique_board_id_t id;
    pico_get_unique_board_id(&id);
    memcpy(out->unique_id, id.id, sizeof(out->unique_id));
    strncpy(out->serial_hex, usb_serial_string(), sizeof(out->serial_hex) - 1);
    const app_config_t *cfg = config_get();
    memcpy(out->label, cfg->label, sizeof(out->label));
    out->fw_major = FW_VERSION_MAJOR;
    out->fw_minor = FW_VERSION_MINOR;
}

static void build_response(hid_frame_t *resp, const hid_frame_t *req,
                           uint8_t status, const void *payload, uint8_t len)
{
    memset(resp, 0, sizeof(*resp));
    resp->cmd = req->cmd;
    resp->seq = req->seq;
    resp->status = status;
    resp->len = len;
    if (len && payload)
        memcpy(resp->payload, payload, len);
}

static void dispatch(const hid_frame_t *req, hid_frame_t *resp)
{
    switch (req->cmd)
    {
    case CMD_GET_STATUS:
    {
        status_payload_t s;
        fill_status_payload(&s);
        build_response(resp, req, STATUS_OK, &s, sizeof(s));
        break;
    }
    case CMD_GET_DEVINFO:
    {
        devinfo_payload_t d;
        fill_devinfo_payload(&d);
        build_response(resp, req, STATUS_OK, &d, sizeof(d));
        break;
    }
    case CMD_SET_KEY:
    {
        if (req->len < 1)
        {
            build_response(resp, req, STATUS_ERR_BAD_PARAM, NULL, 0);
            break;
        }
        config_set_key(req->payload[0]);
        build_response(resp, req, STATUS_OK, NULL, 0);
        break;
    }
    case CMD_SET_INTERVAL:
    {
        if (req->len < 2)
        {
            build_response(resp, req, STATUS_ERR_BAD_PARAM, NULL, 0);
            break;
        }
        uint16_t v = (uint16_t)req->payload[0] | ((uint16_t)req->payload[1] << 8);
        bool ok = config_set_interval(v);
        build_response(resp, req, ok ? STATUS_OK : STATUS_ERR_BAD_PARAM, NULL, 0);
        break;
    }
    case CMD_SET_PRESS:
    {
        if (req->len < 2)
        {
            build_response(resp, req, STATUS_ERR_BAD_PARAM, NULL, 0);
            break;
        }
        uint16_t v = (uint16_t)req->payload[0] | ((uint16_t)req->payload[1] << 8);
        bool ok = config_set_press(v);
        build_response(resp, req, ok ? STATUS_OK : STATUS_ERR_BAD_PARAM, NULL, 0);
        break;
    }
    case CMD_SET_ENABLED:
    {
        if (req->len < 1)
        {
            build_response(resp, req, STATUS_ERR_BAD_PARAM, NULL, 0);
            break;
        }
        bool en = req->payload[0] != 0;
        config_set_enabled(en);
        if (en)
            heartbeat_reset();
        else
            repeater_force_release();
        build_response(resp, req, STATUS_OK, NULL, 0);
        break;
    }
    case CMD_SET_WATCHDOG:
    {
        if (req->len < 2)
        {
            build_response(resp, req, STATUS_ERR_BAD_PARAM, NULL, 0);
            break;
        }
        uint16_t v = (uint16_t)req->payload[0] | ((uint16_t)req->payload[1] << 8);
        bool ok = config_set_watchdog(v);
        if (ok)
            heartbeat_reset();
        build_response(resp, req, ok ? STATUS_OK : STATUS_ERR_BAD_PARAM, NULL, 0);
        break;
    }
    case CMD_HEARTBEAT:
    {
        heartbeat_reset();
        heartbeat_payload_t hb;
        const app_config_t *cfg = config_get();
        hb.remain_ms = cfg->watchdog_ms; // full timeout on fresh heartbeat
        build_response(resp, req, STATUS_OK, &hb, sizeof(hb));
        break;
    }
    case CMD_SET_LABEL:
    {
        char tmp[LABEL_MAX_LEN];
        memset(tmp, 0, sizeof(tmp));
        uint8_t n = req->len;
        if (n > LABEL_MAX_LEN - 1)
            n = LABEL_MAX_LEN - 1;
        memcpy(tmp, req->payload, n);
        config_set_label(tmp);
        build_response(resp, req, STATUS_OK, NULL, 0);
        break;
    }
    case CMD_SAVE_CONFIG:
    {
        bootsel_btn_inhibit(true);
        bool ok = config_save();
        bootsel_btn_inhibit(false);
        build_response(resp, req, ok ? STATUS_OK : STATUS_ERR_BUSY, NULL, 0);
        break;
    }
    case CMD_LOAD_DEFAULTS:
    {
        config_load_defaults();
        repeater_force_release();
        status_payload_t s;
        fill_status_payload(&s);
        build_response(resp, req, STATUS_OK, &s, sizeof(s));
        break;
    }
    case CMD_IDENTIFY:
    {
        if (req->len < 1)
        {
            build_response(resp, req, STATUS_ERR_BAD_PARAM, NULL, 0);
            break;
        }
        uint8_t sec = req->payload[0];
        if (sec < 1 || sec > IDENTIFY_MAX_SEC)
        {
            build_response(resp, req, STATUS_ERR_BAD_PARAM, NULL, 0);
            break;
        }
        start_identify(sec);
        build_response(resp, req, STATUS_OK, NULL, 0);
        break;
    }
    case CMD_RESET:
    {
        build_response(resp, req, STATUS_OK, NULL, 0);
        g_reset_pending = true;
        g_reset_at_ms = to_ms_since_boot(get_absolute_time()) + 100;
        break;
    }
    default:
        build_response(resp, req, STATUS_ERR_UNKNOWN, NULL, 0);
        break;
    }
}

uint16_t tud_hid_get_report_cb(uint8_t instance, uint8_t report_id,
                               hid_report_type_t report_type,
                               uint8_t *buffer, uint16_t reqlen)
{
    (void)instance;
    (void)report_id;
    (void)report_type;
    (void)buffer;
    (void)reqlen;
    return 0;
}

void tud_hid_set_report_cb(uint8_t instance, uint8_t report_id,
                           hid_report_type_t report_type,
                           uint8_t const *buffer, uint16_t bufsize)
{
    (void)report_id;
    if (instance != ITF_GENERIC_INSTANCE)
        return;
    if (report_type != HID_REPORT_TYPE_OUTPUT && report_type != HID_REPORT_TYPE_INVALID)
        return;
    if (bufsize < HID_FRAME_SIZE)
        return;
    if (g_rx_pending)
        return; // drop if previous still unprocessed
    memcpy((void *)g_rx_buf, buffer, HID_FRAME_SIZE);
    g_rx_pending = true;
}

static void hid_cmd_pump(void)
{
    if (!g_rx_pending)
        return;
    if (!tud_hid_n_ready(ITF_GENERIC_INSTANCE))
        return;

    hid_frame_t req;
    memcpy(&req, (const void *)g_rx_buf, HID_FRAME_SIZE);
    g_rx_pending = false;

    hid_frame_t resp;
    dispatch(&req, &resp);

    tud_hid_n_report(ITF_GENERIC_INSTANCE, 0, &resp, HID_FRAME_SIZE);
}

static void reset_tick(void)
{
    if (!g_reset_pending)
        return;
    uint32_t now = to_ms_since_boot(get_absolute_time());
    if ((int32_t)(now - g_reset_at_ms) >= 0)
    {
        watchdog_reboot(0, 0, 0);
        while (1)
            tight_loop_contents();
    }
}

int main(void)
{
    led_init();
    config_store_init();
    usb_descriptors_init();
    repeater_init();
    bootsel_btn_init();

    tud_init(0);

    while (true)
    {
        tud_task();
        hid_cmd_pump();
        watchdog_tick();
        repeater_tick();
        bootsel_btn_poll();
        identify_tick();
        led_tick();
        reset_tick();
    }
}
