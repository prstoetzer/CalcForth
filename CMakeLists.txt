# CalcForth firmware for the ClockworkPi PicoCalc.
#
#   cmake -B build/pico   -DPICO_BOARD=pico   && cmake --build build/pico
#   cmake -B build/pico2  -DPICO_BOARD=pico2  && cmake --build build/pico2
#   cmake -B build/pico2w -DPICO_BOARD=pico2_w && cmake --build build/pico2w   (Wi-Fi)
#
# (or just run ./build.sh)

cmake_minimum_required(VERSION 3.13)

if (NOT PICO_BOARD)
    set(PICO_BOARD pico)
endif()

include(pico_sdk_import.cmake)

# Pico W / Pico 2 W builds use mbedTLS with our configuration (src/net)
set(PICO_MBEDTLS_CONFIG_FILE cf_mbedtls_config.h)

project(calcforth C CXX ASM)
set(CMAKE_C_STANDARD 11)

pico_sdk_init()

find_package(Python3 REQUIRED COMPONENTS Interpreter)

# FatFs ships with TinyUSB inside the Pico SDK
set(FATFS_SRC ${PICO_SDK_PATH}/lib/tinyusb/lib/fatfs/source)
if (NOT EXISTS ${FATFS_SRC}/ff.c)
    message(FATAL_ERROR "FatFs not found in ${FATFS_SRC} (run: git submodule update --init lib/tinyusb in the SDK)")
endif()

# Forth source compiled into the firmware
set(CORE_FS ${CMAKE_CURRENT_LIST_DIR}/src/forth/core.fs)
add_custom_command(
    OUTPUT ${CMAKE_CURRENT_BINARY_DIR}/core_fs.c
    COMMAND ${Python3_EXECUTABLE} -I ${CMAKE_CURRENT_LIST_DIR}/tools/fs2c.py ${CMAKE_CURRENT_BINARY_DIR}/core_fs.c ${CORE_FS}
    DEPENDS ${CORE_FS} ${CMAKE_CURRENT_LIST_DIR}/tools/fs2c.py)

file(GLOB CORE_SOURCES ${CMAKE_CURRENT_LIST_DIR}/src/core/*.c)
file(GLOB PICO_SOURCES ${CMAKE_CURRENT_LIST_DIR}/src/pico/*.c)

# copy FatFs next to our ffconf.h so ff.c sees our configuration
set(FATFS_DIR ${CMAKE_CURRENT_BINARY_DIR}/fatfs)
foreach(f ff.c ff.h diskio.h ffunicode.c)
    configure_file(${FATFS_SRC}/${f} ${FATFS_DIR}/${f} COPYONLY)
endforeach()
configure_file(${CMAKE_CURRENT_LIST_DIR}/src/pico/ffconf.h ${FATFS_DIR}/ffconf.h COPYONLY)

add_executable(calcforth
    ${CORE_SOURCES}
    ${PICO_SOURCES}
    ${CMAKE_CURRENT_BINARY_DIR}/core_fs.c
    ${FATFS_DIR}/ff.c
    ${FATFS_DIR}/ffunicode.c)

pico_generate_pio_header(calcforth ${CMAKE_CURRENT_LIST_DIR}/src/pico/psram.pio)
pico_generate_pio_header(calcforth ${CMAKE_CURRENT_LIST_DIR}/src/pico/hw_uart.pio)

target_include_directories(calcforth PRIVATE
    ${FATFS_DIR}
    ${CMAKE_CURRENT_LIST_DIR}/src/pico
    ${CMAKE_CURRENT_LIST_DIR}/src/core)

# boards with the CYW43 radio get the network (Wi-Fi, TCP/IP, TLS)
if (PICO_CYW43_SUPPORTED)
    set(CALCFORTH_NET 1)
endif()

if (PICO_PLATFORM MATCHES "rp2350")
    # MP3 needs the RP2350's floating-point unit
    target_compile_definitions(calcforth PRIVATE CALCFORTH_MP3=1)
    if (CALCFORTH_NET)
        # lwIP, mbedTLS and the radio driver need about 130 KB of RAM
        set(DICT_KB 192)
        set(HEAP_KB 64)
        set(OUTNAME calcforth-pico2w)
    else()
        set(DICT_KB 256)
        set(HEAP_KB 128)
        set(OUTNAME calcforth-pico2)
    endif()
    # keep the top 16 KB of RAM free below the scratch banks, so the C
    # stack can grow to 24 KB (TLS handshakes are deep)
    target_link_options(calcforth PRIVATE "LINKER:--defsym=HEAP_LIMIT=0x2007C000")
else()
    if (CALCFORTH_NET)
        # Pico W: experimental, RAM is tight for TLS
        set(DICT_KB 64)
        set(HEAP_KB 16)
        set(OUTNAME calcforth-picow)
        target_link_options(calcforth PRIVATE "LINKER:--defsym=HEAP_LIMIT=0x2003C000")
    else()
        set(DICT_KB 112)
        set(HEAP_KB 48)
        set(OUTNAME calcforth-pico)
    endif()
endif()

if (CALCFORTH_NET)
    file(GLOB NET_SOURCES ${CMAKE_CURRENT_LIST_DIR}/src/net/*.c)
    target_sources(calcforth PRIVATE ${NET_SOURCES})
    target_include_directories(calcforth PRIVATE ${CMAKE_CURRENT_LIST_DIR}/src/net)
    # CYW43_PIO_CLOCK_DIV_DYNAMIC: the radio's bus clock follows OPTION CPU-SPEED
    target_compile_definitions(calcforth PRIVATE CALCFORTH_NET=1 CYW43_HOST_NAME=\"picocalc\" CYW43_PIO_CLOCK_DIV_DYNAMIC=1)
    target_link_libraries(calcforth pico_cyw43_arch_lwip_poll pico_lwip_mbedtls pico_mbedtls)
    # Bluetooth on the Pico 2 W (the Pico W has too little RAM for it):
    # BTstack's Classic and LE parts, the CYW43439's HCI transport (which
    # turns on CYW43_ENABLE_BLUETOOTH and the combined firmware), and SBC
    # for headphones.  bt.c starts BTstack itself, keeping pairings beside
    # OPTION's sector, so pico_btstack_cyw43 is not linked.
    if (PICO_PLATFORM MATCHES "rp2350" AND TARGET pico_btstack_base)
        target_compile_definitions(calcforth PRIVATE CALCFORTH_BT=1)
        target_include_directories(calcforth PRIVATE ${CMAKE_CURRENT_LIST_DIR}/src/net/bt)
        target_link_libraries(calcforth
            pico_btstack_ble
            pico_btstack_classic
            pico_btstack_hci_transport_cyw43
            pico_btstack_run_loop_async_context
            pico_btstack_sbc_encoder)
        pico_btstack_make_gatt_header(calcforth PRIVATE ${CMAKE_CURRENT_LIST_DIR}/src/net/bt/cf_gatt.gatt
            ${PICO_BTSTACK_PATH}/src/ble/gatt-service)
    endif()
endif()

target_compile_definitions(calcforth PRIVATE
    FORTH_DICT_SIZE=${DICT_KB}*1024
    FORTH_HEAP_SIZE=${HEAP_KB}*1024
    PICO_STACK_SIZE=0x1000
    PICO_FLASH_ASSUME_CORE1_SAFE=1
    PICO_STDIO_USB_CONNECTION_WITHOUT_DTR=0
    PICO_STDIO_DEFAULT_CRLF=0
    PICO_STDIO_USB_STDOUT_TIMEOUT_US=20000)

# -fwrapv: signed arithmetic wraps, as Forth's does (and a damaged picture's sums may)
target_compile_options(calcforth PRIVATE -O2 -Wall -Wno-unused-parameter -Wno-sign-compare -fwrapv)
if (CALCFORTH_STACK_USAGE) # -DCALCFORTH_STACK_USAGE=1 writes .su files for checking stack depth
    target_compile_options(calcforth PRIVATE -fstack-usage)
endif()

target_link_libraries(calcforth
    pico_stdlib
    pico_bootrom
    hardware_spi
    hardware_i2c
    hardware_dma
    pico_multicore
    hardware_pwm
    hardware_pio
    hardware_adc
    hardware_watchdog
    hardware_clocks
    hardware_flash
    hardware_vreg
    pico_flash
    pico_unique_id
    pico_rand
    hardware_sync)

pico_enable_stdio_usb(calcforth 1)
pico_enable_stdio_uart(calcforth 0)
# The USB port: the serial console, and on request the SD card as a USB drive
# (src/pico/usb_drive.c, src/pico/tusb_config.h). TinyUSB is CalcForth's own,
# so pico_stdio_usb is told to start it and run it in the background still,
# and the picotool reset interface is kept as the SDK's descriptors have it.
target_link_libraries(calcforth tinyusb_device)
target_compile_definitions(calcforth PRIVATE
    PICO_STDIO_USB_USE_DEFAULT_DESCRIPTORS=0
    PICO_STDIO_USB_ENABLE_IRQ_BACKGROUND_TASK=1
    PICO_STDIO_USB_ENABLE_TINYUSB_INIT=1
    PICO_ENABLE_USB_RESET_VIA_VENDOR_INTERFACE=1
    PICO_ENABLE_USB_RESET_VIA_BAUD_RATE=1
    PICO_USB_RESET_SUPPORT_MS_OS_20_DESCRIPTOR=1
    PICO_USB_RESET_MS_OS_20_DESCRIPTOR_ITF=2)
# newlib's printf: correctly rounded %e / %f for REPRESENT and F.
pico_set_printf_implementation(calcforth compiler)
pico_set_program_name(calcforth "CalcForth")
pico_set_program_description(calcforth "Forth-2012 system for the ClockworkPi PicoCalc")
pico_set_program_version(calcforth "1.3.0")
set_target_properties(calcforth PROPERTIES OUTPUT_NAME ${OUTNAME})
pico_add_extra_outputs(calcforth)
