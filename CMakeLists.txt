cmake_minimum_required(VERSION 3.20)
project(wvin LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
# Static CRT: the protected audio process cannot load extra runtime DLLs.
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

add_library(wvindsp STATIC native/dsp/config.cpp native/dsp/fft.cpp native/dsp/engine.cpp)
if(MSVC)
  target_compile_options(wvindsp PUBLIC /W4 /utf-8 /EHsc)
  target_compile_definitions(wvindsp PUBLIC NOMINMAX UNICODE _UNICODE)
else()
  target_compile_options(wvindsp PUBLIC -Wall -Wextra)
endif()

enable_testing()
add_executable(dsp_tests native/tests/dsp_tests.cpp)
target_link_libraries(dsp_tests PRIVATE wvindsp)
add_test(NAME dsp COMMAND dsp_tests ${CMAKE_SOURCE_DIR}/tests/config-v1.bin)

if(WIN32)
  add_library(wvinapo MODULE native/apo/apo.cpp native/apo/config_watcher.cpp native/apo/wvinapo.def)
  target_link_libraries(wvinapo PRIVATE wvindsp ole32)
  # An embedded manifest is not allowed in the protected audio process.
  target_link_options(wvinapo PRIVATE /MANIFEST:NO)

  add_executable(apo_host native/tests/apo_host.cpp)
  target_link_libraries(apo_host PRIVATE wvindsp ole32)
  add_test(NAME apo COMMAND apo_host $<TARGET_FILE:wvinapo>)
endif()
