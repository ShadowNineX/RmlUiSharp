# Rendering

Choose a backend for the graphics API your application already uses. Pass the renderer to `RmlUi.CreateBuilder().WithRenderer(renderer).Build()`. All backends support textured and solid triangles, scissoring and transforms. Inspect `renderer.Capabilities` for optional features before choosing RCSS effects.

| Backend | Clip masks | Layers | Filters | Shaders | Image source |
| --- | --- | --- | --- | --- | --- |
| [Vulkan](vulkan.md) | With stencil | Yes | Yes | Gradients and `creation` | TGA or host loader |
| [SkiaSharp](skiasharp.md) | Yes | With snapshot | With snapshot | Gradients and `creation` | Skia codecs or host loader |
| [Direct3D 12](direct3d12.md) | With stencil | With `CreateWithLayers` | With `CreateWithLayers` | Gradients and `creation` | TGA or host loader |
| [MonoGame](monogame.md) | With stencil | With `CreateWithLayers` on DesktopGL or WindowsDX HiDef | Opacity, mask images, color transforms, blur and drop shadow | Gradients and `creation` | MonoGame or host loader |
| [OpenGL 3](opengl.md) | Yes | Yes | Yes | Yes | TGA |
| [OpenGL 2](opengl.md) | Yes | No | No | No | TGA |
| [Direct3D 11](direct3d11.md) | Yes | Yes | Built-in filters with Windows WARP pixel checks | Yes | TGA |
| [SDL GPU](sdlgpu.md) | With `CreateWithClipMasks` or `CreateWithLayers(..., enableStencilClipMask: true)` | With `CreateWithLayers` | Opacity, color transforms, blur, drop shadow and mask images with `CreateWithLayers` | Gradients and `creation` | SDL3_image |

The table describes bindings available in this repository. OpenGL, Direct3D 11 and SDL GPU use native upstream renderers. Vulkan and Direct3D 12 record into a host render pass or command list. Both support gradient shaders, `shader("creation")` and opt-in clip masks with a host-provided stencil attachment. Vulkan automatically records offscreen passes for UI layers and filters. Direct3D 12 requires the host color target view for the final composite. Use `CreateWithLayers` and `BeginLayerFrame` for that path. A filter capability indicates that the backend implements the filter interface. Specific effects and platform behavior need verification. The built-in TGA loaders accept uncompressed true-color 24-bit or 32-bit images and limit decoded pixel storage to 256 MiB.

## Using multiple renderers

Choose a session default with `WithRenderer` or pass a renderer to each context. Both managed renderers and native adapters implement `IRmlRenderBackend`. The session's `Renderer` property reports the default. Each context's `Renderer` property reports the backend it actually uses.

```csharp
using var ui = RmlUi.CreateBuilder().WithRenderer(gameRenderer).Build();
using var hud = ui.CreateContext("hud", 1920, 1080);
using var inventory = ui.CreateContext("inventory", 800, 600, renderer: previewRenderer);

// After replacing the preview assets
ui.ReleaseTextures(previewRenderer);
```

Use the same renderer instance to share a native render manager and its texture cache across contexts. Distinct instances have independent caches, even if they implement value equality. Pass a renderer to `ReleaseTexture`, `ReleaseTextures` or `ReleaseCompiledGeometry` to target that instance. Omitting the argument or passing null targets **all** renderers. `GetTextureSourceList()` reports sources across the whole session.

Run each backend's frame setup and teardown around the appropriate context's `Render()`. Finish a frame before switching backends. Keep the default renderer and its graphics device alive until the session is disposed.

To close a secondary window while keeping the session active, finish its frame, close its contexts, then call `ui.TryReleaseRenderer(secondaryRenderer)`. For OpenGL, make that window's graphics context current before closing its RmlUi contexts or retiring the renderer. An open frame on a shipped backend, live context, drawing layer, retained geometry, compiled effect or explicitly owned callback texture can prevent retirement. Release those resources and retry. A successful retirement leaves font atlases on other renderers available. A renderer resource callback can report an exception after retirement has committed, in which case the backend is already detached. The host remains responsible for submitting or discarding its command buffers and waiting for GPU completion before destroying its device or resources. You can register the same backend again by creating a new context with it.

`ReleaseRenderManagers()` releases eligible unused native managers and also invalidates cached font faces across the session. It keeps the renderer registrations so subsequent contexts can reuse them.

Use `context.GetRenderManager()` or `element.GetRenderManager()` to identify a native file texture cache. A detached element returns null. `SharesResourcesWith` compares manager identity across contexts in the same session, including contexts that use the same backend. A manager reference and its texture views support queries while their originating context is open.

```csharp
var source = new RmlTextureSource("atlas.tga", "themes/panel.rcss");
var texture = source.GetTexture(context.GetRenderManager());
var (width, height) = texture.GetDimensions();
```

The lookup registers the resolved path in the native cache. If the managed path resolver throws, the lookup reports that exception and a later call can resolve the source again. Reading dimensions can load the texture on the renderer. After `ReleaseTextures` or `ReleaseTexture`, the same view can load it again. When a render manager is released, a later context can create a new manager identity for that backend.

Inside a resource-aware decorator factory, `context.GetRenderManager()` provides a temporary view of the manager that instantiated the effect. Compare its `Identity` with a context's `RmlRenderManager.Identity`, or call `GetTextureDimensions(source)` to read an explicit texture source from the same cache. A reused decorator can draw on another manager. Use `RmlDecoratorGeometryContext.GetTextureSize` for the actual paint-time renderer.

Inside `TryDrawLayer` or `TryDrawOffscreenLayer`, use `layer.IntersectScissor(region)` and `layer.TryCaptureLayerTexture(manager)` to take an owned snapshot of the active offscreen layer. `TryDrawOffscreenLayer` leaves the enclosing render target untouched, so the snapshot can be used in a later draw. The manager must match the drawing resource owner. Capture requires a positive scissor inside the layer's entry scissor, or inside the viewport if that entry scissor was disabled. A wider capture or an unsupported backend returns no texture. You can draw the snapshot later with `DrawWithTexture`. Dispose it on the session thread outside the render callback. Eviction expires the snapshot, so capture the layer again if you need a later frame.

Create manager-owned geometry with `context.GetRenderManager().MakeGeometry(mesh)` when multiple custom elements share one mesh. Use `drawing.Draw(geometry)`, `DrawWithTexture` or `DrawWithShader` inside the render callback. The geometry and any explicit resources must share the drawing manager. An explicit callback texture takes precedence over the mesh's file source. A file source resolves relative to each drawing element's document. Dispose the geometry outside the callback after the last draw.

When generated mesh parts share a coordinate space, texture, and draw state, combine them with
`RmlMesh.Combine(first, second).ToElementGeometry()`. Their triangles keep their original drawing order.

Use `geometry.ReleaseMesh()` to release the geometry and take its current immutable mesh description for reuse.
The mesh keeps its file texture source and can be passed to another render manager. If the renderer throws during
release, the geometry is consumed and its description is still available through `geometry.Mesh`.

## Writing a managed renderer

Implement `IRmlRenderer` for your graphics API and pass it to `WithRenderer` before building the session. RmlUi calls the renderer synchronously on the session thread. `Draw` receives triangle vertices and indices, a pixel translation and a texture handle. Vertex colours are premultiplied RGBA. Apply the translation and current transform, use premultiplied alpha blending, and apply the current scissor region. A zero texture handle represents untextured geometry. Follow your graphics API's coordinate and matrix conventions when adapting them.

Implement `IRmlCompiledGeometryRenderer` to upload or copy geometry when RmlUi first uses it and return a nonzero renderer handle. Subsequent ordinary draws use the handle along with the current translation and texture. A zero return leaves that mesh on the span-based `Draw` path until RmlUi invalidates the cache. Clip masks and shaders use the existing span callbacks. RmlUi calls `ReleaseGeometry` when the mesh is destroyed or its compiled cache is cleared, including explicit calls to `ReleaseCompiledGeometry`. Keep renderer resources alive through session disposal.

A custom element can read `RmlElementRenderContext.State` inside `OnRender`. Use `IntersectScissor` with viewport pixel coordinates to narrow its inherited clip and `SetTransform` to replace the current transform for its draws. Use `TryApplyElementClipping(ancestorDepth: 0, forceClipSelf: true)` to replace the clip with native clipping for the current element, including its own rounded or transformed border. Specify a positive ancestor depth for an ancestor in the same document. `TryApplyElementTransform` selects the accumulated native CSS transform. Both methods also accept an `RmlElement` retrieved outside the callback. That element must have entered its render callback phase in the current pass and belong to the same context and render manager. The explicit clipping overload limits the result to the cleared region of an active offscreen layer. An unavailable target returns false. Geometry still uses the custom element’s content-box coordinates. `RestoreDrawingState` restores the inherited scissor, clip mask and transform before further draws. The native adapter also restores all three on callback exit, including when a managed callback throws. Clip-mask geometry and the native layer stack belong to the render manager.

The vertex and index spans are borrowed and valid only during the callback. Copy data needed by deferred GPU work before returning. `SetScissor(null)` disables clipping. `SetTransform` supplies the current matrix, including the identity when the transform is reset. Your renderer owns the graphics state and must restore any state the rest of the application needs.

`LoadTexture` maps a source string to a nonzero application handle and dimensions, or returns `default` on failure. `GenerateTexture` receives premultiplied RGBA8 pixels, including the default FreeType glyph atlases. Upload or copy the borrowed pixel span before returning a nonzero handle, or return zero on failure. RmlUi calls `ReleaseTexture` when it no longer needs a texture. Keep handles valid until that callback and release associated GPU resources there. Keep the renderer alive through session disposal, which can release resources.

The advanced callbacks mirror the 6.3 render interface. Implement clip mask enable and geometry rendering, layer push, composite and pop, capture as texture or mask, and filter and shader compilation, rendering and release. A handle of zero denotes the base layer or an unsupported resource. Only advertise capabilities you implement. See [SkiaSharp](skiasharp.md) for a working example and its canvas snapshot requirements. Never call back into RmlUi from a renderer callback.

`IRmlRenderer.RenderShader` receives `double elapsedTime` as its last argument. Use this value in seconds to animate effects with the same clock as RmlUi. If you implemented an earlier five-argument version, add the time parameter so the interface calls your implementation. The `creation` effect is adapted from Danilo Guanabara’s [Creation](https://www.shadertoy.com/view/XsXXDn) as implemented in the pinned [GL3 renderer](https://github.com/mikke89/RmlUi/blob/6.3/Backends/RmlUi_Renderer_GL3.cpp).

Implement `IRmlShaderParameterRenderer` if you need additional shader parameters. The callback receives the standard `RmlShaderParameters` projection and a read-only snapshot of supported native variants. For example, a linear gradient supplies `length` as a float, and `color_stop_list` as an owned `RmlColorStopList` with normalized, unit-bearing positions and premultiplied RGBA8 colors. You can retain the snapshot after compilation. The normal `RenderShader` and `ReleaseShader` callbacks still use the handle you return.

For decorators and mask images, load an RCSS stylesheet or add a nonempty `<head><style>body { margin: 0; }</style></head>`. Upstream 6.3 checks for a compiled stylesheet before instantiating those effects. A document containing only inline style attributes can return the property text without creating the effect.

### Integrate a straight-alpha rendering host

Implement `IRmlLegacyRenderer` when an existing host expects straight-alpha vertex colors and texture uploads.
Register the adapter with `RmlUi.CreateBuilder().WithRenderer(new RmlLegacyRendererAdapter(host))`.
The adapter follows the legacy conversion, including transparent white for zero alpha, and supplies rectangular scissors
and an identity transform on reset. It exposes the host's supported textures, rectangular scissors, and transforms.
Its clip-mask fallback shares the ordinary scissor. Set and Intersect replace the rectangle with the translated
bounds of all mesh vertices, and SetInverse keeps the current bounds. Disabling a clip mask disables the shared scissor.

The adapter keeps a converted CPU mesh and compiles a separate host geometry variant for each texture.
If the host declines compilation, the adapter draws immediately and retries compilation on the next draw.
Texture factories use the adapter's load or upload methods and return the resulting adapter handle.
An evicted texture releases its compiled variants before the host texture is released, so the host can recycle that handle.
Each successful load or upload transfers one host resource acquisition. Keep the host and its device alive until the UI
session has released those resources.

For native conversion, pass `adapter.GetAdaptedInterface()` to `WithRenderer` or `CreateContext` for immediate draws.
Use `adapter.GetAdaptedInterface(compileGeometry: true)` to let RmlUi retain the converted meshes and call the
host's compiler once per successful mesh and texture combination. Returning zero draws immediately and retries on
the next draw. Throwing skips the failed draw and reports the exception through `Render()`.
Each mode returns a stable backend token. Contexts using the same token share their render manager.
The two native modes and the managed adapter each use separate managers. Texture factories use the owning
adapter's load or upload methods in either native mode.

### Filter a custom element drawing layer

Compile the filter outside the render callback with `context.GetRenderManager().CompileFilter("opacity", parameters)`.
The parameters are the same named variant values used by `IRmlFilterParameterRenderer`. Keep the returned
`RmlCompiledFilter` alive while drawing and dispose it on the session thread after drawing is finished.

Inside `IRmlCustomElement.OnRender`, call `drawing.TryDrawLayer(layer => layer.Draw(mesh), [filter])`.
The filter list runs in order. The layer composites onto the enclosing target with premultiplied source-over
blending by default. Use `RmlBlendMode.Replace` to replace the destination colors. A backend without layer support
returns false and skips the drawing action. When the drawing action throws, the bridge discards its temporary layer
and lets the exception surface from the context render.

For a retained decorator mesh, call `drawing.TryDrawRetainedMeshWithFilters(index, [filter])` inside
`WithRenderCallback`. The draw uses the mesh's original texture, applies the filter list in order, and
respects the current clip when drawing and compositing. When the call returns false and the effect is
optional, use `drawing.DrawRetainedMesh(index)` as the fallback. Inline decorator declarations
still need a document stylesheet so RmlUi can instantiate the decorator.

### Draw custom geometry with a compiled shader

Use `context.GetRenderManager().CompileShader(name, parameters)` before rendering. The backend receives the named parameters
through `IRmlShaderParameterRenderer` when implemented. An unsupported request returns null. Pass compatible shader values
such as `RmlColorStopList` for gradient colors or `Vector2` for vector parameters.
Direct built-in gradients require nondecreasing stops and a finite, nondegenerate linear axis. For repeating gradients,
the first 16 stops must cover a positive period because pinned GPU backends can truncate the list there.

A decorator can use a shader compiled by its render manager with `DrawRetainedMeshWithShader` inside `WithRenderCallback`. The draw uses the retained mesh's existing texture when one is present. Keep the shader alive until the frame ends and dispose it outside the callback.

Use `DrawRetainedMeshWithTextureAndShader` to supply a same-manager file texture view or callback texture for that draw. The retained mesh keeps its original texture for later draws.

Use `drawing.DrawWithShader(shader, mesh)` from the custom element's render callback. The shader must belong to the same
native render manager. The retained mesh can also be drawn normally or drawn with a different shader. Its optional file
texture still resolves against the document. Use the span overload for temporary vertices and indices. Dispose the shader
on the session thread after the last draw.

### Draw custom geometry with a callback texture

Create a texture with `context.GetRenderManager().MakeCallbackTexture(...)` and pass it to
`drawing.DrawWithTexture(texture, mesh)` from the custom element's render callback. Use geometry without a file texture.
The texture and drawing context must use the same native render manager. The span overload draws temporary geometry.
Both overloads return false if the lazy upload produced no texture handle, allowing another attempt next frame.
Retained meshes cache their geometry separately. Disposing the callback texture releases its renderer handle.

For a MonoGame HUD or preview, draw a host-owned `Texture2D` on the same graphics device without copying pixels.

```csharp
using var previewTexture = context.GetRenderManager().MakeCallbackTextureWithContext(
    draw => ((MonoGameRenderer)draw.Renderer).BorrowTexture(gamePreview));
// In the custom element's render callback
drawing.DrawWithTexture(previewTexture, previewMesh);
```

Keep `gamePreview` alive while RmlUi can use it, supply premultiplied color, and finish writing to it before the UI draw.
If it is a render target, unbind it first. The host disposes the texture. RmlUi eviction releases the handle and the
factory can borrow the same texture again.

### Set a custom element's scissor or clip mask

`drawing.SetScissor(bounds)` replaces the viewport-relative scissor and can widen an inherited rectangle.
The native manager clamps it to the viewport. Pass null to disable scissoring, or call `IntersectScissor`
when drawing should stay inside the inherited rectangle. Expanding the scissor replays any unchanged mask
so the newly visible region has the correct stencil.

`drawing.ApplyClipMask(RmlClipMaskOperation.Set, vertices, indices)` keeps the area within the triangles.
Use SetInverse to keep the exterior. Intersect narrows a mask after it exists. An optional offset is relative
to the element's content box. The default transform is identity. Pass `drawing.State.Transform` to apply
the current drawing transform to the mask. Call `DisableClipMask` to clear the mask in the current scope.

The renderer must support stencil or geometry masking. Each custom layer inherits the surrounding state,
and disposing the drawing scope restores its inherited scissor, transform and clip mask.

Call `drawing.ResetDrawingState()` to disable scissoring and clip masks and restore the identity transform on the current target. The layer and its drawing-state checkpoint stay in place. Use `RestoreDrawingState()` to reapply the inherited state, or reset inside `WithDrawingState` for a temporary change.

Use `CaptureDrawingState()` to save a custom drawing state and `TryApplyDrawingState(state)` to reapply it during the same render callback. The snapshot keeps the exact clip masks, transform, and scissor of its target. It expires when its target layer ends or the callback returns. If the target or viewport differs, applying it returns false before touching the renderer.

### Composite a custom element through an alpha mask

`drawing.TryDrawMaskedLayer(content => content.Draw(mesh), alpha => alpha.Draw(maskMesh), [filter])`
draws into separate transparent layers with the same inherited clipping and transform. Draw opaque pixels
in the mask to keep those points in the result. Draw transparent or partially transparent pixels to suppress
or attenuate the content. The alpha filter runs after the supplied filters. Mask artwork itself never
composites onto the enclosing layer.

The renderer must support layers and mask images. A backend can decline a layer or capture, in which case
the helper returns false and leaves the destination unchanged. It releases the captured filter before
returning and pops both temporary layers even when the drawing or renderer callbacks fail.

### Composite a filtered backdrop

Use `drawing.TryCompositeBackdrop(readRegion, [filter])` to sample previously drawn pixels and blend a
filtered copy onto the current target. Choose `RmlBackdropSource.EnclosingLayer` to sample the layer
underneath the current target. The read rectangle is in viewport pixels and can extend outside the final
clip, for example to supply a blur kernel. The temporary pass disables stencil masking. The final pass
uses the original drawing scissor, transform and clip mask.

A non-base source must belong to this drawing callback and have been cleared across the viewport before
use. The method returns false if the renderer declines the temporary layer, the enclosing layer is
unavailable, or the clamped read area is empty. Backend errors surface from `context.Render()`.
The base source is the backend's UI target, which may exclude the host scene on Vulkan or Direct3D 12.
On Direct3D 12, begin a layer frame with the host color target. On SkiaSharp, use `SkiaRenderer.FromBitmap`
or provide a base snapshot callback. See the [SkiaSharp guide](skiasharp.md).
