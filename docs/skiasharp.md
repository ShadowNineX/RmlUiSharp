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

The renderer handles indexed triangles, premultiplied colours and RGBA8 textures, generated font atlases, rectangular scissor, transformed clip masks, layers, mask images, filters, gradients and the animated `creation` shader. Transforms are projected onto the canvas plane. The default image loader decodes a file path. Pass a `Func<string, SKBitmap?>` to the constructor to resolve other sources. Return a newly owned bitmap, which the renderer disposes after creating its image, or null on failure. Texture handles remain renderer-owned until RmlUi releases them. Do not dispose or use the renderer from another thread while the session is active.

Ordinary geometry is compiled into renderer-owned Skia meshes and reused until RmlUi releases or invalidates it. A compiled mesh can be drawn with different textures, with bilinear filtering and wrapping on both axes. RCSS `image()` decorators can tile whole images with `repeat`, `repeat-x` or `repeat-y`.

Layer and filter effects need a snapshot of the base canvas for backdrop operations. A canvas obtained from an `SKSurface` supports this automatically. For a bitmap, use `SkiaRenderer.FromBitmap(bitmap)`: it owns and disposes its new canvas, while the caller retains the bitmap. If you already own a bitmap-backed canvas, pass `snapshot: () => SKImage.FromBitmap(bitmap)` to the canvas constructor and return an owned snapshot on each call. Without a surface or snapshot callback, the renderer does not advertise layer or filter support, and a backdrop operation requiring a base snapshot fails. Keep the surface or bitmap alive until after renderer disposal. Offscreen layers use raster surfaces and can require substantial memory for large targets.

Supported filters are opacity, blur, drop-shadow, brightness, contrast, invert, grayscale, sepia, hue-rotate and saturate. Linear, radial and conic gradients, including repeating variants, are supported. The `shader("creation")` decorator uses the RmlUi system clock in seconds. Its RGB comes from the effect, with per-vertex alpha controlling opacity. Raster pixel tests cover colored vertices and translucent geometry for `creation`, as well as vertex tint for gradients. Other custom shaders return no handle. Effects use device-sized raster layers. Keep the host canvas matrix and target coordinates aligned with the RmlUi context. SkiaSharp 4.153.1 and its native assets are dependencies. Image formats and GPU behavior also depend on the Skia build and canvas. The renderer does not supply a window, input integration or GPU context.
