# RmlUi 6.3 factory and utility API inventory

This inventory compares the pinned public headers with the managed factory, element and stream APIs. Available means a corresponding managed operation exists. Partial means an overload, signature, ownership or behavior differs. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete behavioral parity.

Run `dotnet run --file tools/inventory.cs` from the repository root to check declaration names across inventory pages. The checker reads individual lines rather than parsing C++. Constructors, destructors, operators, public fields, macros, templates, multiline declarations, overloads, inherited members and behavior need manual review. If offline NuGet audit fails, add `-p:NuGetAudit=false`. See also the [core API inventory](api-inventory.md) and [host interface inventory](interface-inventory.md).

## ContextInstancer.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ContextInstancer.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `InstanceContext`, `ReleaseContext` | Partial through `RmlUi.RegisterContextInstancer` and `ReplaceContextInstancer`. The factory receives the context name and native text-input availability and can return a release action. Each context keeps its original release action. The bridge constructs the ordinary native context. Custom native subclasses and allocators remain open. |

## ElementInstancer.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementInstancer.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `InstanceElement`, `ReleaseElement` | Partial through `RmlElement.InstanceElement`, `RmlDocument.CreateElement`, `CreateTextNode`, `RmlElement.Append`, detached subtree operations and `ReleaseDetached`. Callers can select a registered instancer, pass the proposed parent and initial attributes and choose a tag. The [managed custom element API](stylesheets.md#custom-elements) registers and replaces session-owned instancers for custom tags, forwards the proposed parent and typed initial attributes, and releases per-instance behavior when the native element is destroyed. Native subclasses and built-in instancer pointers are owned by the engine. |
| `InitializeElementInstancerPools`, `ShutdownElementInstancerPools` | Internal helpers in the native `Detail` namespace. RmlUi manages these pools during session startup and shutdown. |

The header also declares pooled and templated native instancer implementations. They are not exposed as managed construction or memory-pool types.

`IRmlCustomElement` observes native `OnPropertyChange`, `OnPseudoClassChange`, `OnChildAdd` and `OnChildRemove` callbacks. Property IDs are borrowed for the callback. Child notifications carry a managed tag, ID and depth from the custom element. The depth follows the native notification range from the element itself through its grandchildren. Custom render callbacks can also submit a retained [mesh](graphics-inventory.md#geometryh) from their content box.

## EventInstancer.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/EventInstancer.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `InstanceEvent`, `ReleaseEvent` | Partial through `RmlUi.RegisterEventInstancer` and `ReplaceEventInstancer`. The factory receives a typed snapshot and can return a release action and parameter overrides for custom events. The bridge allocates the ordinary event, preserves its dispatch state, and uses the release action associated with that event. Custom native subclasses and allocators remain open. |

## EventListenerInstancer.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/EventListenerInstancer.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `InstanceEventListener` | Available through [`RmlUi.RegisterEventListenerInstancer`](event-attributes.md#native-inline-event-handlers) for inline `on*` attributes. `ReplaceEventListenerInstancer` changes future managed instancing while existing listeners stay attached. RmlUi owns native attachment and calls the managed listener synchronously. The managed factory and Lua require the same session-wide registration slot. |

## ElementText.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementText.h), [tree operations](../src/RmlUiSharp/RmlElement.Tree.cs), and [text node line controls](../src/RmlUiSharp/RmlElement.TextLines.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `SetText`, `GetText` | Available through `RmlElement.SetTextNodeText` and `GetTextNodeText` on native text nodes. The getter returns a managed copy of the node's raw text. The setter updates the node in place and preserves native layout invalidation behavior. |
| `GenerateLine` | Available through `RmlElement.GenerateTextLine` on native text nodes. The result includes native measurement, byte consumption and completion. Offsets use UTF-8 bytes at Unicode scalar boundaries. |
| `ClearLines`, `AddLine`, `SuppressAutoLayout`, `GetLines` | Available through `ClearTextLines`, `AddTextLine`, `SuppressTextAutoLayout`, and `GetTextLines` on native text nodes. Suppression prevents raw text changes from dirtying layout. An independent layout can still regenerate lines. |

`RmlElement.IsTextNode` identifies native text nodes. `RmlTextLine` snapshots the public native `Line` fields as text, local pixel baseline offset, and the cached pixel width. The managed read-only list owns its text and can outlive the native node. Manual baseline offsets accept up to ±16,777,216 pixels on each axis to leave room for native integer clipping bounds. The native `LineList` collection and borrowed C++ access remain internal.

## ElementScroll.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementScroll.h) and [managed scrolling](../src/RmlUiSharp/RmlScrolling.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Update`, `EnableScrollbar`, `DisableScrollbar`, `UpdateScrollbar`, `GetScrollbarSize`, `FormatScrollbars`, `UpdateProperties` | Available on [RmlElement](../src/RmlUiSharp/RmlElement.Scrollbars.cs). Use `UpdateScrollbarArrows` for repeat timers and `UpdateScrollbarProperties` for the widget styles. Layout may override manual visibility. |
| `GetScrollbar` | Partial through `GetScrollbar`. Returns a nullable snapshot of bounds and thickness. The native widget retains its non-DOM element, which cannot be detached or mutated through this snapshot. |

Use `RmlScrollbarOrientation.Vertical` or `Horizontal`. A disabled widget can still exist and report zero thickness.

## ElementUtilities.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementUtilities.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetElementById` | Available through `RmlElement.GetByExactId`, which queries the root and its descendants without expanding special ID tokens. |
| `GetElementsByTagName`, `GetElementsByClassName` | Available through same-named `RmlElement` queries, including an optional stop tag on the tag search. Results are owned managed snapshots in native breadth-first order. |
| `GetDensityIndependentPixelRatio` | Available through `RmlElement.DensityIndependentPixelRatio`, including the native fallback of 1 for elements without a context. |
| `GetStringWidth` | Available through `RmlElement.MeasureText`, including the preceding Unicode character for native kerning and shaping. |
| `GetBoundingBox` | Available through `RmlElement.TryGetWindowBounds` for each concrete box area and the native automatic area that includes box-shadow ink overflow. |
| `GetClippingRegion` | Available through `RmlElement.GetScissorRegion(forceClipSelf)` for the rectangular query and `RmlElementRenderContext.GetElementClipping` for the native rectangle and mask list of an element rendered in the same context and manager. The latter copies the meshes and leaves applied state intact. `GetActiveClipMasks` snapshots the already-applied operations. |
| `SetClippingRegion` | Partial through `RmlElementRenderContext.TryApplyElementClipping` during a custom-element render callback. It accepts the current element, an ancestor, or an element already rendered in the same context and manager. It replaces the scissor and native mask, and the callback restores its inherited drawing state when it returns. |
| `FormatElement`, `BuildBox`, `PositionElement` | Available through `RmlElement.FormatLayout`, `BuildLayoutBox` and `TryPositionInParent`. These use pinned native layout helpers with an optional inline box and native edge anchoring. `BuildLayoutBox` returns an owned snapshot. |
| `ApplyTransform` | Partial through `RmlElementRenderContext.TryApplyElementTransform` in a custom render callback. It accepts the current element, an ancestor, or an element already rendered in the same context and manager. |
| `ApplyDataViewsControllers` | Partial through `RmlElement.ApplyDataViewsAndControllers`. Applies new nonstructural views and controllers on a model-bound element using the pinned native factories. Bindings already attached on that element keep their original expressions and lifetime. Structural bindings use the ordinary attachment path. |

`RmlPositionAnchor` represents the native `PositionAnchor` flags and corner combinations.

## Stream.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Stream.h), [managed memory stream](../src/RmlUiSharp/RmlMemoryStream.cs), and [document loading](../src/RmlUiSharp/RmlContext.Documents.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Close`, `Length`, `Tell`, `Seek`, `Read` | Available for managed memory assets through `RmlMemoryStream.Close`, `Length`, `Position`, `Seek`, `Read`, and `ReadTo`. Explicit document, font and XML stream inputs are caller-owned. The [file interface](interface-inventory.md#fileinterfaceh) owns and closes streams returned to native callers. |
| `GetStreamMode`, `GetSourceURL`, `IsEOS`, `Peek` | Available for managed memory assets through `Mode`, `SourceUrl`, `EndOfStream`, and `Peek`. Document and standalone XML loaders use the stream's source label when no explicit override is supplied. |
| `Write`, `Truncate`, `PushFront`, `PushBack`, `PopFront`, `PopBack`, `IsReadReady`, `IsWriteReady` | Available through managed byte writes and `WriteFrom`, shortening, deque-style operations, and synchronous readiness on `RmlMemoryStream`. |

The managed stream uses .NET's signed seek offsets, bounds positions to the current length, and reports write readiness only for open writable streams. Native 6.3 subtracts its end-relative seek offset from the length. The managed mode covers read and write capabilities. Native asynchronous and append modes, C-string and native string overloads, protected stream setup, and general native stream objects retain their native interfaces. Managed text I/O uses `StreamReader`, `StreamWriter`, or an explicit encoding.

## Verification limits

Name presence alone does not establish semantic parity. Factory extension points, native memory ownership, callbacks, pointer lifetime and renderer or platform support require review against the pinned declarations and bridge. Check overloaded and multiline declarations manually when modifying these mappings.
