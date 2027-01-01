# SDL GPU renderer

`RmlUiSharp.SdlGpu` wraps the upstream RmlUi 6.3 SDL GPU backend. The host creates and owns the SDL GPU device, claims a window with that device, acquires command buffers and swapchain textures, and submits GPU work. It must use the same loaded SDL3 library as the backend. The bundled build pins SDL 3.4.22 and SDL3_image 3.4.10. A separate static copy of SDL cannot safely provide pointers to this shared-library backend.

```csharp
using RmlUiSharp;
using RmlUiSharp.SdlGpu;

// Device and window are host-owned SDL3 pointers. The device has claimed the window.
var renderer = new SdlGpuRenderer(device, window);
using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
using var context = ui.CreateContext("main", width, height);
using var document = context.LoadDocumentFromMemory("""
    <rml><body><div style="width: 80px; height: 80px; background-color: red"></div></body></rml>
    """).Show();

// Each frame, acquire the host's command buffer and swapchain texture first.
context.Update();
renderer.BeginFrame(commandBuffer, swapchainTexture, width, height);
context.Render();
renderer.EndFrame();
// Submit the command buffer through SDL. Wait for GPU completion before teardown.
```

The host must use the actual acquired texture dimensions and avoid passing null handles. End each begun frame before disposing the UI session. Keep the device, claimed window and SDL library alive through session shutdown, then wait for GPU work before destroying them. The backend records SDL copy and render passes into the supplied command buffer. The host remains responsible for ordering and submission.

`BeginFrame` also accepts an offscreen color target with the same format as the claimed window's swapchain. Use a single-sample texture with SDL's color target usage, pass its actual dimensions, and initialize any color contents you want the UI to blend over.

## Clip masks

Use `SdlGpuRenderer.CreateWithClipMasks(device, window)` to enable stencil clipping. The renderer creates its own depth-stencil attachment sized to the current color target. It prefers `D24_UNORM_S8_UINT` and falls back to `D32_FLOAT_S8_UINT`. Session creation checks stencil format support and creates the required pipelines. The attachment is allocated in `BeginFrame` on first use and after a size change. An allocation failure throws from `BeginFrame`. An initial mask supports up to 254 intersections per clip. The renderer discards an unrepresentable clip to prevent drawing outside its mask. If stencil recording or a geometry upload fails, the renderer suppresses subsequent UI draws and reports failure from `EndFrame` after closing its active passes.

## Offscreen layers and filters

Use `SdlGpuRenderer.CreateWithLayers(device, window, enableStencilClipMask: true)` for layer effects that also need stencil, such as box shadows. Pass `false` or omit the option to use layers without a stencil attachment. The device must support the window's format as both a color target and a sampled texture. Use the same `BeginFrame` and `EndFrame` sequence as the regular renderer.

The renderer creates a private transparent UI base and reuses an offscreen color target at each active layer depth. Each logical layer starts transparent. GPU texture captures have independent storage. It blends the completed UI over the host's opaque or premultiplied contents. The host texture is only a destination, so an SDL write-only swapchain texture is supported. If layer rendering fails, `EndFrame` throws before presenting the incomplete UI base. After a failed frame, the renderer invalidates cached geometry and captured textures so they can be rebuilt if the host discards the command buffer. The host still controls command buffer submission and teardown.

| RmlUi 6.3 operation | SDL GPU support |
| --- | --- |
| `PushLayer`, `PopLayer` | Nested offscreen targets, restored in stack order. |
| `CompositeLayers` | Premultiplied blend or replace, with optional filters, scissor and stencil. In-place and filtered composites use a separate GPU texture. |
| `SaveLayerAsTexture` | GPU copy of the active scissor region into an independently owned texture. |
| `SaveLayerAsMaskImage` | Captures the active layer as a per-pixel alpha mask for composites at the same target size. Releasing the handle allows later masks in the current frame to reuse its target. A retained mask from a failed frame becomes invalid. |
| `CompileFilter`, `ReleaseFilter` | Compiles `opacity`, `brightness`, `contrast`, `invert`, `grayscale`, `sepia`, `hue-rotate`, `saturate`, `blur`, and `drop-shadow`. Releases compiled filters and captured mask handles. |
| `CompileShader`, `RenderShader`, `ReleaseShader` | Linear, radial and conic gradients, including repeating variants, and the animated `creation` shader. |

Opacity and mask images use the bundled shaders and SDL GPU blending. Color transforms process RGB in premultiplied space, preserve alpha and apply in filter-list order. Blur and drop shadows use RmlUi's separable seven-tap Gaussian on premultiplied pixels. Large kernels downscale in up to ten half-scale steps, stopping if another step would empty the scissor. The renderer clips intermediate samples to the effect region and composites the original layer over the colored drop shadow. A backdrop filter can process the private UI layers. The application's own pixels are outside that source.

The native module and shared SDL3 runtime are required in the application output. SDL3_image is statically linked to the module and uses its bundled image support. The backend owns GPU pipelines and resources, while the host controls the device and window. See [coverage](coverage.md) for broader API limits.

Windows x64 xUnit tests read back clipping, unblurred box shadows, opacity and masks from RML documents on .NET 10 and 11 with SDL's Direct3D 12 and Vulkan drivers. Native pixel checks on both drivers cover stencil failure recovery, a canceled layer capture followed by rendering the same document, independent captures across repeated sibling layers, a failed geometry upload, alternating sibling masks that share a single target, and all seven color transforms over host pixels. Native spatial tests cover hard and soft drop shadows, consecutive shadows, a blurred stencil-backed box shadow, scissor bounds and extreme filter parameters. The native test executable is built with `cmake --build <native-build-dir> --config Release --target rmlui_sdlgpu_tests` and accepts an optional SDL GPU driver name. Color transforms, blur and drop shadows were verified with DXIL on Windows Direct3D 12 and SPIR-V on Windows Vulkan. The macOS CI job runs this native fixture on the process main thread with `--metal-if-available`, which selects Cocoa, requires SDL's Metal driver and requests Metal source shaders. It reports a skip when Cocoa cannot provide a window or the host lacks a compatible Metal device. Tests on an available device must pass their pixel checks. The workflow summary records whether Metal ran on that host.

On macOS ARM64, a managed probe runs on the process main thread with Cocoa and SDL's Metal driver on .NET 10 and 11. It presents a managed RML frame to a real drawable and reads pixels from offscreen targets to check stencil, layers, masks, filters, gradients and the creation shader. A device, drawable, submission, or pixel failure fails this step. Linux x64 and arm64 CI run the native pixel fixture through Mesa software Vulkan. [ABI 76 Verify](https://github.com/ShadowNineX/RmlUiSharp/actions/runs/53120283209)

## Decorator shaders

Every SDL GPU renderer advertises `RmlRendererCapabilities.Shaders` for linear, radial, and conic gradients, including repeating variants, and `shader("creation")`. Draws use the current target, transform, scissor and any enabled stencil clip. The backend uses the first 16 resolved stops with premultiplied stop colors and RmlUi's smoothstep interpolation. Coincident stops form a hard transition. Collapsed shapes and repeat periods of zero use the final accepted stop. The animated `creation` shader takes its aspect ratio from the element and samples the active system interface's elapsed time when RmlUi records the draw. Custom named shaders remain unavailable.

The `creation` shader follows the pinned GL3 shader and applies vertex alpha only to the output alpha channel. Ordinary element opacity can leave visible RGB contributions. Use `filter: opacity(0.5)` on a layer-enabled renderer to attenuate the full composite.

The native tests verify all six gradient variants on Windows Direct3D 12 and Vulkan, including scissoring, rounded stencil masks and a filtered intermediate layer. Native and managed tests verify that `creation` animates with the system clock and keeps the sampled time if the clock advances before frame completion. The managed tests also exercise a gradient in the default renderer. The same native checks run on Metal when a compatible macOS device is available.

## Embedded shaders

The backend embeds checked-in DXIL and SPIR-V binaries and Metal source. CMake verifies their SHA-256 checksums and generates the embed headers in the build directory. Building and running the SDK requires no shader compiler. The [generator and source files](../native/rmlui-rs/sdlgpu/shaders) use Windows SDK DXC 1.9.2602.17 for DXIL and the DXC 1.9.0.5402 bundled with the MonoGame 3.8.6.1 effect tool for SPIR-V. Run the generator with the full paths to those existing executables to reproduce the binaries and checksum manifest.

```text
python native/rmlui-rs/sdlgpu/shaders/compile_shaders.py <sdk-dxc> <spirv-dxc>
```
