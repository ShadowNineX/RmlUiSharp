# RmlUi 6.3 public API inventory

This inventory compares the pinned 6.3 headers with the current managed source. It records public function names and overload families, not a claim that every overload, behavior or platform is tested. Constructors, destructors, conversion operators, protected hooks and private members are outside this list. Public functions labeled internal by upstream are included. Inherited APIs appear in their declaring header. The managed names below refer to `RmlUiSharp` unless otherwise qualified.

**Available** means a corresponding managed operation exists. **Partial** means the operation or overload family is narrower or differs in ownership, arguments, result or timing. **Gap** means no corresponding public managed operation was found. Equivalent operations are identified explicitly rather than assumed to have identical signatures.

See also the [interface and event inventory](interface-inventory.md) and [control inventory](control-inventory.md). Run `dotnet run --file tools/inventory.cs` from the repository root after the pinned sources have been fetched. The check finds public declaration names missing from the appropriate section below. It is a lightweight line-based check, not a C++ parser or a semantic parity test. Review overloads, multiline declarations, templates, inherited members and managed behavior manually. On an upstream or API change, update this document and run the check, then verify the bridge, documentation and tests independently.

If the NuGet audit service is unavailable during an offline check, add `-p:NuGetAudit=false`. The checker itself has no package dependencies.

## Core.h

[Pinned Core.h](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Core.h) · managed implementation in [RmlUi.cs](../src/RmlUiSharp/RmlUi.cs), [runtime APIs](../src/RmlUiSharp/RmlUi.Runtime.cs) and [font APIs](../src/RmlUiSharp/Fonts.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Initialise`, `Shutdown`, `GetVersion` | Available through `RmlUi.Create` or builder, `Dispose`, `Version`. One process-wide thread-affine session. |
| `SetSystemInterface`, `SetRenderInterface`, `SetFileInterface`, `SetFontEngineInterface` | Partial through builder configuration. Managed callbacks and native renderer adapters have their own contracts and are installed at session creation. |
| `GetSystemInterface`, `GetRenderInterface`, `GetFileInterface`, `GetFontEngineInterface` | Partial through `SystemInterface`, `Renderer`, `NativeRenderer`, `FileInterface` and `FontEngine`. The managed host instances are exposed. A null value means no managed instance was supplied. |
| `SetTextInputHandler`, `GetTextInputHandler` | Available through `WithTextInputHandler` at startup, `RmlUi.SetTextInputHandler` at runtime and the `TextInputHandler` property. Runtime changes set or clear the native default for future contexts. The property exposes the managed handler. |
| `CreateContext`, `RemoveContext`, `GetContext`, `GetNumContexts` | Partial through `CreateContext`, `RemoveContext`, `GetContext`, `ContextCount`. Each context can override the default renderer and text input handler. An invalid index throws in C# and returns null in C++. |
| `LoadFontFace` | Partial through `LoadFont` path, bytes and stream overloads. Managed validation and ownership differ. |
| `RegisterPlugin`, `UnregisterPlugin` | Partial through `RegisterPlugin`, `UnregisterPlugin` and `WithPlugin`. [Managed plugins](plugins.md) receive lifecycle notifications with snapshots. Optional packages install selected native plugins. |
| `RegisterEventType` | Available through `RegisterEventType`. |
| `GetTextureSourceList`, `ReleaseTextures`, `ReleaseTexture`, `ReleaseCompiledGeometry`, `ReleaseFontResources`, `ReleaseRenderManagers` | Available through same-named managed operations. Texture and geometry release can target one renderer or all renderers. |

## Context.h

[Pinned Context.h](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Context.h) · [RmlContext](../src/RmlUiSharp/RmlContext.cs), [document APIs](../src/RmlUiSharp/RmlContext.Documents.cs), [hit testing](../src/RmlUiSharp/RmlContext.HitTesting.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetName`, `SetDimensions`, `GetDimensions`, `SetDensityIndependentPixelRatio`, `GetDensityIndependentPixelRatio`, `Update`, `Render` | Available as `Name`, `Resize`, `Dimensions`, `SetScale`, `Scale`, `Update`, `Render`. Managed methods throw on errors. |
| `CreateDocument`, `LoadDocument`, `LoadDocumentFromMemory`, `UnloadDocument`, `UnloadAllDocuments`, `GetDocument`, `GetNumDocuments` | Partial through document creation, path, stream and memory overloads, unload and lookup methods. Bounded stream loading consumes one declared segment and leaves the caller's stream open. Managed streams and tracked lifetimes differ from native pointers. |
| `EnableMouseCursor`, `ActivateTheme`, `IsThemeActive` | Available as `EnableMouseCursor`, `SetTheme`, `IsThemeActive`. |
| `GetHoverElement`, `GetFocusElement`, `GetElementAtPoint` | Available through `HoverTarget`, `FocusTarget` and `HitTest`, including the read-only synthetic context root when RmlUi returns it. `HoverElement`, `FocusElement` and `GetElementAtPoint` expose document elements. |
| `GetRootElement` | Available as `RootElement`, a context-owned read-only view of the native tag, ID, bounds and document tree. `RmlContext.DispatchEvent` targets the synthetic root directly. |
| `PullDocumentToFront`, `PushDocumentToBack` | Partial through `RmlDocument.PullToFront` and `PushToBack`. |
| `UnfocusDocument`, `AddEventListener`, `RemoveEventListener` | Available through `UnfocusDocument`, `Subscribe`, `Intercept` and subscription disposal on the context. |
| `ProcessKeyDown`, `ProcessKeyUp`, `ProcessTextInput`, `ProcessMouseMove`, `ProcessMouseButtonDown`, `ProcessMouseButtonUp`, `ProcessMouseWheel`, `ProcessMouseLeave`, `ProcessTouchMove`, `ProcessTouchStart`, `ProcessTouchEnd`, `ProcessTouchCancel`, `IsMouseInteracting` | Partial through corresponding `Key`, `TextInput`, `Mouse` and `Touch` methods and `IsMouseInteracting`. The key identifiers match `Input.h` and extra mouse buttons accept native integer indices. `TextInput` accepts strings, Unicode scalars, non-surrogate characters and ASCII bytes. |
| `SetDefaultScrollBehavior` | Available through [SetDefaultScrollBehavior](scrolling.md). |
| `GetTextInputHandler` | Available as `TextInputHandler`, which exposes the managed handler selected at context creation. |
| `GetRenderManager` | Available through `RmlContext.GetRenderManager`, which returns a context-checked manager identity and supports file texture lookup. |
| `SetInstancer` | Partial. `RmlUi.RegisterContextInstancer` lets the pinned native factory associate its managed-backed instancer with newly created contexts. Existing contexts retain their original instancer. |
| `CreateDataModel`, `GetDataModel`, `GetDataModels`, `RemoveDataModel` | Partial. `CreateDataModel`, `GetDataModel`, `GetDataModels` and `RemoveDataModel` cover C# models. `CreateDataModelWithRegistry` accepts a session-owned native registry shared by explicit and attributed models across contexts. Either creation method can enable late variable binding. `GetDataModelNames` and `RemoveNativeDataModel` also work with extension-created models. Arbitrary borrowed C++ registries remain outside the managed contract. |
| `SetDocumentsBaseTag`, `GetDocumentsBaseTag`, `RequestNextUpdate`, `GetNextUpdateDelay` | Available as `DocumentsBaseTag`, `RequestNextUpdate`, `NextUpdateDelay`. `RegisterDocumentRootTag` supplies named native roots using the active body instancer. |

## ElementDocument.h

[Pinned ElementDocument.h](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementDocument.h) · [RmlDocument](../src/RmlUiSharp/RmlDocument.cs). Inherited `Element` members are listed in the next section.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetContext` | Available as `Context`. |
| `ProcessHeader` | Available as [`RmlDocument.ProcessHeader(RmlDocumentHeader)`](dom-and-events.md#document-headers) with ordered native templates, inline and linked RCSS, and scripting resources. `ProcessParsedHeader` also applies an owned parser snapshot with its resolved stylesheet and script links. Scripts use the active document scripting plugin. |
| `GetStyleSheet`, `GetStyleSheetContainer`, `SetStyleSheetContainer` | Available as same-named [document methods](stylesheets.md) using live views and owned container copies. Use `ClearStyleSheetContainer` to remove the container and invalidate the document's style rules. |
| `SetTitle`, `GetTitle`, `GetSourceURL`, `ReloadStyleSheet`, `PullToFront`, `PushToBack`, `Show`, `Hide`, `Close`, `IsModal`, `UpdateDocument` | Available as `Title`, `SourceUrl`, `ReloadStyles`, stack methods, `Show`, `Hide`, `Close`, `IsModal`, `UpdateDocument`. |
| `CreateElement`, `CreateTextNode` | Available through same-named methods. Elements use tracked detached ownership and document checks. |
| `FindNextTabElement` | Available through the anchored overload with optional wraparound and the root-based directional overload for entering a document's tab sequence. |
| `LoadInlineScript`, `LoadExternalScript` | Same-named methods and native header dispatch support a [managed document script loader](lua.md#handling-document-scripts-in-managed-code) with fallback to document virtuals such as Lua. |

## Element.h

[Pinned Element.h](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Element.h) · [RmlElement](../src/RmlUiSharp/RmlElement.cs), [tree operations](../src/RmlUiSharp/RmlElement.Tree.cs), [events](../src/RmlUiSharp/RmlUi.Runtime.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Clone`, `AppendChild`, `InsertBefore`, `ReplaceChild`, `RemoveChild` | Partial through same-named managed methods. Insertions require detached roots owned by the same document, removed roots are retained until reinserted or released, and cloning a document is rejected. [`RmlDocument.AdoptElement`](dom-and-events.md#moving-a-subtree-between-documents) transfers eligible detached subtrees across live top-level documents and preserves their identities and listeners. Across contexts, the native render manager and display metrics must match. `RmlDocument.ImportElement` creates destination-owned detached copies of plain elements, text, registered managed elements, native forms, progress controls, selects, textareas and supported inputs within one UI session. It recreates widgets in the new document, preserves supported live values and allows eligible plain-text inputs with default editor state. Imported forms submit using their destination controls. |
| `SetClass`, `IsClassSet` | Available as `SetClass`, `HasClass`. The scoped `RmlEventEndpoint.HasClass` also reads the native class during synchronous dispatch. |
| `SetClassNames`, `GetClassNames`, `GetAddress` | Available as `SetClassNames`, `ClassNames` and `GetAddress`. |
| `GetStyleSheet` | Available through a live stylesheet view on the element. |
| `SetOffset`, `GetRelativeOffset`, `GetAbsoluteOffset` | Partial through the same-named [offset methods](layout.md#boxes-and-offsets). A non-null offset parent must be an ancestor in the same document. |
| `SetClipArea`, `GetClipArea`, `SetScrollableOverflowRectangle` | Available through `SetClipArea`, `ClipArea` and `SetScrollableOverflowRectangle`. |
| `SetBox`, `AddBox`, `GetBox`, `GetRenderBox`, `GetNumBoxes` | Available through immutable [box snapshots](style-inventory.md), the same-named methods and `BoxCount`. Out-of-range indices return the main box. |
| `GetFontFaceHandle` | Available as the borrowed `FontFaceHandle`. |
| `GetBaseline`, `GetZIndex`, `GetContainingBlock`, `GetLineHeight` | Available through the [Layout snapshot](layout.md). [Custom elements](stylesheets.md#custom-elements) can override the native baseline through `IRmlCustomElement.GetBaseline()`. |
| `GetIntrinsicDimensions`, `IsReplaced`, `IsPointWithinElement`, `Project` | Available through `TryGetIntrinsicDimensions`, `IsReplaced`, `IsPointWithin` and `TryProject`. Managed custom elements can supply intrinsic dimensions and override point containment using the native hit-test callback. |
| `IsVisible` | Available through `GetVisibility(includeAncestors)` and the ancestor-aware `IsVisible` property. |
| `SetProperty`, `RemoveProperty`, `GetProperty` | Partial through `SetStyle`, `RemoveStyle`, `GetStyle` and typed [GetStyleProperty](styles.md) snapshots. The ID overloads support reading, setting and removing longhands, setting shorthands, and custom session IDs. `TryGetParsedStyleProperty` copies a concrete cascaded longhand and `SetStyle(RmlParsedProperty)` applies it to an element. `SetStyles(RmlPropertyDictionary)` applies longhands, custom properties, and pending variable shorthands together without reparsing. |
| `GetLocalProperty` | Partial through `GetLocalStyle` by name and `GetLocalStyleProperty` snapshots by name or property ID. `TryGetParsedLocalStyleProperty` copies a concrete local longhand for reuse in the session. |
| `GetLocalStyleProperties`, `IterateLocalProperties` | Partial through same-named snapshot methods. The optional inheritance filter must belong to the same document. |
| `ResolveLength`, `ResolveNumericValue`, `GetPosition`, `GetFloat`, `GetDisplay` | Available through `ResolveLength`, `ResolveNumericValue` and the computed `Position`, `Float` and `Display` properties. |
| `Animate`, `AddAnimationKey` | Partial through [native animation](animation.md) with RCSS strings, `TimeSpan`, native curves, mixed curves and custom easing callbacks. The `RmlParsedProperty` overloads pass the property ID and parsed values directly. |
| `SetPseudoClass`, `IsPseudoClassSet` | Available as `SetPseudoClass`, `HasPseudoClass`. The scoped `RmlEventEndpoint.HasPseudoClass` also reads the native pseudo-class during synchronous dispatch. |
| `ArePseudoClassesSet`, `GetActivePseudoClasses` | Available through `HasPseudoClasses` and `ActivePseudoClasses`. The former checks each requested name using the native single-name operation. |
| `SetAttribute`, `GetAttribute`, `HasAttribute`, `RemoveAttribute` | Partial through string and [typed attributes](attributes.md) with native conversion and fallback values. The scoped `RmlEventEndpoint.TryGetAttribute` copies supported stored variants during synchronous dispatch. Engine-owned variants remain native. |
| `GetNumAttributes`, `GetFocusLeafNode`, `GetContext`, `GetOwnerDocument` | Available through `AttributeCount`, `FocusLeaf`, `Context` and `OwnerDocument`. |
| `SetAttributes`, `GetAttributes` | Partial through bulk updates and read-only snapshots. Scalars, vectors and colors retain their types. Opaque engine objects read as null. |
| `GetRenderManager` | Available through `RmlElement.GetRenderManager`. Returns null for a detached element and identifies the same manager as its context when attached. |
| `GetTagName`, `GetId`, `SetId` | Available as `TagName`, `ElementId` and `SetElementId`. |
| `GetAbsoluteLeft`, `GetAbsoluteTop`, `GetOffsetWidth`, `GetOffsetHeight` | Partial through components of `Bounds`. |
| `GetClientLeft`, `GetClientTop`, `GetClientWidth`, `GetClientHeight`, `GetOffsetParent`, `GetOffsetLeft`, `GetOffsetTop`, `GetScrollWidth`, `GetScrollHeight` | Available through `Layout.Client`, `Layout.Offset`, `Layout.ScrollSize` and `OffsetParent` within the document. |
| `GetStyle` | Partial through `RmlElement.GetStyle()`. The live view exposes specified declarations, locally resolved longhands, full inline dictionary copies, relative length resolution and pending style state. Arbitrary native style objects, mutation of internal caches and the computed-style lifecycle remain in Core. |
| `GetScrollLeft`, `GetScrollTop`, `SetScrollLeft`, `SetScrollTop` | Available as `ScrollLeft`, `ScrollTop`, `SetScrollLeft` and `SetScrollTop`, alongside the combined `ScrollOffset` and `SetScroll`. Each single-axis native setter clamps the offset and dispatches a scroll event only on change. |
| `GetParentNode`, `Closest`, `GetNextSibling`, `GetPreviousSibling`, `GetChild`, `GetNumChildren` | Partial as `Parent`, `Closest`, sibling properties, `GetChild` and `ChildCount`. Use `GetChildCount(true)` and `GetChildView(index, includeNonDom: true)` to count and inspect live native children, including internal widget children. `GetChildSnapshot` copies a child's tag and ID. Ordinary live traversal stays within the owning document. `RmlEventEndpoint.TryGetParent` follows the native parent up to the context root during synchronous dispatch. |
| `GetFirstChild`, `GetLastChild`, `HasChildNodes` | Available as `FirstChild`, `LastChild` and `HasChildNodes`. |
| `GetInnerRML`, `SetInnerRML` | Available as `InnerRml` and `SetInnerRml`. Managed custom elements can implement `IRmlCustomElementMarkup` to supply or consume content or delegate to the native DOM. `SetText` and `TextContent` provide plain-text behavior. |
| `Focus`, `Blur`, `Click` | Available through the fluent methods and `TryFocus(focusVisible)` to inspect the result. |
| `AddEventListener`, `RemoveEventListener`, `DispatchEvent` | Partial through `On`, `Subscribe`, `Intercept`, subscription disposal and `DispatchEvent`. Listeners accept a native name or registered ID, including capture and synchronous endpoint interception. Named-parameter overloads can dispatch by ID or override interruptibility and bubble delivery for one invocation by name. Context dispatch targets the synthetic root. Engine-owned variants remain native. |
| `ScrollIntoView`, `ScrollTo` | Available through [ScrollIntoView and ScrollTo](scrolling.md) with native alignment, behavior and parentage. |
| `GetElementById`, `QuerySelector`, `QuerySelectorAll`, `Matches` | Available as `GetById`, `Query`, `QueryAll`, `Matches`. |
| `GetElementsByTagName`, `GetElementsByClassName` | Available through direct native tag and class searches in breadth-first order. |
| `Contains`, `GetEventDispatcherSummary`, `GetClosestScrollableContainer` | Available as `Contains`, `DispatcherSummary` and `ClosestScrollableContainer` within the document. |
| `SetInstancer`, `ProcessDefaultAction` | Partial: `RmlUi.RegisterElementInstancer` installs a native-owned custom element subclass; `IRmlCustomElement.OnDefaultAction` receives a snapshot during native default action dispatch. Direct mutation or triggering of these internal hooks remains unavailable. |
| `GetEventDispatcher`, `GetElementBackgroundBorder`, `GetElementScroll`, `GetTransformState`, `GetDataModel` | Internal. The pinned header groups these under Internal Functions. RmlUi owns the returned objects and can update or release them during dispatch, layout, rendering and document teardown. Managed subscriptions, scrolling, projection, and data binding expose the related behavior. |
| `GetComputedValues` | Partial through `RmlElement.GetComputedStyle`, which returns an owned snapshot of supported layout, rendering and interaction values. See the [computed value inventory](style-types-inventory.md#computedvaluesh) for individual fields. |

## DataModelHandle.h

[Pinned DataModelHandle.h](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataModelHandle.h) · [RmlDataModel](../src/RmlUiSharp/RmlDataModel.cs) and [property bindings](../src/RmlUiSharp/RmlDataModel.Properties.cs). This covers `DataModelHandle` and `DataModelConstructor`, not every type in other data model headers.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `IsVariableDirty`, `DirtyVariable`, `DirtyAllVariables` | Available as `IsDirty`, `DirtyVariable`, `DirtyAll`, with managed lifecycle checks. |
| `GetModelHandle` | Partial. `RmlDataModel` combines the managed binding and handle roles without exposing the native constructor or handle. |
| `Bind`, `BindFunc` | Partial through scalar and collection `Bind`, typed schemas, attributed members, and `BindFunc<T>`. `BindVariantFunc` exposes supported exact variants. `BindVariantSetter` accepts assignments without a getter. `BindWritableDataTree` permits changes to existing scalar leaves in an owned recursive snapshot. |
| `BindCustomDataVariable`, `RegisterArray` | Partial. [Collection bindings](data-binding.md#collections) use native custom variables and RmlUi's array definition for lists of scalars or objects with scalar members. `RegisterListMapDefinition` registers a reusable context-owned structure of read-only numeric lists. `BindListMap` and `ReplaceListMap` publish owned snapshots of those lists. Arbitrary native definitions remain open. |
| `BindEventCallback`, `RegisterTransformFunc` | Partial through [BindEventCallback, RmlCommand and RegisterTransform](data-binding.md#commands-and-transforms). Arguments and results are limited to supported variants and callbacks cannot re-enter RmlUi. |
| `RegisterStruct` | Partial through [collections of objects](data-binding.md#collections-of-objects). Row bindings own native structure definitions. [Fluent nested schemas](data-binding.md#nested-structures-and-collections) use native structure and array variable definitions with typed accessors. Reusable context recipes use `RegisterDataStructure<T>` for reference types and `RegisterDataValueStructure<T>` for value types. Native definitions remain scoped to the model. |
| `RegisterScalar`, `RegisterCustomDataVariableDefinition`, `GetDataTypeRegister` | Partial through `RegisterScalar<T, TValue>`, `RegisterScalarUpdate<T, TValue>` and `BindScalar<T>`. The update registration can decode assignments using the current bound value. Arbitrary definitions and direct registry access remain gaps. |

## Verification limits

Method names can recur in several headers. The checker verifies presence within each header's section, not whether the status is correct or whether every overload is represented. It cannot prove ABI compatibility, ownership safety, renderer support or test coverage. Compare the pinned declaration, bridge and managed implementation when changing any row, and run focused tests for the behavior actually exposed.
