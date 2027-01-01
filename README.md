# RmlUiSharp

![RmlUiSharp package icon](docs/packaging/icon.png)

[![Verify and package](https://github.com/ShadowNineX/RmlUiSharp/actions/workflows/verify.yml/badge.svg?branch=main)](https://github.com/ShadowNineX/RmlUiSharp/actions/workflows/verify.yml)

RmlUiSharp brings [RmlUi 6.3](https://github.com/mikke89/RmlUi/tree/6.3) to C# applications and games targeting .NET 10 or .NET 11. Write views in RML, style them with RCSS, and connect them to C# through DOM events or data binding. Your application owns the window, graphics device, input and frame loop.

The core package includes the managed API, a native bridge, RmlUi and FreeType. Download the `packages` artifact from a successful [CI run](https://github.com/ShadowNineX/RmlUiSharp/actions/workflows/verify.yml). The combined artifact includes these native targets.

| Operating system | Runtime identifiers |
| --- | --- |
| Windows | `win-x64` |
| Linux | `linux-x64`, `linux-arm64` |
| macOS | `osx-x64`, `osx-arm64` |

See the [application requirements](docs/getting-started.md#application-requirements) for native prerequisites and backend limits. Rust, CMake and a C++ toolchain are needed for source builds. The [coverage inventory](docs/coverage.md) tracks which parts of the RmlUi 6.3 API and renderers are available.

## Run your first document

Download and extract the `packages` artifact. Create a console project outside the repository so it uses your application's SDK and build settings. Choose `net10.0` or `net11.0` according to your installed SDK.

```sh
dotnet new console -f net10.0 -o RmlUiDemo
cd RmlUiDemo
```

[Configure your local feed](docs/building.md#install-preview-packages), then add the core package. Replace the example preview version with the one in your artifact's `.nupkg` filenames.

```sh
dotnet package add RmlUiSharp --version 0.1.2-preview
```

Replace `Program.cs` with this example. It loads a document and dispatches a click in a headless session.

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

Run `dotnet run`. The console prints `Cleared for takeoff`. To render pixels, try the [SkiaSharp example](docs/getting-started.md#render-to-a-png) or [choose a backend](docs/rendering.md) for your application's graphics API.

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

The NuGet.org preview includes the core bindings, renderers and extensions at one matching version. Install the core package and any optional packages you need with the exact same version. You can also implement `IRmlRenderBackend` in your application and register it with `WithRenderer`. A single session can [use different renderers for different contexts](docs/rendering.md#using-multiple-renderers). [Combined CI artifacts](docs/building.md#install-preview-packages) are also available for builds from a specific revision.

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
| [RmlUiSharp.Lua](docs/lua.md) | Lua 5.4 scripting through `WithLua()`, with compiled chunks and typed calls. Use exactly one interpreter package. Choose `RmlUiSharp.Lua51`, `.Lua52`, `.Lua53`, `.Lua55` or `.LuaJit` to target another interpreter. |

## Learn the API

- [Loading files, memory and streams](docs/getting-started.md) covers relative URLs, virtual files, lifetime and exceptions.
- [Fonts](docs/fonts.md) covers font files, byte spans, embedded resources and a custom C# font engine.
- [Rendering](docs/rendering.md) compares backend capabilities and describes the custom renderer contract.
- [DOM, events and input](docs/dom-and-events.md), [text input and IME](docs/text-input.md), [forms and controls](docs/controls.md) and [data binding](docs/data-binding.md) show how to connect an application to RML.
- [Stylesheet loading and inspection](docs/stylesheets.md) shows how to share rules across documents and inspect active styles, keyframes, sprites and effects.
- [Element inspection](docs/element-inspection.md), [typed attributes](docs/attributes.md), [styles](docs/styles.md), [layout](docs/layout.md), [animation](docs/animation.md), [hit testing](docs/hit-testing.md) and [scrolling and focus](docs/scrolling.md) cover individual elements.
- [C# plugins](docs/plugins.md) covers native notifications for contexts, documents, elements and data models.
- [Building, tests and packaging](docs/building.md) explains the native build and clean-consumer checks.

## License

RmlUiSharp is available under the [MIT License](LICENSE). Bundled dependencies retain their own licenses.

See the [license notices](licenses/) for RmlUi, cxx and FreeType and [additional notices](licenses/optional/) for optional components. Portions of this software are copyright © 2026 The FreeType Project (https://freetype.org). All rights reserved.
