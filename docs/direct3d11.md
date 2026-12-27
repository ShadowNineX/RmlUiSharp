# Direct3D 11 renderer

The optional `RmlUiSharp.Direct3D11` package wraps the upstream RmlUi 6.3 Direct3D 11 renderer on Windows. The host creates the device and render target. Pass a valid `ID3D11Device` pointer to `Direct3D11Renderer` and keep it valid through session construction. The native renderer retains a device reference for its lifetime. The device must support `ID3D11Device1`, since the upstream backend uses the 11.1 interfaces. A stale or arbitrary pointer is unsafe and cannot be validated by managed code.

For each frame update the RmlUi context, call `BeginFrame` with target dimensions, render the context, then call `EndFrame` with the host's valid `ID3D11RenderTargetView` pointer. The target must belong to the same device and remain valid during the call. Finish the frame before disposing the session. The renderer restores the Direct3D state tracked by upstream, not every possible host state, so rebind host state after UI rendering. The host owns presentation and synchronization.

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
