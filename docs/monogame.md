# MonoGame integration

`RmlUiSharp.MonoGame` draws RmlUi into the current render target of a host-owned `GraphicsDevice`. The adapter compiles against MonoGame DesktopGL 3.8.6.1 as a private dependency. Your game references its own MonoGame runtime. The sample uses DesktopGL. Device tests also cover WindowsDX 3.8.6.1 with the HiDef graphics profile.

```csharp
using RmlUiSharp;
using RmlUiSharp.MonoGame;
using Microsoft.Xna.Framework.Input;

// Create these after the GraphicsDevice is initialized.
var renderer = new MonoGameRenderer(GraphicsDevice);
var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
var context = ui.CreateContext("main", GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
var input = new MonoGameInput(context);

// In Update on the same thread
input.Update(Mouse.GetState(), Keyboard.GetState());
context.Update();

// In Draw after selecting the render target and viewport
context.Render();
```

Load a font and a document before rendering. Forward text from `GameWindow.TextInput` through `input.TextInput`. Combine UTF-16 surrogate pairs before forwarding and omit control characters already handled as keys. Call `MouseLeave` when the pointer leaves the window. Resize the context when the viewport changes. Polling forwards supported key and button transitions, mouse motion and wheel changes. It does not generate operating system key repeat or capture transitions that happen entirely between polls. The first update establishes a baseline. Pointer coordinates must be converted to the context coordinate space by the host if the viewport is offset or scaled.

The adapter forwards both extra mouse buttons as indices 3 and 4. It maps supported MonoGame keys to RmlUi identifiers, including function, keypad, OEM, browser and media keys. MonoGame's Windows-named GUI keys map to RmlUi Meta keys, consistent with the SDL backend. Caps Lock and Num Lock come from `KeyboardState`. MonoGame does not expose a Scroll Lock state there, so use the `Update` overload with a host-supplied Boolean when it is available.

Dispose documents and contexts, then the session, then the renderer. The device remains owned by the game. Textures loaded from streams are decoded and premultiplied by the renderer. Generated textures use premultiplied RGBA8 bytes. The renderer restores blend, depth, rasterizer, sampler, texture, scissor and index buffer state after each draw. MonoGame does not expose getters for all active shaders and vertex bindings, so reapply the game's effect and vertex bindings after rendering the UI. Do not dispose or use the renderer on another thread during the session.

The renderer supports triangles, textures, rectangular scissor and transforms. Textured geometry uses bilinear sampling with wrapping on both axes, including RCSS whole-image decorators with `repeat`, `repeat-x` or `repeat-y`. To enable stencil clip masks, construct it with `new MonoGameRenderer(GraphicsDevice, enableStencilClipMask: true)` and select a host-owned render target with a `Depth24Stencil8` attachment before rendering. The renderer writes that target's stencil contents and restores the host graphics state after mask and geometry draws. Each mask supports up to 254 intersections. Clear or otherwise manage the stencil attachment when the host reuses it.

## Offscreen layers and filters

Opt in with `MonoGameRenderer.CreateWithLayers(GraphicsDevice, enableStencilClipMask: true)`. This path supports DesktopGL and WindowsDX with `GraphicsProfile.HiDef`. Bind a single, non-multisampled `RenderTarget2D` with `SurfaceFormat.Color`, `RenderTargetUsage.PreserveContents`, and a full-target viewport before calling `context.Render()`. Use `DepthFormat.Depth24Stencil8` when enabling stencil clip masks. Size the context to match the render target. After the call, the game can present the render target using its existing rendering path. Direct rendering to the back buffer is available through the original constructor with layers disabled.

The layer path supports nested targets, premultiplied source-over and replace compositing, in-place composites, scissored texture capture, and alpha mask images. It copies pixels between GPU targets and reapplies the active stencil mask after a target switch. The renderer restores the previous render target, viewport, scissor, and the same draw state as the basic path. Keep the host target and device alive and bound for the start of each `Render()` call. Let the renderer manage target switches while layers are active.

The layer path supports `opacity()`, `brightness()`, `contrast()`, `invert()`, `grayscale()`, `sepia()`, `saturate()`, `hue-rotate()`, `blur()`, and `drop-shadow()`. Filters run in RCSS order. Color transforms preserve alpha and use the pinned GL3 renderer's premultiplied color matrices. Large blurs use the GL3 power-of-two framebuffer grid and fill any unaligned scissor edges with a separate upscale. When the aligned blur would collapse an axis, MonoGame fits the reduced blur to the scissor instead.

For a [custom backdrop](rendering.md#composite-a-filtered-backdrop), draw the game scene into the preserved target before calling `context.Render()`. A custom element can then use `TryCompositeBackdrop` to sample that scene and earlier UI draws. Inside `TryDrawLayer`, use `RmlBackdropSource.EnclosingLayer` to read the target underneath. Extend the read region beyond the final scissor so blur can sample neighboring pixels. The final composite honors both the drawing scissor and any enabled stencil mask.

A graphics failure during rendering can occur after earlier draws have updated the host target. Clear the output before retrying the frame.

The shader path supports linear, radial, and conic gradients, including repeating variants, and `shader("creation")`. Gradients use up to the first 16 stops, matching the pinned GL3 renderer's limit. Creation uses the RmlUi system clock.

The package embeds OpenGL and DirectX 11 effects and selects the profile using the active MonoGame backend. To regenerate the effects on Windows, install the pinned [MonoGame effect compiler](https://www.nuget.org/packages/dotnet-mgfxc/3.8.6.1) into a local tool directory and run the following from the repository root.

```powershell
dotnet tool install dotnet-mgfxc --version 3.8.6.1 --tool-path artifacts/monogame-tools
$shaders = 'src/RmlUiSharp.MonoGame/Shaders'
foreach ($effect in @('RmlUiColorMatrix', 'RmlUiSpatialFilters', 'RmlUiDecorators')) {
    foreach ($profile in @('OpenGL', 'DirectX_11')) {
        & ./artifacts/monogame-tools/mgfxc.exe "$shaders/$effect.fx" "$shaders/$effect.$profile.mgfxo" "/Profile:$profile"
        if ($LASTEXITCODE -ne 0) { throw "MGFXC failed for $effect ($profile)" }
    }
}
```

The [sample](../samples/MonoGameDemo) builds after the native library has been built and copies the upstream RmlUi Lato test font from the native build tree. Run it with `dotnet run --project samples/MonoGameDemo -f net11.0`. It opens a DesktopGL window and forwards input.

The MonoGame suite renders into offscreen targets for pixel checks. It covers nested and in-place composites, scissored capture, stencil replay, graphics state restoration, resource release, filter chains and backdrop sampling, gradients, and Creation's time dependence. Native context checks cover RCSS filters, a backdrop filter, and a decorator. A custom element also blurs pixels from the current and enclosing targets across a scissor edge and checks stencil clipping and host state restoration. On Windows x64, all 34 cases passed on each of .NET 10 and 11 with DesktopGL and with a separate WindowsDX HiDef test host. The [earlier DesktopGL hosted verification](https://github.com/ShadowNineX/RmlUiSharp/actions/runs/52198268982) also passed the layer tests on macOS arm64.

The suite reports a skip when the window system or graphics driver cannot create a suitable device. The pixel targets are offscreen.
