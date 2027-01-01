# Shader provenance

The vertex, solid-color and texture GLSL sources and SPIR-V binaries are from the Vulkan backend in RmlUi 6.3. Their binaries are the byte arrays from `Backends/RmlUi_Vulkan/ShadersCompiledSPV.h`. `RmlUi-LICENSE.txt` contains the upstream license.

Upstream's `compile_shaders.py` invokes `glslc <source> -o <output>`. The exact compiler version used for the checked-in binaries is not recorded upstream, so another compiler version may produce different bytes. Shader changes must be rebuilt with a known glslc version and verified against the pipeline layout before release.

`shader_frag_gradient.frag` adapts the gradient calculation from RmlUi 6.3's GL3 backend to the Vulkan uniform layout. Its checked-in SPIR-V was built with Khronos glslang 16.7.0 (`Glslang Version: 11:16.7.0`):

```sh
glslang -V --target-env vulkan1.0 -o shader_frag_gradient.spv shader_frag_gradient.frag
```

The official `glslang-16.7.0-windows-x86_64-release.zip` used for this build has SHA-256 `33ac52645145fe2f31f4d7bd451d9b5b8843a38d43efb8945aab49cc9fe28ae1`. The compiler is a build-time tool only; consumers use the embedded binary.

`shader_frag_creation.frag` uses Danilo Guanabara's creation calculation from the RmlUi 6.3 GL3 backend with the Vulkan uniform layout. The upstream calculation divides by zero at singular coordinates. Compile its SPIR-V with the same glslang version and flags shown above, substituting the creation filenames.

`shader_frag_filter.frag` adapts the RmlUi 6.3 GL3 backend's color matrices, mask, Gaussian blur and shadow composition for Vulkan. It uses a maximum of 25 Gaussian taps per pass; for large sigmas the taps are spaced farther apart rather than using the upstream downsample/upsample passes, so large blurs are an approximation. Sigma is capped at twice the largest source dimension, keeping all finite input values bounded. Rebuild its SPIR-V with the same glslang version and flags:

```sh
glslang -V --target-env vulkan1.0 -o shader_frag_filter.spv shader_frag_filter.frag
```
