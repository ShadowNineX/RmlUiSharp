# Shader provenance

These GLSL sources and SPIR-V binaries are from the Vulkan backend in RmlUi 6.3. The binaries are the byte arrays from `Backends/RmlUi_Vulkan/ShadersCompiledSPV.h`. `RmlUi-LICENSE.txt` contains the upstream license.

Upstream's `compile_shaders.py` invokes `glslc <source> -o <output>`. The exact compiler version used for the checked-in binaries is not recorded upstream, so another compiler version may produce different bytes. Shader changes must be rebuilt with a known glslc version and verified against the pipeline layout before release.
