# RmlUiSharp

[![Verify and package](https://github.com/ShadowNineX/RmlUiSharp/actions/workflows/verify.yml/badge.svg?branch=main)](https://github.com/ShadowNineX/RmlUiSharp/actions/workflows/verify.yml)

Use [RmlUi 6.3](https://github.com/mikke89/RmlUi/tree/6.3) to build game and application interfaces in C#. Write the document in RML, style it with RCSS, and run layout, input and rendering from your own frame loop. RmlUiSharp targets **.NET 11** and also ships a **.NET 10** assembly.

The core package includes the managed API, a native `rmlui-rs` bridge built with [cxx](https://github.com/dtolnay/cxx), RmlUi and FreeType. A package consumer needs only the matching .NET runtime and a supported native platform. Rust, CMake and a C++ compiler are for source builds.

**Development status** · Build locally or download the `packages` artifact from a successful [CI run](https://github.com/ShadowNineX/RmlUiSharp/actions/workflows/verify.yml). The [coverage inventory](docs/coverage.md) tracks the outstanding C++ APIs and renderer features. Check the available runtime identifiers in your build before distributing an application.

## Try it

Use the [build guide](docs/building.md) to create a local feed, or point the following command at a folder of prebuilt packages. Before installing a preview artifact, [set a separate NuGet cache for that snapshot](docs/building.md#install-preview-packages). Run the install command in your application directory.

```sh
dotnet package add RmlUiSharp --version 0.1.0 --source /path/to/artifacts/packages
```

This console example loads a document, updates the DOM, and runs an event handler without a window or graphics device.

```csharp
using RmlUiSharp;

using var ui = RmlUi.Create();
using var context = ui.CreateContext("menu", 1280, 720);
using var document = context.LoadDocumentFromMemory("""
    <rml>
      <head><title>Flight deck</title></head>
      <body><button id="ready">Ready</button></body>
    </rml>
    """).Show();

using var click = document["ready"].Subscribe("click", e => document.Title = "Cleared for takeoff");
context.Update();
document["ready"].Click();
Console.WriteLine(document.Title);
```

For a visible interface, choose a renderer and load a font. The following example renders one frame to a Skia bitmap using `RmlUiSharp.SkiaSharp`, an existing font and your own `menu.rml`. Keep the renderer alive until after you dispose the UI.

```csharp
using RmlUiSharp;
using RmlUiSharp.SkiaSharp;
using SkiaSharp;

using var bitmap = new SKBitmap(1280, 720);
using var renderer = SkiaRenderer.FromBitmap(bitmap);
using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
ui.LoadFont("assets/regular.ttf", "menu");
using var context = ui.CreateContext("menu", bitmap.Width, bitmap.Height);
using var document = context.LoadDocument("assets/menu.rml").Show();
renderer.Canvas.Clear(SKColors.Transparent);
context.Update().Render();
```

## Work with a C# view model

Install the core package and declare a partial class. The included Roslyn generator implements the marked partial properties and their change notifications. `LoadView` registers the model, loads your RML and connects its event handlers. Disposing the view releases all three.

```csharp
using RmlUiSharp;

using var ui = RmlUi.Create();
using var context = ui.CreateContext("main", 800, 600);
using var view = context.LoadView("menu.rml", new Menu()).Show();
context.Update();
view.Document["ready"].Click();
context.Update();
Console.WriteLine(view.ViewModel.Status); // Ready

[RmlModel("menu")]
public sealed partial class Menu
{
    [RmlBind] public partial string Status { get; private set; } = "Waiting";

    [RmlOn("click", "#ready")]
    public void Ready() => Status = "Ready";
}
```

Save this as `menu.rml` in the working directory.

```xml
<rml>
  <body data-model="menu">
    <button id="ready">Ready</button>
    <p>{{status}}</p>
  </body>
</rml>
```

See [data binding](docs/data-binding.md) for two-way input, [observable collections of objects](docs/data-binding.md#collections-of-objects), commands and transforms, and [event attributes](docs/event-attributes.md) for selector matching. The fluent API remains available for dynamic documents.

## Choose packages

Install only the renderers and extensions you use. A single session can [use different renderers for different contexts](docs/rendering.md#using-multiple-renderers). Each optional package references `RmlUiSharp`. Use matching package versions.

| Package | What it provides |
| --- | --- |
| `RmlUiSharp` | Documents, layout, DOM, events, input, data models, debugger, font engine and renderer contracts |
| [RmlUiSharp.Vulkan](docs/vulkan.md) | Draws into your Vulkan render pass with your device and command buffer, including offscreen layers and filters |
| [RmlUiSharp.SkiaSharp](docs/skiasharp.md) | Canvas rendering, including offscreen and CPU surfaces |
| [RmlUiSharp.Direct3D12](docs/direct3d12.md) | Host-controlled D3D12 command recording with optional layers and filters on Windows |
| [RmlUiSharp.MonoGame](docs/monogame.md) | MonoGame graphics and input integration with a [DesktopGL sample](samples/MonoGameDemo/Program.cs) |
| [RmlUiSharp.OpenGL](docs/opengl.md) | Upstream OpenGL 2 and OpenGL 3 renderers in a host GL context |
| [RmlUiSharp.Direct3D11](docs/direct3d11.md) | Upstream Direct3D 11 renderer on Windows |
| [RmlUiSharp.SdlGpu](docs/sdlgpu.md) | SDL GPU renderer with SDL3 image loading and opt-in stencil masks, layers and built-in filters |
| [RmlUiSharp.Svg](docs/extensions.md) | SVG documents and elements through `WithSvg()` |
| [RmlUiSharp.Lottie](docs/extensions.md) | JSON animations through `WithLottie()` |
| [RmlUiSharp.Lua](docs/lua.md) | Lua 5.4 scripting through `WithLua()`, with compiled chunks and typed calls. Choose `RmlUiSharp.Lua51`, `.Lua52`, `.Lua53`, `.Lua55` or `.LuaJit` for other interpreters. |

## Learn the API

- [Loading files, memory and streams](docs/getting-started.md) covers relative URLs, virtual files, lifetime and exceptions.
- [Fonts](docs/fonts.md) covers font files, byte spans, embedded resources and a custom C# font engine.
- [Rendering](docs/rendering.md) compares backend capabilities and describes the custom renderer contract.
- [DOM, events and input](docs/dom-and-events.md), [text input and IME](docs/text-input.md), [forms and controls](docs/controls.md) and [data binding](docs/data-binding.md) show how to connect an application to RML.
- [Stylesheet loading and inspection](docs/stylesheets.md) shows how to share rules across documents and inspect active styles, keyframes, sprites and effects.
- [Element inspection](docs/element-inspection.md), [typed attributes](docs/attributes.md), [styles](docs/styles.md), [layout](docs/layout.md), [animation](docs/animation.md), [hit testing](docs/hit-testing.md) and [scrolling and focus](docs/scrolling.md) cover individual elements.
- [C# plugins](docs/plugins.md) covers native notifications for contexts, documents, elements and data models.
- [Building, tests and packaging](docs/building.md) explains the native build and clean-consumer checks.

## Third-party software

See the [license notices](licenses/) for RmlUi, cxx and FreeType and [additional notices](licenses/optional/) for optional components. Portions of this software are copyright © 2026 The FreeType Project (https://freetype.org). All rights reserved.
