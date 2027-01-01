# Loading and running documents

Start with the [headless console example](../README.md#run-your-first-document) to check package loading and events. Add a renderer when the application is ready to draw. Configure [extensions](extensions.md), a custom font engine or file and system interfaces on the builder before calling `Build()`.

## Application requirements

- Use the .NET 10 or .NET 11 SDK to build an application and the corresponding runtime for a framework-dependent deployment.
- Publish for one of the [runtime identifiers in the combined package artifact](../README.md#rmluisharp). A package built on your machine normally contains only that machine's native assets. This matters when your development machine and target machine have different architectures.
- On Windows x64, the core native libraries require the Microsoft Visual C++ v14 runtime. Install the x64 redistributable on the target machine if it is missing. [Microsoft Visual C++ Redistributable downloads](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist)
- The Linux builds use glibc and the platform C++ runtime. The CI Linux runners use Ubuntu 24.04. Validate native library loading on your distribution and version before shipping.
- Choose one renderer for your graphics API, then follow its [backend requirements](rendering.md). Direct3D 11 and 12 require Windows. The MonoGame adapter expects your project to supply a compatible DesktopGL or WindowsDX runtime. SkiaSharp can render on a CPU surface. The GPU backends require a compatible host graphics device or context.

A self-contained .NET publish includes the .NET runtime. The target still needs the operating-system libraries and any graphics dependencies used by your backend. For a Windows x64 framework-dependent deployment, run the following command and test the output on the target system.

```sh
dotnet publish -c Release -r win-x64 --self-contained false
```

If startup reports `DllNotFoundException`, check the process architecture, the published native libraries and their system dependencies. An incompatible callback ABI error means the native bridge and managed assembly came from different builds. Restore the complete set from one artifact in a fresh package cache. [Preview package setup](building.md#install-preview-packages)

## Render to a PNG

After completing the console example, [configure your local feed and NuGet.org](building.md#install-preview-packages). Add `RmlUiSharp.SkiaSharp` using the same preview version as your core package.

```sh
dotnet package add RmlUiSharp.SkiaSharp --version 0.1.0-preview.123456.1
```

Replace `Program.cs` with the following code and run `dotnet run`. This draws a blue panel into `preview.png` in the working directory. Load a font with `ui.LoadFont` before rendering text in your own document. See the [SkiaSharp guide](skiasharp.md) for canvas and snapshot ownership.

```csharp
using RmlUiSharp;
using RmlUiSharp.SkiaSharp;
using SkiaSharp;

using var bitmap = new SKBitmap(320, 180, SKColorType.Rgba8888, SKAlphaType.Premul);
using var renderer = SkiaRenderer.FromBitmap(bitmap);
using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
using var context = ui.CreateContext("preview", bitmap.Width, bitmap.Height);
using var document = context.LoadDocumentFromMemory("""
    <rml>
      <head><style>body { margin: 0; width: 320px; height: 180px; background-color: #2563eb; }</style></head>
      <body></body>
    </rml>
    """).Show();

renderer.Canvas.Clear(SKColors.Transparent);
context.Update().Render();
using var image = SKImage.FromBitmap(bitmap);
using var png = image.Encode(SKEncodedImageFormat.Png, 100);
using var output = File.Create("preview.png");
png.SaveTo(output);
```

## Choose a source

These examples assume a session called `ui` and a context created with `using var context = ui.CreateContext("main", 1280, 720);`.

| Input | Call | Native entry point |
| --- | --- | --- |
| Local file, relative or absolute | `context.LoadDocument("views/menu.rml")` | `Context::LoadDocument(const String&)` |
| File information | `context.LoadDocument(new FileInfo("views/menu.rml"))` | Same path overload, using the full name |
| Custom or file stream | `context.LoadDocument(stream, "views/menu.rml")` | `Context::LoadDocument(Stream*)` |
| RML string | `context.LoadDocumentFromMemory(markup, "views/menu.rml")` | `Context::LoadDocumentFromMemory` |
| UTF-8 bytes, span or memory slice | `context.LoadDocumentFromMemory(bytes, "views/menu.rml")` | `Context::LoadDocument(Stream*)` with a borrowed `StreamMemory` |
| Empty document | `context.CreateDocument()` | `Context::CreateDocument` |

The path overload opens the file through RmlUi's file interface. `LoadFile(path)` is an alias. A string passed to `LoadDocument` always names a file. Use `LoadDocumentFromMemory` to parse a string as markup.

RmlUi 6.3's [XML parser](https://github.com/mikke89/RmlUi/blob/6.3/Source/Core/BaseXMLParser.cpp) asks for the length and reads the whole source into its parser buffer. Seekable .NET streams feed that buffer directly from their current position. Only forward-only streams need an extra buffer to supply length and seeking. Input streams passed to `LoadDocument` remain open and are consumed synchronously. A `FileStream` provides its name by default.

For an RML entry in a shared stream, call `context.LoadDocument(stream, sourceUrl: null, byteCount: entryLength)`. This reads one segment from the current cursor and leaves subsequent bytes unread. Use an explicit `sourceUrl` if the entry has its own resource directory.

Use a source URL containing the document filename for resources referenced by relative path. Include a `<head>` element because RmlUi records the document source while processing the header. Reloading a stylesheet requires access to the original source again.

```csharp
using var menu = context.LoadDocumentFromMemory("""
    <rml>
      <head><link type="text/rcss" href="menu.rcss"/></head>
      <body id="menu"><button id="play">Play</button></body>
    </rml>
    """, "views/menu.rml").Show();
menu["play"].SetClass("primary").SetText("Start");
context.Update();
```

`context.GetDocument("menu")` uses the body's ID. `GetDocument(index)` uses stack order. `DocumentCount` includes hidden documents. Use `PullToFront()` and `PushToBack()` to reorder, `Hide()` to retain the document, and `Close()` or `UnloadAllDocuments()` to invalidate managed references. Native destruction is deferred until the next context update.

## Virtual files and host services

```csharp
using RmlUiSharp;

var files = new Dictionary<string, byte[]>
{
    ["views/main.rml"] = """
        <rml><head><link type="text/rcss" href="theme.rcss"/></head>
        <body><div id="panel"/></body></rml>
        """u8.ToArray(),
    ["views/theme.rcss"] = "#panel { display:block; width:80px; }"u8.ToArray()
};

using var ui = RmlUi.CreateBuilder()
    .WithFileInterface(path => files.TryGetValue(path, out var data)
        ? new MemoryStream(data, writable: false) : null)
    .Build();
using var context = ui.CreateContext("main", 640, 480);
using var panel = context.LoadDocument("views/main.rml").Show();
context.Update();
Console.WriteLine(panel["panel"].Bounds.Width);
```

The file opener transfers ownership of each returned stream. Return a fresh stream per call and null for a missing asset. This hook replaces native filesystem access for RmlUi file requests. Some renderers use their own image decoder or a host callback. Check the [backend guide](rendering.md) before relying on image resolution. Use `WithSystemInterface` and implement `IRmlSystemInterface` to control the clock, logging, translation, URL joining, cursor, clipboard or on-screen keyboard. Optional members have defaults.

## Frame loop and lifetime

Use `RmlUi.RegisterContextInstancer` before creating contexts to observe native construction. Its factory receives the requested name and whether RmlUi will supply a text-input handler. Return a release action for managed resources tied to that context, or return null to use ordinary construction without a release callback. RmlUi assigns dimensions after the factory returns. Factory and release callbacks run on the session thread and cannot call back into RmlUi.

Use `ReplaceContextInstancer` to change the factory for future contexts. Previously created contexts keep their original release actions.

1. Keep one process-wide session on its creating thread. Queue work from other threads for that thread to apply. Configure fonts before showing text.
2. Forward input in drawable pixel coordinates. Call `Resize` when dimensions change and `SetScale` for the density-independent pixel ratio.
3. Call `context.Update()`, then `context.Render()` inside the backend's frame boundaries. A headless context can update but cannot render.
4. Dispose documents and contexts before the session. Keep the renderer, device and callback providers alive through shutdown. Follow the GPU backend's synchronization requirements.

## Handling failures

| Condition | Managed behavior |
| --- | --- |
| Null argument, invalid name, unreadable stream, unsupported argument value | `ArgumentNullException`, `ArgumentException` or `ArgumentOutOfRangeException` with the offending parameter |
| Disposed session, document or context | `ObjectDisposedException` |
| Wrong thread, recursive native call, rendering without a renderer | `InvalidOperationException` |
| RmlUi rejects a resource or operation | `RmlException` with the native diagnostic |
| A caller's stream, decoder, font engine or service throws | Original exception propagated after the native call returns |
| A selector has no match | `Query` and `GetById` return null. The indexer throws `KeyNotFoundException`. |

RmlUi may log recoverable markup errors and return a document. Inspect `IRmlSystemInterface.LogMessage` for those diagnostics. Keep native callbacks synchronous and avoid re-entering the UI. Post work to the owning thread when a native callback needs to trigger another UI operation. Deferred [managed event handlers](dom-and-events.md) can edit the DOM after native dispatch returns.
