# RmlUi 6.3 stylesheet and factory API inventory

This inventory compares the pinned public headers with the managed stylesheet and document APIs. Available means a corresponding managed operation exists. Partial means an overload, signature, ownership or behavior differs. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete behavioral parity.

Each section covers public declarations in its own header. Constructors, destructors, operators, protected hooks, private members and public fields are outside the declaration-name check. Run `dotnet run --file tools/inventory.cs` from the repository root to check all inventory pages, and add `-- --self-test` to exercise missing-name detection. The standard-library-only checker finds distinct public declaration names on individual lines. It is not a C++ parser or a managed parity test. Review overloads, multiline declarations, templates, inherited members and behavior manually. If offline NuGet audit fails, add `-p:NuGetAudit=false`.

## StyleSheetContainer.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StyleSheetContainer.h). `RmlStyleSheetContainer` is a disposable managed container. `RmlUi` loads containers, and documents can get and set container copies.

`GetMediaBlocks` on a container or document snapshots the parsed cascade, including base rules and inactive blocks. `OpenMediaBlockStyleSheet` returns an owned read-only stylesheet for one block, with selector matching and parsed keyframes, named decorators and sprites. See [stylesheet inspection](stylesheets.md#compile-and-inspect).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `LoadStyleSheetContainer` | Partial through `RmlUi.LoadStyleSheet` path, file and stream overloads and `LoadStyleSheetFromMemory` string and UTF-8 overloads. Stream and memory overloads accept `beginLineNumber` with a default of 1. The session methods create owned containers. `RmlStyleSheetContainer.Reload` and `ReloadFromMemory` replace an existing container's contents after a successful load and return the previous contents to the caller for disposal. Raw stream pointers remain outside the API. |
| `UpdateCompiledStyleSheet`, `GetCompiledStyleSheet` | Partial through same-named container methods. Compilation uses a context and can invalidate the previous compiled sheet. The returned `RmlStyleSheet` is a live view that resolves the current native sheet on each access. |
| `CombineStyleSheetContainer`, `MergeStyleSheetContainer` | Partial as `Combine` and `Merge`. `Merge` requires an uncompiled receiving container. The managed wrapper controls container ownership and disposal. Document `GetStyleSheetContainer` and `SetStyleSheetContainer` use copies. |

## StyleSheet.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StyleSheet.h). A document, element or container can expose a live read-only `RmlStyleSheet` view. The results of the inspection methods below are snapshots.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetNamedDecorator`, `GetKeyframes`, `GetSprite` | Partial through same-named methods that return managed snapshots that survive regeneration. `RmlElementStyle.GetResolvedKeyframeProperty` uses the element's live stylesheet and the native keyframe resolver to inspect a block's longhand after variable substitution. |
| `GetElementDefinition` | Partial through `GetElementProperties(element)` for inspection and `CopyElementDeclarations(element)` for an owned native dictionary retaining matched properties, source locations, and pending variable shorthands. Direct `ElementDefinition` access remains internal. |
| `CombineStyleSheet`, `MergeStyleSheet`, `BuildNodeIndex` | Partial as `RmlStyleSheet.Combine`, which returns an owned disposable `RmlCompiledStyleSheet`, and its fluent `Merge` and `BuildNodeIndex` methods. The managed container has separate combine and merge operations. |
| `InstanceDecorators` | Partial through `RmlElement.InstanceDecorators`. This warms the active stylesheet's native instance cache for a parsed decorator or mask declaration and returns the instance count. Named rules and relative resources resolve against the same sheet and source used for drawing. The stylesheet retains the instances. Managed code does not borrow their native pointers or pair arbitrary sheets with a render manager. |

## Factory.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Factory.h). The managed API exposes loading, instancing and registry queries. Managed element instancer registration is implemented; other native instancer registration remains open.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Initialise`, `Shutdown` | Partial. The RmlUi session manages native initialization and shutdown, with no separate public factory lifecycle controls. |
| `RegisterContextInstancer` | Partial through `RmlUi.RegisterContextInstancer`, which registers a managed creation and release policy for ordinary native contexts. |
| `RegisterElementInstancer`, `GetElementInstancer` | Partial through `RmlUi.RegisterElementInstancer`, `ReplaceElementInstancer` and `HasElementInstancer`. Registration requires an unused tag. Replacement requires an active managed custom tag and retains earlier factories for existing elements. Lua `rmlui:RegisterTag` also supports named replacement. Instancer pointers remain native. |
| `InstanceContext`, `InstanceDocumentStream` | Partial through context creation and document loading, including [named native document roots](dom-and-events.md#named-document-roots) created with the active body instancer. The context owns the resulting document. |
| `InstanceElement`, `InstanceElementText`, `InstanceElementStream` | Available through [same-named methods](stylesheets.md#building-a-subtree) on the proposed parent. The managed element tracks the originating document and any detached ownership. |
| `GetDecoratorInstancer`, `GetFilterInstancer`, `GetFontEffectInstancer` | Partial through `GetDecoratorSpecification`, `GetFilterSpecification` and `GetFontEffectSpecification`. These expose the registered instancer's property specification. |
| `RegisterDecoratorInstancer`, `RegisterFilterInstancer`, `RegisterFontEffectInstancer` | Available through `RegisterDecoratorInstancer`, `RegisterFilterInstancer` and `RegisterFontEffectInstancer`. `ReplaceDecoratorInstancer` and `ReplaceDecoratorInstancerWithResources` change the factory used for future decorator instancing under the original managed schema. Existing stylesheet cache entries retain their instances. Renderer shader and filter callbacks are separate APIs. |
| `InstanceStyleSheetString`, `InstanceStyleSheetFile`, `InstanceStyleSheetStream`, `ClearStyleSheetCache` | Partial through `LoadStyleSheetFromMemory`, `LoadStyleSheet`, and `ClearStyleSheetCache` on `RmlUi`, with managed inputs and owned disposable containers. |
| `ClearTemplateCache` | Available as `RmlUi.ClearTemplateCache`. |
| `RegisterEventInstancer`, `InstanceEvent` | Partial through `RmlUi.RegisterEventInstancer`, which can observe creation and release and override typed parameters of custom native events. Arbitrary native event allocation remains open. |
| `RegisterEventListenerInstancer`, `InstanceEventListener` | Available through [`RmlUi.RegisterEventListenerInstancer`](event-attributes.md#native-inline-event-handlers) and `ReplaceEventListenerInstancer` for native inline handlers. The latter replaces managed factories for future instancing. |
| `RegisterDataViewInstancer`, `RegisterDataControllerInstancer`, `InstanceDataView`, `InstanceDataController` | Partial through [managed XML binding registration](data-binding.md#custom-native-data-views-and-controllers). Native XML attachment supports nonstructural managed views with dependency tracking, structural views that consume unparsed templates and replace children, and target-local managed controllers with model-address writes. Direct detached native instancing remains open. |
| `IsStructuralDataView`, `GetStructuralDataViewAttributeNames` | Available through same-named `RmlUi` methods. |

## Internal document header

There is no `Include/RmlUi/Core/DocumentHeader.h` in the pinned tree. The internal [Source/Core/DocumentHeader.h](https://github.com/mikke89/RmlUi/blob/6.3/Source/Core/DocumentHeader.h) defines public class members `MergeHeader`, `MergePaths`, and `MergeResources`, but it is not a public installed header and is not included in the checker. A native document header object and these merge methods are not exposed as managed APIs.
