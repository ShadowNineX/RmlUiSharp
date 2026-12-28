#pragma once
#include <array>

struct SdlGpuGradient {
    static constexpr int MaxStops = 16;
    using Row = std::array<float, 4>;
    Row control{};
    Row axis{};
    std::array<Row, MaxStops / 4> positions{};
    std::array<Row, MaxStops> colors{};
};

static_assert(sizeof(SdlGpuGradient) == 22 * 4 * sizeof(float), "The gradient shader requires 22 packed float4 rows.");
