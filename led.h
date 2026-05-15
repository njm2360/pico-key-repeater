#ifndef LED_H_
#define LED_H_

#include <stdbool.h>

// Onboard LED abstraction.
// - Pico (RP2040): drives PICO_DEFAULT_LED_PIN via GPIO.
// - Pico W / Pico 2 W: drives CYW43_WL_GPIO_LED_PIN via cyw43_arch.
// Returns false from led_init() if hardware bring-up failed (only meaningful
// on cyw43-based boards). led_set() is a no-op when init failed.

bool led_init(void);
void led_set(bool on);

#endif
