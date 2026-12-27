# SkiaSharp renderer

`RmlUiSharp.SkiaSharp` renders into a host-owned `SKCanvas`, including CPU raster surfaces. Reference the project or package and create the renderer before the RmlUi session. Dispose the session first so its texture release callbacks can reach the renderer, then dispose the renderer and surface.

```csharp
using RmlUiSharp;
using RmlUiSharp.SkiaSharp;
using SkiaSharp;

using var surface = SKSurface.Create(new SKImageInfo(800, 600));
using var renderer = new SkiaRenderer(surface.Canvas);
using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
using var context = ui.CreateContext("main", 800, 600);
using var document = context.LoadDocumentFromMemory("""
    <rml><body style="background-color: red; width: 100px; height: 100px;"></body></rml>
    """).Show();
surface.Canvas.Clear(SKColors.Transparent);
context.Update().Render();
using var image = surface.Snapshot();
```

Load a font with `ui.LoadFont` before displaying text. Forward input and update each frame as described in [getting started](getting-started.md). The host controls surface creation, presentation, canvas lifetime and frame clearing. Keep canvas coordinates aligned with the RmlUi context. Renderer draws preserve the canvas save stack and use the host's current canvas state as their starting point.

The renderer handles indexed triangles, premultiplied colours and RGBA8 textures, generated font atlases, rectangular scissor and transforms projected onto the canvas plane. The default image loader decodes a file path. Pass a `Func<string, SKBitmap?>` to the constructor to resolve other sources. Return a newly owned bitmap, which the renderer disposes after creating its image, or null on failure. Texture handles remain renderer-owned until RmlUi releases them. Do not dispose or use the renderer from another thread while the session is active.

SkiaSharp 4.153.1 and its native assets are dependencies. This backend does not implement clip masks, layers, filters or RmlUi shader effects. The graphics features and image formats available also depend on the Skia build and canvas. The renderer does not supply a window, input integration or GPU context.
