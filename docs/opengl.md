# OpenGL renderers

The optional `RmlUiSharp.OpenGL` package supplies the upstream RmlUi 6.3 OpenGL 2 and OpenGL 3 renderers. The host creates the window, graphics context and swapchain, makes the context current, and presents frames. Keep the same compatible context current on the session thread while creating and disposing the session and while updating or rendering UI. A context switch or destruction before session disposal can invalidate native graphics resources.

`OpenGL2Renderer` requires a compatibility context with the fixed-function API. `OpenGL3Renderer` requires OpenGL 3.3 and provides upstream layers, clip masks, filters and shaders. Both expect a target with stencil support. GL2 modifies OpenGL state and does not restore all of it. The GL3 adapter also saves and restores the current shader program so the next GL2 frame can use fixed-function drawing. To alternate between GL2 and GL3, keep the same OpenGL 3.3 or newer compatibility context current and finish each frame before starting the next. The host should rebind its own state after UI rendering.

OpenGL 3 clamps large blur and drop-shadow standard deviations to the maximum supported by the upstream downsampling algorithm.

For each frame update the context, call `BeginFrame` with the target pixel dimensions, render the RmlUi context, and call `EndFrame` before presenting. GL3 also accepts the viewport offset. Pair frame calls even when rendering fails. Finish any active frame before disposing the session.

GL3 composites to the default framebuffer. `EndFrame` restores the separate read and draw framebuffer bindings that were current before `BeginFrame`.

```csharp
using RmlUiSharp;
using RmlUiSharp.OpenGL;

var renderer = new OpenGL3Renderer();
using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
using var context = ui.CreateContext("main", width, height);
using var document = context.LoadDocumentFromMemory(markup).Show();

// For each host frame, with its OpenGL context current
context.Update();
renderer.BeginFrame(width, height);
try { context.Render(); }
finally { renderer.EndFrame(); }
// Present through the host
```

The file texture loader accepts uncompressed 24-bit or 32-bit true-color TGA files. It validates the header and complete pixel payload before upload and limits decoded images to 256 MiB. It is not a general image decoder. Font atlases and other generated textures are supplied by RmlUi. Upstream renderer and graphics-context behavior depend on the host driver and must be validated on the target machine.

The OpenGL test suite uses a hidden WGL context on Windows and a GLX pbuffer on Linux. On Linux, run it with Mesa and an X server that supports GLX and an 8-bit stencil buffer, as in this example.

```sh
LIBGL_ALWAYS_SOFTWARE=1 xvfb-run -a dotnet test --project tests/RmlUiSharp.OpenGL.Tests/RmlUiSharp.OpenGL.Tests.csproj -c Release
```

Linux CI requires a working `DISPLAY` and OpenGL 3.3 or later. A missing or unsuitable GLX context fails the tests. On Windows, the tests verify that unsupported OpenGL contexts are rejected before skipping the corresponding pixel checks. GL2 requires 2.0 and GL3 requires 3.3. Initialization or rendering failures on a supported context fail the tests.
