#ifndef REPEATER_H_
#define REPEATER_H_

#include <stdint.h>
#include <stdbool.h>

#define ITF_KEYBOARD_INSTANCE 0

void repeater_init(void);
void repeater_tick(void);
void repeater_force_release(void);

#endif
