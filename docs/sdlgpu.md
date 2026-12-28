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

Use `SdlGpuRenderer.CreateWithClipMasks(device, window)` to enable stencil clipping. The renderer creates its own depth-stencil attachment sized to the current color target. It prefers `D24_UNORM_S8_UINT` and falls back to `D32_FLOAT_S8_UINT`. Session creation fails if the device cannot create the required texture and pipelines. An initial mask supports up to 254 intersections per clip. The renderer discards an unrepresentable clip to prevent drawing outside its mask.

## Offscreen layers

Use `SdlGpuRenderer.CreateWithLayers(device, window, enableStencilClipMask: true)` for layer effects that also need stencil, such as unblurred box shadows. Pass `false` or omit the option to use layers without a stencil attachment. The device must support the window's format as both a color target and a sampled texture. Use the same `BeginFrame` and `EndFrame` sequence as the regular renderer.

The renderer creates a private transparent UI base and offscreen layers sized to the current color target. It blends the completed UI over the host's opaque or premultiplied contents. The host texture is only a destination, so an SDL write-only swapchain texture is supported. If layer rendering fails, `EndFrame` throws before presenting the incomplete UI base. The host still controls command buffer submission and teardown.

| RmlUi 6.3 operation | SDL GPU support |
| --- | --- |
| `PushLayer`, `PopLayer` | Nested offscreen targets, restored in stack order. |
| `CompositeLayers` | Premultiplied blend or replace, with scissor and optional stencil. An in-place composite reads from a separate GPU texture. |
| `SaveLayerAsTexture` | GPU copy of the active scissor region into an independently owned texture. |
| `SaveLayerAsMaskImage`, `CompileFilter`, `CompileShader` | Remain unavailable. |

The native module and shared SDL3 runtime are required in the application output. SDL3_image is statically linked to the module and uses its bundled image support. The backend owns GPU pipelines and resources, while the host controls the device and window. See [coverage](coverage.md) for broader API limits.

Windows x64 tests read back clipped pixels and an unblurred box shadow from RML documents on .NET 10 and 11. Native pixel probes exercised set, inverse, intersection, disable, resize, nested replace, in-place blend, and texture capture on SDL's Direct3D 12 and Vulkan drivers. Other SDL GPU driver and platform combinations await qualification for clip masks and layers.
