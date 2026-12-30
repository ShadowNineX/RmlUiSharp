# Loading and running documents

Install the core package from your [prebuilt feed](building.md). `RmlUi.Create()` gives you a headless session. For an application, construct your graphics backend first and pass it to `RmlUi.CreateBuilder().WithRenderer(renderer).Build()`. Add any [plugins](extensions.md), custom font engine or file and system interfaces to that builder before calling `Build()`.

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

1. Keep one process-wide session on its creating thread. Configure fonts before showing text.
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

RmlUi may log recoverable markup errors and return a document. Inspect `IRmlSystemInterface.LogMessage` for those diagnostics. Keep native callbacks synchronous and avoid re-entering the UI. Deferred [event handlers](dom-and-events.md) can edit the DOM.
