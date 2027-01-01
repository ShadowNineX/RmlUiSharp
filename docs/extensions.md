# Optional SVG, Lottie and Lua support

Choose a package for each feature. The core library has no dependency on the plugins. Each package ships its own native module and shares the same engine as the core. Reference matching versions, then enable the features on the builder before creating a context.

| NuGet package | Builder call | Native dependency |
| --- | --- | --- |
| `RmlUiSharp.Svg` | `WithSvg()` | LunaSVG 3.5.0 with PlutoVG |
| `RmlUiSharp.Lottie` | `WithLottie()` | rlottie `ea06d2f29ba01b8d06c00a838d107f5e484ae59b` |
| `RmlUiSharp.Lua` | `WithLua()` | Lua 5.4.9 or a [different interpreter package](lua.md) |

```csharp
using RmlUiSharp;

using var ui = RmlUi.CreateBuilder()
    .WithRenderer(renderer)
    .WithSvg()
    .WithLottie()
    .Build();

using var context = ui.CreateContext("hud", 640, 480);
using var document = context.LoadDocumentFromMemory("""
    <rml>
      <head><title>HUD</title></head>
      <body>
        <svg id="icon" xmlns="http://www.w3.org/2000/svg" width="32" height="32">
          <rect x="0" y="0" width="32" height="32" fill="#ff0000"/>
        </svg>
        <lottie src="spinner.json" style="display:block;width:32px;height:32px"/>
      </body>
    </rml>
    """, "assets/hud.rml").Show();
context.Update().Render();
```

Provide `assets/spinner.json` or resolve it through the file interface. Both elements need a renderer supporting generated textures. Update and render the context while the animation is playing. Repeated builder calls register a plugin only once.

For on-demand rendering, a visible Lottie animation requests its next displayed frame through `context.NextUpdateDelay`. RmlUiSharp corrects the RmlUi 6.3 scheduler to use rlottie's frame boundaries, including the loop restart.

After changing `src` on an attached element, call `EnsureSvgSourceLoaded()` or `EnsureLottieSourceLoaded()` to load the new source immediately. The corresponding plugin must be enabled for the session. External SVG files and Lottie JSON use the session file interface, and missing or invalid content is reported through the native log.

If the animation JSON changes at the same path, assign `src` again and call `EnsureLottieSourceLoaded()` to read the updated bytes. Calling `EnsureLottieSourceLoaded()` on a current source reuses the loaded animation.

`WithLottie()` uses rlottie's disk loader for external raster images. To load PNG or JPEG assets from the session's managed file provider, register Lottie with `WithLottie(useFileInterfaceForExternalImages: true)` and configure `WithFileSystem` or `WithFileInterface` before building the session. The first Lottie registration determines the loading mode. Image paths for the managed provider use UTF-8 and are relative to the document's resource directory. A missing image from the provider stays missing. Embedded images are decoded from the animation JSON.

For mixed element types, use `TryEnsureSvgSourceLoaded()` or `TryEnsureLottieSourceLoaded()`. They return false without file access when the plugin is disabled, the native type differs or the element has left the context tree. This includes documents closed by Lua before the next update. A true result means the native method ran, even if the source was already current or parsing failed. Disposed handles and file interface exceptions still throw.

Use `TryGetInlineSvg` and `TrySetInlineSvg` to edit the XML inside an attached SVG. Both return false for a nonempty `src`, a detached element, another native type or a disabled SVG plugin. Checking the source never opens the file. An empty inline SVG reads successfully with an empty string. The setter keeps the outer attributes and reports whether the native setter ran. Check the native log for parsing errors.

```csharp
var icon = document["icon"];
if (icon.TryGetInlineSvg(out var original))
{
    icon.TrySetInlineSvg("""<circle cx="16" cy="16" r="12" fill="#00ff00"/>""");
    context.Update().Render();
    icon.TrySetInlineSvg(original);
}
```

**Lua executes code in your process.** Enable `WithLua()` only for documents and scripts you trust. The built-in Lua environment opens standard libraries and provides access to the host system. Referencing the package alone does not enable scripting. With the plugin enabled, inline event code such as `onclick="document.title = 'updated'"` executes during native event dispatch. This differs from a managed `Subscribe` callback delivered after dispatch.

For contributors, the default Cargo feature set produces separate libraries for all plugins so each can be packaged independently. A minimal native source build uses `cargo build --locked --release --no-default-features --manifest-path native/rmlui-rs/Cargo.toml`. Add `--features svg,lottie` to build just those two plugins alongside core. The full solution expects all modules. See [building](building.md) and [third-party notices](../licenses/optional/).
