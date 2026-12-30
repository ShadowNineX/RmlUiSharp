#pragma once

#include <string>

namespace sharp_lottie {
// Called only by the synchronous parser on the session's thread. The decoder owns the resulting bytes.
using ExternalImageLoader = bool (*)(const std::string& directory, const std::string& relative_path, std::string& bytes);
extern thread_local ExternalImageLoader external_image_loader;
}
