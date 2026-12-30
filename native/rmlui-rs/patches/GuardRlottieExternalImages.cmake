function(sharp_guard_rlottie_external_images source output)
    sharp_read_pinned_rmlui_source("${source}"
        "e3aa1968152ec2d459c74148ec4aff54fc4ac1bc90beed85f739482c32b7e2d0" parser)
    string(REPLACE [=[    // Ensure target starts with base
    #ifdef _WIN32
        const char sep = '\\';
    #else
        const char sep = '/';
    #endif
    bool result = target.compare(0, base.length(), base) == 0 &&
         (target.length() == base.length() || target[base.length()] == sep);]=] [=[    // Ensure target starts with base
    #ifdef _WIN32
        const char sep = '\\';
        bool base_has_directory_boundary = false;
        if (!base.empty() && base.back() == sep) {
            // PathCanonicalizeW retains a directory's trailing separator. Keep the existing root behavior.
            const auto directory = ToStdWString(base);
            // PathIsRootW recognizes UNC share roots without their trailing separator.
            base_has_directory_boundary = !directory.empty() && !PathIsRootW(directory.c_str()) &&
                !PathIsRootW(directory.substr(0, directory.size() - 1).c_str());
        }
    #else
        const char sep = '/';
        const bool base_has_directory_boundary = false;
    #endif
    bool result = target.compare(0, base.length(), base) == 0 &&
         (base_has_directory_boundary || target.length() == base.length() || target[base.length()] == sep);]=] parser "${parser}")
    string(REPLACE "#include \"lottiemodel.h\"" "#include \"lottiemodel.h\"\n#include \"lottie_image_source.hpp\"" parser "${parser}")
    string(REPLACE [=[    bool        embeddedResource = false;
    EnterObject();]=] [=[    bool        embeddedResource = false;
    bool        validImagePath = true;
    const auto getImagePath = [this, &validImagePath] {
        if (st_ == kHasString && std::char_traits<char>::length(v_.GetString()) != v_.GetStringLength())
            validImagePath = false;
        return GetStringObject();
    };
    EnterObject();]=] parser "${parser}")
    string(REPLACE "filename = GetStringObject();" "filename = getImagePath();" parser "${parser}")
    string(REPLACE "relativePath = GetStringObject();" "relativePath = getImagePath();" parser "${parser}")
    string(REPLACE "if (isResourcePathSafe(mDirPath, relativePath + filename)) {" [=[if (auto load = sharp_lottie::external_image_loader) {
                std::string bytes;
                if (validImagePath && load(mDirPath, relativePath + filename, bytes))
                    asset->loadImageData(std::move(bytes));
            } else if (isResourcePathSafe(mDirPath, relativePath + filename)) {]=] parser "${parser}")
    sharp_write_guarded_rmlui_source("${output}" "${parser}"
        "037be91088e841658531efbaa8e18add7dde1413c1825f34caed97e2ba9601f2")
endfunction()
