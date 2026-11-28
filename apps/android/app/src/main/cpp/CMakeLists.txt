cmake_minimum_required(VERSION 3.22.1)
project(relay_jni C)

# relay-core is built by Gradle (buildRustCore) as a static library per ABI.
set(CORE_LIB "${RELAY_CORE_LIBS}/${ANDROID_ABI}/librelay_core.a")
if(NOT EXISTS "${CORE_LIB}")
    message(FATAL_ERROR "relay-core for ${ANDROID_ABI} not found at ${CORE_LIB}. Run the buildRustCore task.")
endif()

add_library(relay_core STATIC IMPORTED)
set_target_properties(relay_core PROPERTIES IMPORTED_LOCATION "${CORE_LIB}")

add_library(relay_jni SHARED relay_jni.c)
# Rust's std needs these from Bionic.
target_link_libraries(relay_jni relay_core log dl m)
# 16 KB page alignment (required for new apps on Android 15+ devices).
target_link_options(relay_jni PRIVATE "-Wl,-z,max-page-size=16384")
