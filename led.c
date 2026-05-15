#include "led.h"

#include "pico/stdlib.h"

#if defined(CYW43_WL_GPIO_LED_PIN)
#include "pico/cyw43_arch.h"
static bool g_cyw43_ready;
#endif

bool led_init(void) {
#if defined(CYW43_WL_GPIO_LED_PIN)
    if (cyw43_arch_init() != 0) {
        g_cyw43_ready = false;
        return false;
    }
    g_cyw43_ready = true;
    cyw43_arch_gpio_put(CYW43_WL_GPIO_LED_PIN, 0);
    return true;
#elif defined(PICO_DEFAULT_LED_PIN)
    gpio_init(PICO_DEFAULT_LED_PIN);
    gpio_set_dir(PICO_DEFAULT_LED_PIN, GPIO_OUT);
    gpio_put(PICO_DEFAULT_LED_PIN, 0);
    return true;
#else
    return false;
#endif
}

void led_set(bool on) {
#if defined(CYW43_WL_GPIO_LED_PIN)
    if (!g_cyw43_ready) return;
    cyw43_arch_gpio_put(CYW43_WL_GPIO_LED_PIN, on ? 1 : 0);
#elif defined(PICO_DEFAULT_LED_PIN)
    gpio_put(PICO_DEFAULT_LED_PIN, on ? 1 : 0);
#else
    (void)on;
#endif
}
