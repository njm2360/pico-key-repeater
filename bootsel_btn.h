#ifndef BOOTSEL_BTN_H_
#define BOOTSEL_BTN_H_

#include <stdbool.h>

void bootsel_btn_init(void);
void bootsel_btn_poll(void);
void bootsel_btn_inhibit(bool inhibit);

#endif
