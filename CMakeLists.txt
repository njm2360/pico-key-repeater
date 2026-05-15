# Generated Cmake Pico project file

cmake_minimum_required(VERSION 3.13)

set(CMAKE_C_STANDARD 11)
set(CMAKE_CXX_STANDARD 17)
set(CMAKE_EXPORT_COMPILE_COMMANDS ON)

# Initialise pico_sdk from installed location
# (note this can come from environment, CMake cache etc)

# == DO NOT EDIT THE FOLLOWING LINES for the Raspberry Pi Pico VS Code Extension to work ==
if(WIN32)
    set(USERHOME $ENV{USERPROFILE})
else()
    set(USERHOME $ENV{HOME})
endif()
set(sdkVersion 2.2.0)
set(toolchainVersion 14_2_Rel1)
set(picotoolVersion 2.2.0-a4)
set(picoVscode ${USERHOME}/.pico-sdk/cmake/pico-vscode.cmake)
if (EXISTS ${picoVscode})
    include(${picoVscode})
endif()
# ====================================================================================
set(PICO_BOARD pico CACHE STRING "Board type")

# Pull in Raspberry Pi Pico SDK (must be before project)
include(pico_sdk_import.cmake)

project(main C CXX ASM)

# Initialise the Raspberry Pi Pico SDK
pico_sdk_init()

add_executable(main
        main.c
        usb_descriptors.c
        repeater.c
        config_store.c
        bootsel_btn.c
        led.c
)

pico_set_program_name(main "pico-key-repeater")
pico_set_program_version(main "1.0")

# USB stdio is intentionally disabled (we provide our own USB HID stack)
pico_enable_stdio_uart(main 0)
pico_enable_stdio_usb(main 0)

target_link_libraries(main
        pico_stdlib
        pico_unique_id
        tinyusb_device
        tinyusb_board
        hardware_flash
        hardware_sync
        hardware_watchdog
)

# Pico W / Pico 2 W: link cyw43_arch so the onboard LED (on the wireless chip) is reachable.
if(PICO_CYW43_SUPPORTED)
        target_link_libraries(main pico_cyw43_arch_none)
endif()

target_include_directories(main PRIVATE
        ${CMAKE_CURRENT_LIST_DIR}
)

pico_add_extra_outputs(main)

# Copy the resulting .uf2 into ${CMAKE_SOURCE_DIR}/dist/ after each build.
# The filename includes the board so Pico / Pico W builds don't overwrite each other.
set(DIST_DIR ${CMAKE_SOURCE_DIR}/dist)
add_custom_command(TARGET main POST_BUILD
        COMMAND ${CMAKE_COMMAND} -E make_directory ${DIST_DIR}
        COMMAND ${CMAKE_COMMAND} -E copy_if_different
                $<TARGET_FILE_DIR:main>/main.uf2
                ${DIST_DIR}/pico-key-repeater-${PICO_BOARD}.uf2
        COMMENT "Copying UF2 -> ${DIST_DIR}/pico-key-repeater-${PICO_BOARD}.uf2"
        VERBATIM
)

