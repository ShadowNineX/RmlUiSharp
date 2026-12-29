#pragma once

#include "rust/cxx.h"
#include <RmlUi/Core/ConvolutionFilter.h>
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <limits>
#include <stdexcept>

namespace sharp {

inline int convolution_pixel_size(int32_t format) {
    if (format == int(Rml::ColorFormat::RGBA8)) return 4;
    if (format == int(Rml::ColorFormat::A8)) return 1;
    throw std::invalid_argument("Unsupported convolution pixel format.");
}

inline bool convolution_offset_fits(int32_t extent, int32_t offset, int32_t radius) {
    const int64_t first = -int64_t(offset);
    const int64_t last = int64_t(extent) - 1 - offset;
    // RmlUi subtracts the offset, subtracts the radius, and adds a kernel index in that order.
    return first - radius >= (std::numeric_limits<int>::min)() &&
        last + radius <= (std::numeric_limits<int>::max)();
}

inline void run_convolution_filter(rust::Slice<const float> kernel, int32_t radius_x, int32_t radius_y, int32_t operation,
    rust::Slice<const uint8_t> source, int32_t source_width, int32_t source_height, int32_t source_format,
    rust::Slice<uint8_t> destination, int32_t destination_width, int32_t destination_height, int32_t destination_stride,
    int32_t destination_format, int32_t offset_x, int32_t offset_y) {
    const auto limit = (std::numeric_limits<int>::max)();
    const int64_t kernel_width = int64_t(radius_x) * 2 + 1;
    const int64_t kernel_height = int64_t(radius_y) * 2 + 1;
    if (radius_x < 0 || radius_y < 0 || kernel_width > limit || kernel_height > limit ||
        kernel_width * kernel_height > limit || size_t(kernel_width * kernel_height) != kernel.size())
        throw std::invalid_argument("Convolution kernel dimensions do not match its values.");
    if (operation != int(Rml::FilterOperation::Sum) && operation != int(Rml::FilterOperation::Dilation))
        throw std::invalid_argument("Invalid convolution operation.");
    if (source_width < 0 || source_height < 0 || destination_width < 0 || destination_height < 0 || destination_stride < 0)
        throw std::invalid_argument("Invalid convolution image dimensions or stride.");

    const int source_pixel_size = convolution_pixel_size(source_format);
    const int destination_pixel_size = convolution_pixel_size(destination_format);
    const int64_t source_pixels = int64_t(source_width) * source_height;
    if (source_pixels > limit / source_pixel_size || size_t(source_pixels * source_pixel_size) > source.size())
        throw std::invalid_argument("The convolution source is too short or too large.");

    if (!destination_width || !destination_height) return;
    const int64_t row_bytes = int64_t(destination_width) * destination_pixel_size;
    const int64_t destination_bytes = int64_t(destination_height - 1) * destination_stride + row_bytes;
    if (row_bytes > destination_stride || destination_bytes > limit || size_t(destination_bytes) > destination.size())
        throw std::invalid_argument("The convolution destination stride or length is invalid.");
    if (!convolution_offset_fits(destination_width, offset_x, radius_x) ||
        !convolution_offset_fits(destination_height, offset_y, radius_y))
        throw std::invalid_argument("The convolution offset exceeds the native index range.");

    Rml::ConvolutionFilter filter;
    const auto mode = Rml::FilterOperation(operation);
    const bool initialized = radius_x == radius_y ? filter.Initialise(radius_x, mode)
                                                  : filter.Initialise({radius_x, radius_y}, mode);
    if (!initialized) throw std::runtime_error("Could not initialize the native convolution filter.");

    for (int y = 0; y < kernel_height; ++y) {
        auto* row = filter[y];
        for (int x = 0; x < kernel_width; ++x) {
            const float coefficient = kernel[size_t(y) * kernel_width + x];
            if (!std::isfinite(coefficient) || coefficient < 0.f)
                throw std::invalid_argument("Convolution weights must be finite and nonnegative.");
            // With byte alpha, any nonzero sample weighted by 255 already saturates the result.
            // Capping larger weights keeps all native products and sums finite.
            row[x] = std::min(coefficient, 255.f);
        }
    }

    filter.Run(destination.data(), {destination_width, destination_height}, destination_stride,
        Rml::ColorFormat(destination_format), source.data(), {source_width, source_height},
        {offset_x, offset_y}, Rml::ColorFormat(source_format));
}

} // namespace sharp
