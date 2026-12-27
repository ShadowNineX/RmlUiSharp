# MonoGame integration

`RmlUiSharp.MonoGame` draws RmlUi into the current render target of a host-owned `GraphicsDevice`. The adapter is compiled against MonoGame DesktopGL 3.8.6.1 as a private dependency. Your game must reference the MonoGame runtime it uses. The supplied sample references DesktopGL explicitly. Other MonoGame backends have not been verified.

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

The renderer supports triangles, textures, rectangular scissor and transforms. To enable stencil clip masks, construct it with `new MonoGameRenderer(GraphicsDevice, enableStencilClipMask: true)` and select a host-owned render target with a `Depth24Stencil8` attachment before rendering. The renderer writes that target's stencil contents and restores the host graphics state after mask and geometry draws. Each mask supports up to 254 intersections. Clear or otherwise manage the stencil attachment when the host reuses it, and keep the same target while a mask is active. Layers, filters and RmlUi shader effects are not implemented, so some advanced effects cannot display correctly.

The [sample](../samples/MonoGameDemo) builds after the native library has been built and copies the upstream RmlUi Lato test font from the native build tree. Run it with `dotnet run --project samples/MonoGameDemo -f net11.0`. It opens a window and forwards input. The sample and backend require a working DesktopGL environment.

The MonoGame test suite creates a DesktopGL device and renders into an offscreen target for pixel checks. It reports a skip when no suitable graphics device is available. The window system and OpenGL driver must support device creation even though the checked pixels come from an offscreen target.
