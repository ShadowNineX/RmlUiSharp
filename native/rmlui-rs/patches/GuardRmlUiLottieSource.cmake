function(sharp_guard_rmlui_lottie_source source output)
    sharp_read_pinned_rmlui_source("${source}"
        "4a3a4cfd16581ee71f0a8944df7e807e5c0280fc4315e8c8fd0403bff9e0808f" lottie)
    string(REPLACE [=[animation = rlottie::Animation::loadFromData(std::move(json_data), path, directory);]=]
        [=[// The file interface may return different data for the same path.
	animation = rlottie::Animation::loadFromData(std::move(json_data), path, directory, false);]=]
        lottie "${lottie}")
    sharp_write_guarded_rmlui_source("${output}" "${lottie}"
        "aa0e2c9b1145b855bacc1937ab5f51d99b9890d958cb3a19261178df1cd9e87b")
endfunction()
