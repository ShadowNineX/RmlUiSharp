# RmlUi 6.3 interface and event inventory

This page records distinct public declaration names in the pinned RmlUi 6.3 headers and compares them with managed source and the native callback bridge. Available means a corresponding managed operation exists. Partial means the contract, overloads, ownership or values differ. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete behavioral parity. Constructors, destructors, operators, protected and private methods are outside the check. Inherited methods are listed under their declaring headers.

Run `dotnet run --file tools/inventory.cs` from the repository root to check this page and [the core API inventory](api-inventory.md) together. The standard-library-only checker finds distinct public declaration names on individual lines. It is not a C++ parser or a managed parity test. Review overloads, multiline declarations, templates, inherited methods and implementation behavior manually. Run `dotnet run --file tools/inventory.cs -- --self-test` to check missing-name detection. For an offline NuGet audit failure use `-p:NuGetAudit=false`.

## SystemInterface.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/SystemInterface.h) and [IRmlSystemInterface](../src/RmlUiSharp/IRmlSystemInterface.cs). `RmlUiBuilder.WithSystemInterface` installs a managed implementation for the session.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetElapsedTime`, `TranslateString`, `JoinPath`, `LogMessage` | Partial through corresponding callbacks. Nullable results select native fallback behavior, and translation returns text and replacement count rather than an output reference. |
| `SetMouseCursor`, `SetClipboardText`, `GetClipboardText`, `ActivateKeyboard`, `DeactivateKeyboard` | Partial through corresponding callbacks. Clipboard reads can fall back to the managed in-process clipboard, with native callback timing and thread restrictions. |

## FontEngineInterface.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FontEngineInterface.h), [IRmlFontEngine and types](../src/RmlUiSharp/Fonts.cs), and the [native adapter](../native/rmlui-rs/include/host.hpp). `RmlUiBuilder.WithFontEngine` replaces the default font engine.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Initialize`, `Shutdown`, `ReleaseFontResources` | Available as same-named lifecycle callbacks. |
| `LoadFontFace` | Partial. The three native path and memory overloads route to one callback using `RmlFontSource` and a temporary byte span. A memory source must be copied if retained. |
| `GetFontFaceHandle`, `PrepareFontEffects`, `GetFontMetrics`, `GetVersion` | Partial as `ResolveFace`, `PrepareEffects`, `GetMetrics`, `GetVersion`. `RmlUi.TryMeasureText` also resolves a face and copies its metrics outside document layout. Handles are implementation-owned values, and effect data uses managed summaries. |
| `GetStringWidth`, `GenerateString` | Available through `MeasureText` and `GenerateText`, with `RmlTextRun`, `RmlTextStyle` and a synchronous `RmlMeshWriter`. `RmlUi.TryMeasureText` invokes the active engine with explicit shaping inputs and an optional preceding scalar. `RmlElementRenderContext.TryDrawText` generates and draws a run with the active engine, the element's current render manager and its optional computed font effects. The writer measures and rasterizes native effects on caller-supplied glyph bitmaps. Meshes support source names, generated atlases, renderer handle transfers, and active layer captures per render manager. |

## RenderInterface.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/RenderInterface.h), [IRmlRenderer](../src/RmlUiSharp/Rendering.cs), [effect callbacks](../src/RmlUiSharp/Rendering.Effects.cs), and the [native adapter](../native/rmlui-rs/include/host.hpp). Implementations advertise `RmlRendererCapabilities`. Default interface methods can be no-ops, so callback availability does not establish support by every renderer.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `CompileGeometry`, `RenderGeometry`, `ReleaseGeometry` | Available through `IRmlCompiledGeometryRenderer`. The renderer supplies its own handle, which RmlUi caches and releases with the native mesh. `IRmlRenderer.Draw` remains available for span-based drawing. Renderers can independently opt into compiled clip-mask and shader draws through `IRmlCompiledClipMaskRenderer` and `IRmlCompiledShaderRenderer`. Geometry whose compilation returns zero still uses borrowed spans. |
| `LoadTexture`, `GenerateTexture`, `ReleaseTexture` | Partial through same-named callbacks using `RmlTexture`, borrowed RGBA bytes and managed integer handles. |
| `EnableScissorRegion`, `SetScissorRegion` | Partial through nullable `SetScissor`, combining enablement and rectangle state. |
| `EnableClipMask`, `RenderToClipMask`, `SetTransform` | Partial through same-named callbacks. Mask geometry arrives as borrowed spans and an identity matrix represents native reset. Support depends on renderer capabilities. |
| `PushLayer`, `CompositeLayers`, `PopLayer`, `SaveLayerAsTexture`, `SaveLayerAsMaskImage` | Partial through same-named callbacks and managed handles. The opt-in [MonoGame implementation](monogame.md#offscreen-layers-and-filters) has GPU pixel checks on DesktopGL and WindowsDX HiDef for nesting, in-place composites, scissored capture and alpha masks. See the [renderer matrix](rendering.md) for backend qualifications. |
| `CompileFilter`, `ReleaseFilter`, `CompileShader`, `RenderShader`, `ReleaseShader` | Partial through same-named callbacks. `IRmlFilterParameterRenderer` and `IRmlShaderParameterRenderer` can receive immutable snapshots of supported named variants alongside the existing parameter projections. Both shader draw paths receive an `elapsedTime` value from the RmlUi system clock at draw time. The [renderer matrix](rendering.md) records concrete filter and shader support, including MonoGame GPU tests for built-in filters, gradients and Creation on DesktopGL and WindowsDX HiDef. |

## FileInterface.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FileInterface.h), [builder configuration](../src/RmlUiSharp/RmlUi.cs), and [stream callbacks](../src/RmlUiSharp/Interop/Callbacks.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Open`, `Close`, `Read`, `Seek`, `Tell`, `Length` | Partial through `RmlUiBuilder.WithFileInterface(Func<string, Stream?>)` or `WithFileSystem(IRmlFileInterface)`. The bridge owns and operates on the returned .NET streams. Direct access to native file handles remains outside the managed contract. |
| `LoadFile` | Available through `IRmlFileInterface.TryLoadFile`. Native whole-file consumers such as SVG and Lottie receive a synchronous copy of the supplied bytes on success. Returning `false` reports a missing resource, and returning `true` with empty memory reports an empty file. The legacy opener continues to use native whole-file loading over its stream. |

## Event.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Event.h), [RmlEvent and dispatch](../src/RmlUiSharp/RmlEvents.cs), and [event snapshot declaration](../src/RmlUiSharp/RmlUi.cs). Managed event values are snapshots rather than mutable native event objects.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetPhase`, `GetType`, `GetId`, `IsInterruptible`, `IsPropagating`, `IsImmediatePropagating`, `GetUnprojectedMouseScreenPos` | Partial as snapshot properties `Phase`, `Type`, `Id`, `IsInterruptible`, `IsPropagating`, `IsImmediatePropagating`, `UnprojectedMousePosition`. Values describe the recorded dispatch point. |
| `GetCurrentElement`, `GetTargetElement` | Partial through synchronous `InterceptWithEndpoints` for event-time identity, tag name, root detection, comparison with previously obtained elements, read-only native class, pseudo-class and stored attribute queries, and live parent inspection through `TryGetParent`. Deferred `SubscribeWithElements` resolves live document elements or the context root at delivery. |
| `SetPhase`, `SetCurrentElement` | Partial through `RmlElement.PrepareEvent(type)`. Configure a synthetic native event with named variants, `WithMousePosition`, and `At(element, phase)` or `WithoutCurrentElement()`. `Build()` uses the pinned event specification, calls the native event instancer and returns an owned snapshot with original screen coordinates and the mouse parameters projected into the current element's coordinates. The temporary event is released before returning. Live dispatch state remains private. |
| `StopPropagation`, `StopImmediatePropagation` | Partial through a synchronous `Intercept` or `InterceptWithEndpoints` handler returning `RmlEventPropagation.Stop` or `StopImmediate`. |
| `GetParameter`, `GetParameters` | Partial through `Parameters`, Boolean `GetParameter`, `GetNumericParameter` and [typed snapshot reads](../src/RmlUiSharp/RmlEvent.TypedParameters.cs). Checked numeric conversions preserve integer precision and use the fallback on overflow. Strings, bytes, characters, vectors, colors and decoration lists support exact reads. Opt in to native scalar and vector text conversions with `GetConvertedParameter` or `RmlVariant.TryConvert` during callbacks or after shutdown. RCSS byte-color parsing uses a live session. Context and element listeners expose an owned `DragSource` identity for native `drag_element` data. Unsupported native types and engine-owned handles appear as null in `Parameters`. |

## EventListener.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/EventListener.h), [event subscriptions](../src/RmlUiSharp/RmlEvents.cs), and [native inline event listeners](event-attributes.md#native-inline-event-handlers).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `ProcessEvent` | Partial through `IRmlInlineEventListener.ProcessEvent` and context, document and element interception delegates. Both receive synchronous event snapshots and return a propagation decision. `Subscribe` delivers deferred snapshots. |
| `OnAttach`, `OnDetach` | Available on `IRmlInlineEventListener` for native inline handlers. Ordinary element and context subscriptions offer an opt-in synchronous `onDetach` callback for explicit removal and native target destruction. |

## TextInputHandler.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TextInputHandler.h) and [input method guide](text-input.md).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `OnActivate`, `OnDeactivate`, `OnDestroy` | Available through `IRmlTextInputHandler` globally and per context. The same managed editor survives blur and refocus until destruction. Handlers run synchronously, with native calls permitted once the callback has returned. |

## TextInputContext.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TextInputContext.h) and [RmlTextInputContext](../src/RmlUiSharp/RmlTextInput.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetBoundingBox`, `GetSelectionRange` | Available as `BoundingBox` and `SelectionRange`. Failed projection yields null. |
| `SetSelectionRange`, `SetCursorPosition`, `SetText`, `SetCompositionRange`, `CommitComposition` | Available under the same names with character offsets, lifetime checks and managed argument validation. |

## Plugin.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Plugin.h) and the [managed plugin guide](plugins.md). Register `IRmlPlugin` with the builder or a running session. Callbacks are synchronous and use managed snapshot values rather than native pointers.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetEventClasses` | Partial through the `Events` property and `RmlPluginEvents` flags. The managed default is `All`. |
| `OnInitialise`, `OnShutdown` | Partial as `OnInitialize` and `OnShutdown`. Managed registration and unregistration in an active session explicitly deliver initialization and shutdown. During session shutdown, upstream automatically sends shutdown to Basic subscribers. |
| `OnContextCreate`, `OnContextDestroy` | Partial through same-named callbacks with a context name rather than a native context pointer. |
| `OnDocumentOpen` | Partial through the same-named callback with context name and path. It runs when a stream is ready for parsing, after a successful file open for file-based documents. |
| `OnDocumentLoad`, `OnDocumentUnload` | Partial through the same-named callbacks with copied context name, source URL and title. The two-argument overloads also supply an owned identity that compares load and unload observations with each other or with a previously acquired `RmlDocument`. |
| `OnElementCreate`, `OnElementDestroy` | Partial through same-named callbacks with copied tag name and ID. The two-argument overloads supply an owned identity that matches a previously acquired `RmlElement` and correlates creation with destruction. Set `TrackElementIdentity` to assign identities at creation. Other subscriptions report existing identities. |
| `OnDataModelCreate`, `OnDataModelDestroy` | Partial through same-named callbacks with context and model names rather than native pointers. Destruction notification precedes native model destruction. |
