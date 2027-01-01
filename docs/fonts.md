# Fonts

The default engine uses the bundled FreeType build. Register a face on your UI thread before showing any text. Use any of these input forms.

```csharp
ui.LoadFont("assets/Inter-Regular.ttf");
ui.LoadFont(new FileInfo("assets/Inter-Bold.ttf"), "Inter", weight: RmlFontWeight.Bold);

byte[] data = File.ReadAllBytes("assets/icons.ttf");
ui.LoadFont(data, "Icons");
ui.LoadFont(data.AsSpan(), "IconsFromSpan");
ui.LoadFont(data.AsMemory(), "IconsFromMemory");

using var resource = typeof(Program).Assembly.GetManifestResourceStream("MyApp.Fonts.Symbols.ttf")
    ?? throw new FileNotFoundException("Missing embedded font");
ui.LoadFont(resource, "Symbols", fallback: true);
```

Choose a single form per face. The path overload passes a filename to the native engine, including a virtual path when you use `WithFileInterface`. The memory overloads accept arrays, read-only spans and memory slices. A readable stream can come from an assembly resource, archive, file or other .NET provider. Registration reads from the current position through the end and leaves the stream open. Fetch remote assets in your own application and register the resulting bytes on the UI thread.

Load required faces during session startup with `Build(Action<RmlUi>)`. If loading throws, the builder disposes the session before propagating the error.

```csharp
using var ui = RmlUi.CreateBuilder().Build(session => session.LoadFont("assets/Inter-Regular.ttf"));
```

RmlUi [requires memory fonts to survive shutdown](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Core.h). The bridge retains a native copy through shutdown. Release, overwrite or return your managed buffer to a pool immediately after `LoadFont` returns. Seekable streams read directly into that native storage. Forward-only streams use a temporary buffer. No temporary file is needed.

Omit `family` to use the face metadata with the default engine. Supply a family name when overriding style. Set `faceIndex` for a collection, `weight` to select a weight, and `fallback: true` for missing characters. Use the same family in RCSS, for example `body { font-family: Inter; font-size: 16px; }`. The renderer must support generated textures for FreeType glyph atlases. If you register a fallback after the document has laid out text, call `ReleaseFontResources()` to refresh existing text across contexts. It clears font caches and retains the registered faces.

## Measure a run

Use `TryMeasureText` on the session's thread to measure a single run before creating a context or document. It uses the active font engine. The returned metrics and advance remain valid after releasing font resources.

```csharp
ui.LoadFont("assets/Inter-Regular.ttf", "Inter");
var shaping = new RmlTextShapingContext("en", RmlDirection.LeftToRight, RmlKerning.Normal, 1);
if (ui.TryMeasureText("Flight", "Inter", 18, out var run, shaping: shaping))
    Console.WriteLine($"{run.Advance} px wide, {run.Metrics.LineSpacing} px between baselines");
```

Family lookup uses RmlUi's ASCII lowercase conversion. Request a weight from 1 to 1000 or `RmlFontWeight.Auto` and a positive size. The bundled engine accepts sizes up to 4096 pixels for this query. Custom engines receive the full requested size and any finite letter spacing. A missing face returns `false` and a default result. An empty run with a resolved face still returns metrics. Font engine exceptions propagate to the caller.

Pass `previousCharacter` as a `System.Text.Rune` to kern against the preceding run. Omitting it passes zero. Shaping support depends on the engine. Bundled FreeType truncates spacing to whole pixels and clamps the running advance to the signed 32-bit range after each glyph. A negative final width becomes zero. For an element's computed font and shaping settings, use `element.MeasureText(text)`.

## Draw a run in a custom element

Use `TryDrawText` during a custom element's `OnRender` callback. The baseline is relative to the content box in pixels. The active engine generates a single run and renders its meshes with the element's current transform, clip and layer.

```csharp
public void OnRender(RmlElementRenderContext context)
{
    context.TryDrawText("Flight", "Inter", 18, new(4, 22), new(255, 255, 255), out _,
        shaping: new(Language: "en"));
}
```

The requested family, size, slant, weight and shaping describe the run. The explicit opacity applies to the supplied straight-alpha color and the element's computed `font-effect` list. Set `useElementFontEffects` to `false` to omit that list. A missing face returns `false` and a zero advance. A resolved run can have an advance without drawing triangles, as with spaces. The operation performs a fresh font lookup and geometry generation each time. Font textures remain managed by the active engine and the element's render manager. The call releases its temporary geometry before returning. Font or renderer callback exceptions propagate from the enclosing render call.

## Custom engine

`WithFontEngine` replaces the default engine for the entire session. The engine owns its face and effect handles, with zero meaning no match. `LoadFontFace` receives either a path or borrowed bytes. Copy bytes that must outlive the callback. For debugger text, load the normal and italic faces supplied from memory under the `rmlui-debugger-font` family. `ResolveFace` supplies a handle for a family, style, weight and size. Provide matching metrics, measurement and geometry. Each call to `GenerateText` supplies one line. The line's text color is premultiplied and already includes opacity. Apply the separate opacity to font effects when generating their meshes.

Handle the language, direction, kerning, letter spacing, and previous Unicode scalar according to your engine's capabilities. `PrepareEffects` receives ordered summaries containing the effect fingerprint, straight-alpha color, layer, and whether it requires a unique glyph texture. Return a nonzero handle to make that list available during glyph generation. `RmlTextStyle.Effects` carries your handle. RmlUiSharp tracks the actual native list separately, so a replacement engine may return the same managed handle for different lists.

If `PrepareEffects` throws, the exception propagates to the caller. The affected text skips drawing for that attempt and retries preparation on its next render. A successful zero result resumes drawing without effects. Other text elements can continue to draw.

The engine selects fallback glyphs from the faces it has accepted. If fallback availability changes glyph geometry or textures for an existing face, change its version to regenerate cached geometry. Call `ReleaseFontResources()` on the session thread to refresh face resolution and layout when metrics or line breaks change. After `ReleaseFontResources()` or `ReleaseRenderManagers()`, return fresh face and effect handles for new requests. `GetMetrics` must return finite floating-point values. A `GenerateText` exception discards the meshes from that call, propagates to the render caller, and invalidates the affected face's geometry for retry. Earlier successful glyph calls can still draw during that frame. Font and renderer callbacks must not re-enter RmlUi.

The following complete minimal engine and atlas adapter draws each printable ASCII character as a solid box. It demonstrates geometry and texture ownership. It accepts a single family at 16 pixels, ignores effects and shaping, and uses an immutable one-pixel white atlas. The host implements `IGraphics` using its graphics API and keeps it alive until after the session is disposed.

```csharp
using System;
using System.Numerics;
using RmlUiSharp;

public interface IGraphics
{
    nuint Upload(ReadOnlySpan<byte> rgba, int width, int height);
    void Release(nuint handle);
    void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
        Vector2 translation, nuint texture);
    void Scissor(RmlClip? clip);
    void Transform(Matrix4x4 transform);
}

public sealed class AtlasRenderer(IGraphics graphics) : IRmlRenderer
{
    public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
        Vector2 translation, nuint texture) => graphics.Draw(vertices, indices, translation, texture);

    public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height) =>
        graphics.Upload(pixels, width, height);
    public void ReleaseTexture(nuint texture) => graphics.Release(texture);
    public void SetScissor(RmlClip? region) => graphics.Scissor(region);
    public void SetTransform(Matrix4x4 transform) => graphics.Transform(transform);
}

public sealed class BoxFont : IRmlFontEngine
{
    private static readonly RmlGlyphAtlas Atlas = new(1, 1, [255, 255, 255, 255]);
    public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size) =>
        family == "box" && style == RmlFontStyle.Normal && size == 16 ? 1u : 0u;

    public RmlFontMetrics GetMetrics(nuint face) => new(16, 12, 4, 16, 8, 2, 1);

    public int MeasureText(in RmlTextRun run, int previousCharacter) => Advance(run.Text);

    public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes)
    {
        int x = 0;
        foreach (char c in run.Text)
        {
            if (c >= '!' && c <= '~')
            {
                Vector2 p = style.Baseline + new Vector2(x, -12);
                RmlVertex[] vertices =
                [
                    new(p, style.Color, new(0, 0)),
                    new(p + new Vector2(7, 0), style.Color, new(1, 0)),
                    new(p + new Vector2(7, 12), style.Color, new(1, 1)),
                    new(p + new Vector2(0, 12), style.Color, new(0, 1))
                ];
                meshes.AddWithAtlas(vertices, [0, 1, 2, 0, 2, 3], Atlas);
            }
            x += 8;
        }
        return x;
    }

    private static int Advance(string text) => text.Length * 8;
}
```

Create the session with `RmlUi.CreateBuilder().WithRenderer(new AtlasRenderer(graphics)).WithFontEngine(new BoxFont()).Build()` and style text with `font-family: Box` and `font-size: 16px`. This example resolves a built-in face and uses an atlas generated from pixels instead of registering font files.

During `GenerateText`, use `meshes.Renderer` to select resources for the current context's backend. A session can share the same font engine across contexts with different renderers. The value can be null for a session without an associated backend. Submit glyphs through the writer so RmlUi can cache and release the resulting geometry.

`RmlGlyphAtlas` copies its pixels. Reuse an instance across lines and frames to use the same texture. RmlUi uploads it on demand through `GenerateTexture`, caches one texture per render manager, and releases uploaded handles through `ReleaseTexture`. Releasing renderer textures allows a later draw to upload the atlas again. Releasing font resources or shutting down the session drops the native atlas sources. The managed atlas can still be reused after a font-resource release. For atlas changes, make a replacement atlas and change the corresponding face version. Previous atlas sources stay cached until font-resource release or shutdown.

For source-backed textures or untextured triangles, use `RmlMeshWriter.Add`. Each mesh submission copies the vertex and index spans before returning. The writer is only valid during `GenerateText`.

### Transfer renderer textures and capture layers

Pass a reusable `RmlGlyphTexture` to `RmlMeshWriter.AddWithTexture`. Its factory runs on the render thread when RmlUi samples the texture for the first time on a renderer. The factory receives that renderer and can transfer a fresh, nonzero texture handle with positive dimensions. The handle must belong to the supplied renderer. After the transfer, RmlUi releases the handle through the same renderer. Returning a zero handle or throwing leaves the source available for a later draw. A failed sample uses the upstream empty texture handle for that draw, and callback exceptions surface when rendering returns. A factory that returns an invalid handle or dimensions retains responsibility for any resource it allocated.

`RmlGlyphTexture.CaptureLayer()` creates a source that captures the current layer, cropped to its scissor rectangle. Use it with a renderer that supports `SaveLayerAsTexture` and draw with a nonempty clip. Some renderers require an offscreen layer. The capture occurs when the texture is first sampled, so it contains draws already recorded on that layer. Each source caches a single capture per renderer. Call `ReleaseTextures` to let a later draw rebuild the texture or capture. A fresh texture source plus a new face version can select a new capture without resetting other textures.

## Applying native font effects

For inspection outside the glyph callbacks, use `TryGetFontEffects` on an `RmlParsedProperty`. To inspect an element's resolved list, get the parsed value with `element.TryGetParsedStyleProperty(RmlPropertyId.FontEffect, out var property)` and dispose the returned property when finished. The summaries preserve RmlUi's back-to-front order and include the fingerprint, color, layer, and unique-texture requirement. They are copied from the instantiated effects and remain usable after the property and session are disposed.

During `GenerateText`, read the borrowed `RmlMeshWriter.FontEffects` span. For each rasterized glyph, create a `RmlGlyphBitmap` over tightly packed A8 coverage or premultiplied RGBA8 bytes. `MeasureGlyphEffect` calls the selected native effect and returns bounds in local pixels relative to the glyph baseline. Add the glyph cursor position to the returned origin when placing the quad. A null result omits the effect for that glyph.

If the placement uses the base texture, keep the atlas region of the original glyph and place it at the returned origin. For a unique texture, call `GenerateGlyphEffectTexture` with that placement and a destination of exactly `Width * Height * 4` bytes. The buffer starts clear and receives packed, premultiplied RGBA8 without row padding. Keep the input and destination separate. The bridge checks the measurements again before generating pixels and accepts dimensions up to 4096 pixels per side. To rasterize directly into a shared atlas, pass a span starting at the glyph rectangle's top-left pixel and the atlas row stride in bytes. The buffer must reach the end of the final glyph row. Only the glyph's active row bytes are cleared and written. Submit the finished atlas with `AddWithAtlas`.

Submit back-layer effects before the base glyph and front-layer effects after it. Use the effect's straight-alpha color with `RmlTextStyle.Opacity` when computing premultiplied vertex colors. Use the base glyph's style color as supplied. Its premultiplied channels already include opacity. Native built-in effects and effects installed through `RegisterFontEffectInstancer` use the same evaluation path. Effect lists are borrowed by managed code for one `GenerateText` call. The native engine retains the configurations until font-resource release or shutdown. The native `text()` decorator supplies an empty effect list.

The engine supplies the glyph rasterization, layer order, and atlas packing. The mesh writer accepts generated atlas pixels, renderer texture source names, transferred texture handles, and scoped layer captures. Native effect objects remain private.
