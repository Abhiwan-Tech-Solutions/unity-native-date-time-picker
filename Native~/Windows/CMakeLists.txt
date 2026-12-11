cmake_minimum_required(VERSION 3.20)
cmake_policy(SET CMP0091 NEW)
project(NDTP CXX)

set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded")   # static CRT: no VC++ redistributable needed
add_library(NDTP SHARED ndtp_win.cpp)
target_compile_features(NDTP PRIVATE cxx_std_17)
target_compile_definitions(NDTP PRIVATE UNICODE _UNICODE WIN32_LEAN_AND_MEAN NOMINMAX _WIN32_WINNT=0x0A00)
target_link_libraries(NDTP PRIVATE user32 gdi32 comctl32)
if(MSVC)
  target_compile_options(NDTP PRIVATE /W4 /utf-8)
endif()
