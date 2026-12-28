#!/usr/bin/env python3
"""Regenerate the SDL GPU shader binaries and checksums with the pinned DXC builds."""
import argparse
import hashlib
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parent
SDK_DXC = "1.9.2602.17"
SPIRV_DXC = "1.9.0.5402"
SHADERS = ("color_transform", "spatial_filter", "gradient", "creation")

def verify_compiler(executable, version):
    output = subprocess.check_output([executable, "--version"], text=True)
    if version not in output:
        raise SystemExit(f"Expected DXC {version}, got {output.strip()}")

def main():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("sdk_dxc", type=Path)
    args.add_argument("spirv_dxc", type=Path)
    opts = args.parse_args()
    verify_compiler(opts.sdk_dxc, SDK_DXC)
    verify_compiler(opts.spirv_dxc, SPIRV_DXC)
    modules = {}
    with TemporaryDirectory(dir=ROOT) as temp:
        temp = Path(temp)
        for stem in SHADERS:
            shader = ROOT / f"{stem}.hlsl"
            for extension, compiler, extra in (
                ("dxil", opts.sdk_dxc, []),
                ("spv", opts.spirv_dxc, ["-spirv", "-D", "RML_SPIRV"]),
            ):
                name = f"{stem}.{extension}"
                binary = temp / name
                subprocess.run([compiler, "-E", "main", "-T", "ps_6_0", "-O3",
                    *extra, "-Fo", binary, shader], check=True)
                modules[name] = binary.read_bytes()

    checksums = []
    for stem in SHADERS:
        for extension in ("dxil", "spv", "metal"):
            name = f"{stem}.{extension}"
            path = ROOT / name
            if name in modules:
                data = modules[name]
                path.write_bytes(data)
            else:
                data = path.read_bytes()
            checksums.append(f"{hashlib.sha256(data).hexdigest()}  {name}")
    (ROOT / "SHA256SUMS").write_text("\n".join(checksums) + "\n", encoding="ascii", newline="\n")

if __name__ == "__main__":
    main()
