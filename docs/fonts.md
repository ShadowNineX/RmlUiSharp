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

RmlUi [requires memory fonts to survive shutdown](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Core.h). The bridge retains a native copy through shutdown. Release, overwrite or return your managed buffer to a pool immediately after `LoadFont` returns. Seekable streams read directly into that native storage. Forward-only streams use a temporary buffer. No temporary file is needed.

Omit `family` to use the face metadata with the default engine. Supply a family name when overriding style. Set `faceIndex` for a collection, `weight` to select a weight, and `fallback: true` for missing characters. Use the same family in RCSS, for example `body { font-family: Inter; font-size: 16px; }`. The renderer must support generated textures for FreeType glyph atlases. `ReleaseFontResources()` clears font caches and retains the registered faces.

## Custom engine

`WithFontEngine` replaces the default engine for the entire session. The engine owns its face and effect handles, with zero meaning no match. `LoadFontFace` receives either a path or borrowed bytes. Copy bytes that must outlive the callback. For debugger text, load the normal and italic faces supplied from memory under the `rmlui-debugger-font` family. `ResolveFace` supplies a handle for a family, style, weight and size. Provide matching metrics, measurement and geometry. Each call to `GenerateText` supplies one line. The line's text color is premultiplied and already includes opacity. Apply the separate opacity to font effects when generating their meshes.

Handle the language, direction, kerning, letter spacing, previous Unicode scalar, fallbacks, and effects according to your engine's capabilities. `PrepareEffects` receives ordered summaries containing the effect fingerprint, straight-alpha color, and layer. A replacement engine supplies its own effect rendering. The managed `RegisterFontEffectInstancer` API can provide glyph metrics and atlas texels to the default FreeType pipeline. Replacement engines receive summaries for those effects as well.

Change the face version when RmlUi must rebuild cached geometry. After `ReleaseFontResources()` or `ReleaseRenderManagers()`, return fresh face and effect handles for new requests. A `GenerateText` exception discards the meshes from that call, propagates to the render caller, and invalidates the affected face's geometry for retry. Earlier successful glyph calls can still draw during that frame. Font and renderer callbacks must not re-enter RmlUi.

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
        family == "Box" && style == RmlFontStyle.Normal && size == 16 ? 1u : 0u;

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

`RmlGlyphAtlas` copies its pixels. Reuse an instance across lines and frames to use the same texture. RmlUi uploads it on demand through `GenerateTexture`, caches one texture per render manager, and releases uploaded handles through `ReleaseTexture`. Releasing renderer textures allows a later draw to upload the atlas again. Releasing font resources or shutting down the session drops the native atlas sources. The managed atlas can still be reused after a font-resource release. For atlas changes, make a replacement atlas and change the corresponding face version. Previous atlas sources stay cached until font-resource release or shutdown.

For source-backed textures or untextured triangles, use `RmlMeshWriter.Add`. Both mesh writers copy the vertex and index spans before returning. The writer is only valid during `GenerateText`.
