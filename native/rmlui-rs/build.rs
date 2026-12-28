use std::{env, fs, path::PathBuf, process::Command};

fn cmake() -> PathBuf {
    if let Some(path) = env::var_os("CMAKE") {
        return path.into();
    }
    if cfg!(windows) && Command::new("cmake").arg("--version").output().is_err() {
        let vswhere = PathBuf::from(env::var_os("ProgramFiles(x86)").unwrap_or_default())
            .join(r"Microsoft Visual Studio\Installer\vswhere.exe");
        if let Ok(out) = Command::new(vswhere)
            .args([
                "-latest",
                "-products",
                "*",
                "-find",
                r"Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe",
            ])
            .output()
            && out.status.success()
            && !out.stdout.is_empty()
        {
            return String::from_utf8_lossy(&out.stdout).trim().into();
        }
    }
    "cmake".into()
}

fn run(cmd: &mut Command) {
    let status = cmd
        .status()
        .unwrap_or_else(|e| panic!("Could not run {cmd:?}: {e}"));
    assert!(status.success(), "{cmd:?} failed with {status}");
}

fn main() {
    for file in [
        "CMakeLists.txt",
        "src",
        "include",
        "patches",
        "renderers",
        "sdlgpu",
        "lua",
    ] {
        println!("cargo:rerun-if-changed={file}");
    }
    println!("cargo:rerun-if-env-changed=CMAKE");
    let dir = PathBuf::from(env::var_os("OUT_DIR").unwrap()).join("core");
    let tool = cmake();
    let sdl_gpu = env::var_os("CARGO_FEATURE_SDLGPU").is_some();
    let renderers = env::var_os("CARGO_FEATURE_RENDERERS").is_some();
    let svg = env::var_os("CARGO_FEATURE_SVG").is_some();
    let lottie = env::var_os("CARGO_FEATURE_LOTTIE").is_some();
    let lua = env::var_os("CARGO_FEATURE_LUA").is_some();
    let mut configure = Command::new(&tool);
    configure
        .args(["-S", ".", "-B"])
        .arg(&dir)
        .arg("-DCMAKE_BUILD_TYPE=Release");
    for (name, enabled) in [
        ("SDLGPU", sdl_gpu),
        ("RENDERERS", renderers),
        ("SVG", svg),
        ("LOTTIE", lottie),
        ("LUA", lua),
    ] {
        configure.arg(format!(
            "-DSHARP_{name}={}",
            if enabled { "ON" } else { "OFF" }
        ));
    }
    run(&mut configure);
    let jobs = env::var("NUM_JOBS")
        .unwrap()
        .parse::<usize>()
        .unwrap()
        .min(8);
    let mut build = Command::new(&tool);
    build
        .arg("--build")
        .arg(&dir)
        .args(["--config", "Release", "--target", "sharp_modules"]);
    build.args(["--parallel", &jobs.to_string()]);
    run(&mut build);

    let include = PathBuf::from(fs::read_to_string(dir.join("include-path.txt")).unwrap());
    // The pinned public API returns ShorthandDefinition by pointer. Its fields live in Source/Core.
    let source = include.parent().expect("RmlUi source root").join("Source");
    cxx_build::bridges(["src/lib.rs", "src/controls.rs"])
        .std("c++17")
        .include(include)
        .include(source)
        .include("include")
        .define("RMLUI_NO_THIRDPARTY_CONTAINERS", None)
        .define("NDEBUG", None)
        .flag_if_supported("/EHsc")
        .compile("rmlui_bridge");
    println!(
        "cargo:rustc-link-search=native={}",
        dir.join("lib").display()
    );
    println!("cargo:rustc-link-lib=dylib=rmlui_debugger");
    println!("cargo:rustc-link-lib=dylib=rmlui_engine");
    let (prefix, suffix) = match env::var("CARGO_CFG_TARGET_OS").unwrap().as_str() {
        "windows" => ("", ".dll"),
        "macos" => {
            println!("cargo:rustc-link-arg=-Wl,-rpath,@loader_path");
            ("lib", ".dylib")
        }
        "linux" => {
            println!("cargo:rustc-link-arg=-Wl,-rpath,$ORIGIN");
            ("lib", ".so")
        }
        other => panic!("Unsupported RmlUiSharp target {other}"),
    };
    let profile = dir
        .ancestors()
        .find(|p| p.ends_with("build"))
        .unwrap()
        .parent()
        .unwrap();
    let mut modules = vec!["rmlui_engine", "rmlui_debugger"];
    if sdl_gpu {
        modules.extend(["SDL3", "rmlui_sdlgpu"]);
    }
    if renderers {
        modules.push("rmlui_opengl");
        if cfg!(windows) {
            modules.push("rmlui_d3d11");
        }
    }
    if svg {
        modules.push("rmlui_svg");
    }
    if lottie {
        modules.push("rmlui_lottie");
    }
    if lua {
        modules.extend([
            "rmlui_lua",
            "rmlui_lua51",
            "rmlui_lua52",
            "rmlui_lua53",
            "rmlui_lua55",
            "rmlui_luajit",
        ]);
    }
    for module in modules {
        let name = format!("{prefix}{module}{suffix}");
        let source = dir.join("lib").join(&name);
        let target = profile.join(&name);
        if !target.exists() || fs::read(&source).unwrap() != fs::read(&target).unwrap() {
            fs::copy(&source, &target).unwrap_or_else(|e| panic!("Copy {}: {e}", source.display()));
        }
    }
}
