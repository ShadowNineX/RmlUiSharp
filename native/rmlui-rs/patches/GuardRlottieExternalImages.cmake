function(sharp_guard_rlottie_external_images source output)
    sharp_read_pinned_rmlui_source("${source}"
        "e3aa1968152ec2d459c74148ec4aff54fc4ac1bc90beed85f739482c32b7e2d0" parser)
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
        "d0449b4fd5f9fa706d29d6e8b613439fb035e007cc4d43c9c8f105820b4cb7cb")
endfunction()
