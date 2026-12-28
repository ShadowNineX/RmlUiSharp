# Direct3D 11 renderer

The optional `RmlUiSharp.Direct3D11` package wraps the upstream RmlUi 6.3 Direct3D 11 renderer on Windows. The host creates the device and render target. Pass a valid `ID3D11Device` pointer to `Direct3D11Renderer` and keep it valid through session construction. The native renderer retains a device reference for its lifetime. The device must support `ID3D11Device1` and feature level 11.0 or above for the backend's Shader Model 5 programs. A stale or arbitrary pointer is unsafe and cannot be validated by managed code.

For each frame update the RmlUi context, call `BeginFrame` with target dimensions, render the context, then call `EndFrame` with the host's valid `ID3D11RenderTargetView` pointer. The target must belong to the same device and remain valid during the call. Finish the frame before disposing the session. `EndFrame` restores the color targets and depth-stencil view bound at `BeginFrame`, along with the Direct3D state tracked by upstream. This includes pixel-shader input slot zero, even when it previously sampled the texture that received the UI composite. Rebind any additional host state your draw needs. The host owns presentation and synchronization.

```csharp
using RmlUiSharp;
using RmlUiSharp.Direct3D11;

var renderer = new Direct3D11Renderer(devicePointer);
using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
using var context = ui.CreateContext("main", width, height);
using var document = context.LoadDocumentFromMemory(markup).Show();

// For each host frame
context.Update();
renderer.BeginFrame(width, height);
try { context.Render(); }
finally { renderer.EndFrame(renderTargetViewPointer); }
// Present through the host
```

The backend supports upstream clip masks, layers, filters and shaders. Its file texture loader accepts uncompressed 24-bit or 32-bit true-color TGA files only, validates the header and complete pixel payload, and limits decoded images to 256 MiB. Font atlases and other generated textures are supplied by RmlUi. Device feature support, multisampling and driver behavior require validation on the target machine.

The Windows x64 WARP pixel tests exercise `opacity`, `brightness`, `contrast`, `invert`, `grayscale`, `sepia`, `saturate`, `hue-rotate`, `blur`, and `drop-shadow`. They also cover a gradient alpha mask, backdrop inversion, and blurred box-shadow texture capture. The adapter limits spatial filter sigma to 3072 pixels, the largest effective radius in the pinned DX11 algorithm. It declines negative and nonfinite sigma and nonfinite shadow offsets. These checks cover representative effects on WARP. Physical devices, host multisampling, and other effect combinations require separate verification.

The WARP tests also verify composition into a host texture, restoration of the previous color and depth-stencil bindings and pixel-shader input, and valid and truncated TGA loads through the session file interface.

During a UI frame the adapter suspends any host geometry shader so it cannot change the UI triangles. It restores the shader and its class-instance bindings when compositing finishes. The adapter resolves multisampled color layers and copies single-sample postprocess surfaces directly. The WARP tests cover the geometry shader transition and exercise both transfer paths through blur and box-shadow rendering.

`BeginFrame` rejects either dimension above 16,384 pixels before modifying the host pipeline. It allocates the base layer and the final postprocess surface before starting a frame. If a later layer or effect target cannot be allocated, `EndFrame` restores the host pipeline, discards the incomplete UI frame, and throws `RmlException`. WARP tests verify that session creation declines a feature level 10.1 device and that a supported device can render after a rejected frame size.

Allocation failures for blit geometry or a nonempty layer capture also discard the frame. Empty capture regions produce no texture.
