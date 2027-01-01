# RmlUi 6.3 graphics API inventory

This inventory compares the pinned public headers with the C# API. **Available** means there is a corresponding public operation. **Partial** means the C# surface offers a narrower operation or callback. **Gap** marks a missing managed operation. `RmlRenderManager` provides session-checked resource access, and custom element drawing contexts borrow render state for the lifetime of a callback. Constructors, destructors, operators, and ownership details require manual review.

## RenderManager.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/RenderManager.h) · [renderer interface](../src/RmlUiSharp/Rendering.cs), [effect callbacks](../src/RmlUiSharp/Rendering.Effects.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetViewport` | Available through `RmlRenderManager.GetViewport()` and `RmlElementRenderContext.State.ViewportSize`. The viewport is shared by contexts using the same render manager. |
| `PrepareRender`, `SetViewport` | Native frame preparation and viewport mutation are driven by context rendering and resizing. |
| `DisableScissorRegion`, `SetScissorRegion`, `GetScissorRegion` | Available inside custom drawing through `State.Scissor`, `SetScissor` and `IntersectScissor`. A null scissor disables clipping. Native rectangles clamp to the viewport. |
| `DisableClipMask`, `SetClipMask` | Available inside custom drawing through `DisableClipMask` and `ApplyClipMask`. Callers can replace the mask with one mesh, keep its exterior, or append an intersection. `SetClipMask(RmlGeometry)` replaces the mask with retained manager-owned geometry, keeping its compiled cache across draws. `SetClipMasks` applies an ordered list of retained meshes, including transformed intersections, as one native update. The drawing scope restores the inherited mask. |
| `SetTransform` | Partial through `RmlElementRenderContext.SetTransform`, scoped to one callback, and `IRmlRenderer.SetTransform`, which receives native state changes. |
| `GetState`, `SetState`, `ResetState` | Partial. `RmlElementRenderContext.State` copies viewport, scissor, transform, mask presence and layer identifiers. `RestoreDrawingState` restores the inherited scissor, mask and transform, also restored automatically on callback exit. Current-element and ancestor clip/transform selection is available through the scoped drawing context. `GetActiveClipMasks` copies the active mask list in renderer order, including each mesh, translation and optional transform. `WithDrawingState` checkpoints the active scissor, clip mask and transform for a nested draw on the same target, including restoration after an exception. |
| `MakeGeometry` | Available through `RmlRenderManager.MakeGeometry`. The returned `RmlGeometry` can be drawn by multiple elements on the same manager. `RmlElementRenderContext.Draw(RmlElementGeometry)` also supports per-element caching. |
| `LoadTexture`, `MakeCallbackTexture` | Available through `RmlRenderManager.GetTexture` for cached file sources and `RmlRenderManager.MakeCallbackTexture` for owned lazy textures from premultiplied RGBA8 pixels or a renderer factory. Glyph meshes also support atlases and callback texture sources through `RmlMeshWriter`. |
| `CompileFilter`, `CompileShader` | Available through `RmlRenderManager.CompileFilter` and `CompileShader`, returning unique manager-owned resource wrappers. The optional `IRmlFilterParameterRenderer` and `IRmlShaderParameterRenderer` callbacks receive named dictionaries of supported managed variants. An `IRmlCompiledShaderRenderer` can draw a shader using the same geometry handle as an ordinary compiled draw. |
| `PushLayer`, `CompositeLayers`, `PopLayer` | Partial. Custom elements use scoped pushes and pops through `TryDrawLayer`, `TryDrawMaskedLayer`, `TryDrawOffscreenLayer` and `TryCompositeBackdrop`. `TryCompositeLayers` selects the base layer or any active native or custom drawing layer by depth and checks each offscreen layer's push-time scissor before sampling or writing pixels. Filters require a source cleared across the viewport. `TryDrawOffscreenLayer` restores the surrounding drawing state and pops the temporary layer, leaving an owned texture when captured. `TryFilterCurrentLayer` replaces the current offscreen layer's pixels with its filtered result before additional drawing or capture. |
| `SaveLayerAsMaskImage` | Available through `RmlElementRenderContext.TryDrawMaskedLayer`. It captures a dedicated alpha layer, applies its mask after the supplied filters and releases the filter after compositing. Mask support depends on the selected backend. |
| `GetTopLayer`, `GetNextLayer` | Available through `RmlElementRenderContext.State.TopLayer` and `NextLayer`. Opaque identifiers compare with handles from the same renderer during the callback. Both return the base identity when no offscreen handle is active. The native manager owns and mutates the layer stack. |

Native `ClipMaskGeometry` contains an operation, borrowed geometry, offset and optional transform. The drawing context accepts these values through `ApplyClipMask` and restores the inherited list after each scope. `RmlElementRenderState` exposes mask presence. An `IRmlCompiledClipMaskRenderer` receives the renderer-owned geometry handle during mask draws and replays, with the current scissor, transform and translation.

## Geometry.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Geometry.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Render` | Partial through immediate and retained `RmlElementRenderContext.Draw` overloads for custom elements, and renderer callbacks using borrowed vertices and indices. The custom-element overloads draw in content coordinates and support document-relative file textures. `DrawAt` reuses manager-owned geometry at a specified content-relative offset, with an optional shader and callback texture. `DrawWithFileTexture` borrows an explicit same-manager file texture view and preserves its declaring source. |
| `Release`, `GetMesh` | Partial through `RmlGeometry.Dispose` for deterministic release and `RmlGeometry.Mesh` for the immutable current mesh description. `ReleaseMesh` consumes retained geometry and returns that description, which can be reused to create new geometry. `ReplaceMesh` keeps the managed geometry identity, releases its previous renderer resource and compiles the replacement on its next draw. A renderer release callback error can be reported after a replacement or release commits. The per-element cache releases undrawn meshes after the render callback. Direct access to native mesh storage remains open. |

## Mesh.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Mesh.h).

There are no ordinary public function declarations in this header. Native `Mesh` owns vertex and index vectors, `TexturedMesh` combines one with a native texture view, and `TexturedMeshList` is a vector of those objects. `RmlMesh` owns the vertex and index data returned by the native mesh generators. `RmlMesh.ContentEquals` compares the ordered vertices and indices like native mesh equality. Texture resources are separate and ordinary managed equality still compares object identity. `RmlElementGeometry` is an immutable managed mesh description for custom elements. `RmlVertex` and the spans supplied to `IRmlRenderer.Draw` represent individual vertex and index data. `RmlMeshWriter.Add` copies glyph triangles and an optional texture source during the font callback. Native mutable mesh and textured mesh containers remain open.

## MeshUtilities.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/MeshUtilities.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GenerateQuad` | Available through both `RmlMeshUtilities.GenerateQuad` overloads, with default or explicit texture coordinates. |
| `GenerateLine` | Available through `RmlMeshUtilities.GenerateLine`, using RmlUi's endpoint snapping. |
| `GenerateBackgroundBorder`, `GenerateBackground` | Available through the corresponding `RmlMeshUtilities` methods using `RmlRenderBox` and premultiplied colors. Colors follow top-right-bottom-left order. A collapsed fill axis yields square corners to avoid undefined native radius scaling on degenerate boxes. |

Each method starts with an empty native mesh, then copies the resulting buffers to an owned `RmlMesh`. Applications can pass its spans to `RmlElementRenderContext.Draw` or call `ToElementGeometry()` for retained geometry. The upstream generators can append into an existing mutable native mesh.

## Texture.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Texture.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetDimensions` | Available through `RmlTextureView.GetDimensions` for cached file textures. The view guards access through its originating context. |
| `operator==` | Available for live file texture views through `RmlTextureView.SharesTextureWith`. It compares native cache entries without loading pixels. Renderer eviction preserves the entry and its identity. See `FileTextureViewsCompareNativeCacheEntriesWithoutUploading` in [RenderManagerTests.cs](../tests/RmlUiSharp.Tests/RenderManagerTests.cs). |
| `GetTexture` | Available through `RmlTextureSource.GetTexture(manager)` or `RmlRenderManager.GetTexture(source)`. The source and definition path pair resolves once per manager, and a region that needs its dimensions can trigger loading. |
| `GetSource`, `GetDefinitionSource` | Available as `RmlTextureSource.Source` and `DefinitionSource`. The sprite API also exposes its source paths. |

`RmlTexture` carries a renderer handle and dimensions for renderer callbacks. `RmlTextureView` carries a manager and declaration for queries on its native file cache. `RmlUi.ReleaseTexture` and `RmlUi.ReleaseTextures` can release the GPU resources by backend. A later view query can load the file again.

## CallbackTexture.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/CallbackTexture.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Release` | Available through `RmlCallbackTexture.Dispose` for manager-created textures and `RmlCallbackTextureSource.Dispose` for source-owned textures. Retiring the render manager and closing the session also release its callback resources and any generated handles. |
| `GenerateTexture`, `SaveLayerAsTexture` | Available through same-named `IRmlRenderer` callbacks, owned callback textures from pixels and `RmlElementRenderContext.TryCaptureLayerTexture`. The latter captures one of the drawing context's offscreen layers under a positive scissor within its initially cleared region. Custom glyph meshes support callback-generated `RmlGlyphAtlas` textures and `RmlGlyphTexture.CaptureLayer`. |
| `SetTextureHandle` | Available through managed callback texture factories, which transfer a fresh handle from the selected renderer. |
| `GetRenderManager` | Partial through `MakeCallbackTextureWithContext` and `RmlCallbackTextureSource.FromFactoryWithContext`. The factory receives the actual native manager's identity and viewport as well as its renderer. The callback context offers read-only information. |
| `GetTexture` | Available through `RmlCallbackTextureSource.GetTexture(manager)` for copied pixels or a renderer factory. The source caches a lazy native texture per manager and returns a borrowed view tied to the calling context. |

`RmlGlyphTexture` exposes the custom-font use of `CallbackTextureFunction`, `CallbackTextureInterface` and `CallbackTextureSource`. The native texture resource owns each valid handle. `RmlCallbackTexture` supports lazy generation through dimension queries and `RmlElementRenderContext.DrawWithTexture` for transient or retained geometry on the same manager. Layer capture uses the drawing context because it depends on an active render layer.

## CompiledFilterShader.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/CompiledFilterShader.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `AddHandleTo` | Available through `RmlElementRenderContext.TryDrawLayer` with manager-owned filters from `RmlRenderManager.CompileFilter`. The bridge appends the checked native filter handles in caller order and composites onto the enclosing layer. Native lists and raw handles stay inside the adapter. |
| `Release` | Available through `RmlCompiledFilter.Dispose`, `RmlCompiledShader.Dispose`, and the corresponding renderer callbacks. Manager retirement and session shutdown also release owned instances. |

## Transform.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Transform.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetNumPrimitives`, `GetPrimitive`, `GetPrimitives` | Partial through the read-only `RmlComputedStyle.Transform` snapshot array, which retains primitive types and unit-bearing operands. |
| `MakeProperty` | Available through `RmlTransformBuilder.Build`, which calls the native helper and returns a session-owned `RmlParsedProperty` for element styles and animations. |
| `ClearPrimitives`, `AddPrimitive` | Partial through fluent builder mutations before construction. A builder can copy the element's computed primitives and edit its own list. Native transforms attached to properties stay engine-owned. |

Use `RmlTransformBuilder.FromComputedStyle(element.GetComputedStyle())` to copy a live transform after a context update. Edit the copy with `Insert`, `ReplaceAt`, `RemoveAt` or `Clear`, then build and apply a new property. The original computed snapshot and any applied transform values are independent of builder edits. Decomposed animation matrices remain read-only.
