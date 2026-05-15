#include "bootsel_btn.h"

#include "pico/stdlib.h"
#include "hardware/gpio.h"
#include "hardware/sync.h"
#include "hardware/structs/ioqspi.h"
#include "hardware/structs/sio.h"

#include "config_store.h"
#include "repeater.h"

#define POLL_INTERVAL_MS    50
#define DEBOUNCE_GAP_MS    200

static uint32_t g_next_poll_ms;
static uint32_t g_last_toggle_ms;
static bool     g_last_state;
static bool     g_inhibited;

static bool __no_inline_not_in_flash_func(read_bootsel)(void) {
    const uint CS_PIN_INDEX = 1;
    uint32_t flags = save_and_disable_interrupts();
    hw_write_masked(&ioqspi_hw->io[CS_PIN_INDEX].ctrl,
                    GPIO_OVERRIDE_LOW << IO_QSPI_GPIO_QSPI_SS_CTRL_OEOVER_LSB,
                    IO_QSPI_GPIO_QSPI_SS_CTRL_OEOVER_BITS);
    for (volatile int i = 0; i < 1000; ++i) { (void)i; }
    bool pressed = !(sio_hw->gpio_hi_in & (1u << CS_PIN_INDEX));
    hw_write_masked(&ioqspi_hw->io[CS_PIN_INDEX].ctrl,
                    GPIO_OVERRIDE_NORMAL << IO_QSPI_GPIO_QSPI_SS_CTRL_OEOVER_LSB,
                    IO_QSPI_GPIO_QSPI_SS_CTRL_OEOVER_BITS);
    restore_interrupts(flags);
    return pressed;
}

void bootsel_btn_init(void) {
    g_next_poll_ms = 0;
    g_last_toggle_ms = 0;
    g_last_state = false;
    g_inhibited = false;
}

void bootsel_btn_inhibit(bool inhibit) {
    g_inhibited = inhibit;
}

void bootsel_btn_poll(void) {
    if (g_inhibited) return;
    uint32_t now = to_ms_since_boot(get_absolute_time());
    if ((int32_t)(now - g_next_poll_ms) < 0) return;
    g_next_poll_ms = now + POLL_INTERVAL_MS;

    bool pressed = read_bootsel();
    bool edge = pressed && !g_last_state;
    g_last_state = pressed;

    if (edge && (now - g_last_toggle_ms) >= DEBOUNCE_GAP_MS) {
        g_last_toggle_ms = now;
        const app_config_t *cfg = config_get();
        bool new_enabled = !cfg->enabled;
        config_set_enabled(new_enabled);
        if (!new_enabled) repeater_force_release();
    }
}
