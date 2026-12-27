# RmlUi 6.3 graphics API inventory

This inventory compares the pinned public headers with the current C# API. **Available** means a corresponding public managed operation exists; **Partial** means only a related callback or a narrower operation is available; **Gap** means no corresponding public managed operation was found. Native render-manager objects and resources are not exposed as public C# objects. Renderer callbacks are operations the host implements for RmlUi, not a way for application code to directly operate the native render manager. Constructors, destructors and operators are outside the function-name inventory. Overload families, data ownership and struct fields are reviewed manually below.

## RenderManager.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/RenderManager.h) · [renderer interface](../src/RmlUiSharp/Rendering.cs), [effect callbacks](../src/RmlUiSharp/Rendering.Effects.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `PrepareRender`, `SetViewport`, `GetViewport` | Gap for direct render-manager access. `RmlContext.Dimensions` and backend-specific frame setup expose related context or target dimensions with different ownership and timing. |
| `DisableScissorRegion`, `SetScissorRegion`, `GetScissorRegion` | Partial through renderer callback `IRmlRenderer.SetScissor`, including null to disable. There is no public render-manager scissor getter or setter. |
| `DisableClipMask`, `SetClipMask` | Partial through `IRmlRenderer.EnableClipMask` and `IRmlRenderer.RenderToClipMask`. The native geometry-list and single-geometry overloads are not directly exposed. |
| `SetTransform` | Partial through renderer callback `IRmlRenderer.SetTransform`; this is not a direct render-manager setter. |
| `GetState`, `SetState`, `ResetState` | Gap. Native cached `RenderState` cannot be obtained or restored from C#. |
| `MakeGeometry` | Gap. C# does not create an owned native `Geometry` through a render manager. |
| `LoadTexture`, `MakeCallbackTexture` | Partial through renderer callbacks `IRmlRenderer.LoadTexture`, `IRmlRenderer.GenerateTexture` and `IRmlRenderer.SaveLayerAsTexture`. Native render-manager texture views and callback texture construction are not exposed. |
| `CompileFilter`, `CompileShader` | Partial through corresponding `IRmlRenderer` callbacks with resolved `RmlFilterParameters` and `RmlShaderParameters`; native manager-owned objects and arbitrary dictionaries are not exposed. |
| `PushLayer`, `CompositeLayers`, `PopLayer`, `SaveLayerAsMaskImage` | Partial through corresponding `IRmlRenderer` callbacks and opaque handles. The render manager itself is not public; effect support depends on the selected renderer's capabilities. |
| `GetTopLayer`, `GetNextLayer` | Gap for direct native layer-stack queries. |

Native `ClipMaskGeometry` contains an operation, borrowed geometry, offset and optional transform; `ClipMaskGeometryList` and `RenderState` have no equivalent public C# snapshot. `RmlClipMaskOperation`, borrowed triangle spans and `Matrix4x4` cover parts of the renderer callback contract with different lifetime rules.

## Geometry.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Geometry.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Render` | Partial through `IRmlRenderer.Draw` and `IRmlRenderer.RenderShader` callbacks using borrowed vertices and indices. They do not expose a native `Geometry` resource. |
| `Release`, `GetMesh` | Gap for native `Geometry`, its `ReleaseMode` choices and access to its retained mesh. |

## Mesh.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Mesh.h).

There are no ordinary public function declarations in this header. Native `Mesh` owns vertex and index vectors; `TexturedMesh` combines one with a native texture view, and `TexturedMeshList` is a vector of those objects. These owned C++ types are gaps. `RmlVertex` and the spans supplied to `IRmlRenderer.Draw` represent the individual vertex/index data; `RmlMeshWriter.Add` copies glyph triangles and an optional texture source during the font callback. They are narrower, borrowed or callback-scoped alternatives, not general native mesh containers.

## MeshUtilities.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/MeshUtilities.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GenerateQuad` | Gap for both native overloads, including explicit texture coordinates. Applications can construct vertex/index data themselves for their own renderer. |
| `GenerateLine`, `GenerateBackgroundBorder`, `GenerateBackground` | Gap for native mesh generation. `RmlRenderBox` describes box data, but does not generate geometry. |

## Texture.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Texture.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetDimensions` | Partial through `RmlTexture.Width` and `RmlTexture.Height` on renderer-loaded textures. Native copyable `Texture` views and their validity semantics are not exposed. |
| `GetTexture` | Gap for `TextureSource` lookup by render manager. |
| `GetSource`, `GetDefinitionSource` | Partial through `RmlSprite.ImageSource` and `RmlSprite.DefinitionSource` for stylesheet sprites; there is no general `TextureSource` object. `RmlUi.GetTextureSourceList` separately returns the session's source list. |

`RmlTexture` is a renderer handle plus dimensions, not the native non-owning `Texture` view. Texture allocation and release remain renderer callbacks; `RmlUi.ReleaseTexture` and `RmlUi.ReleaseTextures` operate on RmlUi's cached resources with optional backend selection.

## CallbackTexture.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/CallbackTexture.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Release` | Gap for the native `CallbackTexture` resource. Renderer-owned handles are separately released through `IRmlRenderer.ReleaseTexture`. |
| `GenerateTexture`, `SaveLayerAsTexture` | Partial through same-named `IRmlRenderer` callbacks. C# does not expose the native `CallbackTextureInterface` callback object or its exactly-once protocol. |
| `SetTextureHandle`, `GetRenderManager`, `GetTexture` | Gap for manually supplying a callback texture handle, retrieving its render manager and querying `CallbackTextureSource` by manager. |

`CallbackTextureFunction`, `CallbackTexture`, `CallbackTextureInterface` and `CallbackTextureSource` have no direct public managed counterparts; their native ownership and cache lifetimes differ from renderer callbacks.

## CompiledFilterShader.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/CompiledFilterShader.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `AddHandleTo` | Gap for building a native `FilterHandleList` from manager-owned filter objects. `IRmlRenderer.CompositeLayers` receives a borrowed span of renderer filter handles instead. |
| `Release` | Partial through `IRmlRenderer.ReleaseFilter` and `IRmlRenderer.ReleaseShader` callbacks. Native `CompiledFilter` and `CompiledShader` unique resource wrappers are not public managed objects. |

## Transform.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Transform.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `MakeProperty`, `ClearPrimitives`, `AddPrimitive`, `GetNumPrimitives`, `GetPrimitive`, `GetPrimitives` | Gap for construction, mutation and inspection of native `Transform` primitive lists and the helper property. `RmlElement.SetStyle` can set RCSS transform text, and `IRmlRenderer.SetTransform` receives the resolved matrix; neither exposes the primitive objects or list. |
