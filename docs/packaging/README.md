# RmlUiSharp packages

RmlUiSharp brings RmlUi 6.3 to C# applications and games targeting .NET 10 or .NET 11. Use RML for views, RCSS for style, and C# for UI behavior, data binding, and host integration. The core package runs headless or receives a renderer from the application.

## Install a preview

The public preview includes the core `RmlUiSharp` bindings, renderers and extensions at one matching version. Implement `IRmlRenderBackend` and register it with `RmlUi.CreateBuilder().WithRenderer(renderer).Build()` to use your own renderer, or install one of the optional packages.

```sh
dotnet package add RmlUiSharp --version 0.1.1-preview
```

Install optional packages from NuGet.org with the same version, for example `RmlUiSharp.Vulkan`, `RmlUiSharp.Svg` or `RmlUiSharp.SkiaSharp`.

### Install from CI

Extract the `packages` artifact from a successful [Verify and package run](https://github.com/ShadowNineX/RmlUiSharp/actions/workflows/verify.yml). Add the extracted directory as a local NuGet feed, then reference the version shown in the package filenames. Reference core, renderers, and extensions at the same version from the same feed. The combined artifact includes Windows x64, Linux x64 and arm64, and macOS x64 and arm64. A package built on your machine normally includes only that machine's native assets. [Configure a local feed](https://github.com/ShadowNineX/RmlUiSharp/blob/main/docs/building.md#install-preview-packages)

Run this in your application project directory. Replace `VERSION` with the version in the filename and use the directory containing the extracted `.nupkg` files.

```sh
dotnet package add RmlUiSharp --version VERSION --source "path/to/packages"
```

For a feed containing several previews, pin the same exact version for core and each optional package. For example, use `Version="[0.1.1-preview.123456.1]"` in the package reference and replace the example with the version you downloaded.

## Start a session

```csharp
using RmlUiSharp;

using var ui = RmlUi.Create();
using var context = ui.CreateContext("main", 800, 600);
using var document = context.LoadDocumentFromMemory("<rml><body><p id='status'>Waiting</p></body></rml>").Show();
document["status"].SetText("Ready");
context.Update();
Console.WriteLine(document["status"].InnerRml);
```

The console prints `Ready`. Call `Update` on the session's creating thread. For onscreen output, configure the renderer before creating contexts and call `Render` within the host's frame loop. Windows x64 requires the x64 Microsoft Visual C++ v14 runtime. Try the [first-frame PNG example](https://github.com/ShadowNineX/RmlUiSharp/blob/main/docs/getting-started.md#render-to-a-png) or follow the [renderer selection guide](https://github.com/ShadowNineX/RmlUiSharp/blob/main/docs/rendering.md).

- [Data binding and generated C# models](https://github.com/ShadowNineX/RmlUiSharp/blob/main/docs/data-binding.md)
- [Lua scripting and interpreter selection](https://github.com/ShadowNineX/RmlUiSharp/blob/main/docs/lua.md)
- [RmlUi 6.3 coverage inventory](https://github.com/ShadowNineX/RmlUiSharp/blob/main/docs/coverage.md)
- [Repository and samples](https://github.com/ShadowNineX/RmlUiSharp)
- [Issue tracker](https://github.com/ShadowNineX/RmlUiSharp/issues)

RmlUiSharp is available under the [MIT License](https://github.com/ShadowNineX/RmlUiSharp/blob/main/LICENSE). Bundled dependencies retain their own licenses. The repository and packages include the applicable [third-party notices](https://github.com/ShadowNineX/RmlUiSharp/tree/main/licenses).

Portions of this software are copyright © 2026 The FreeType Project (https://freetype.org). All rights reserved.
