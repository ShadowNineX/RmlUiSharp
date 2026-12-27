#pragma once
#if defined(_WIN32)
#define SHARP_RENDERER_EXPORT extern "C" __declspec(dllexport)
#else
#define SHARP_RENDERER_EXPORT extern "C" __attribute__((visibility("default")))
#endif
