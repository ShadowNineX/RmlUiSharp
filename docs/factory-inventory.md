# RmlUi 6.3 factory and utility API inventory

This inventory compares the pinned public headers with the managed factory, element and stream APIs. Available means a corresponding managed operation exists. Partial means an overload, signature, ownership or behavior differs. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete behavioral parity.

Run `dotnet run --file tools/inventory.cs` from the repository root to check declaration names across inventory pages. The checker reads individual lines rather than parsing C++. Constructors, destructors, operators, public fields, macros, templates, multiline declarations, overloads, inherited members and behavior need manual review. If offline NuGet audit fails, add `-p:NuGetAudit=false`. See also the [core API inventory](api-inventory.md) and [host interface inventory](interface-inventory.md).

## ContextInstancer.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ContextInstancer.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `InstanceContext`, `ReleaseContext` | Gap for custom native context instancers. `RmlUi.CreateContext`, `RmlUi.RemoveContext` and `RmlContext.Dispose` create and release ordinary contexts but do not supply a custom native context subclass or its allocator. |

## ElementInstancer.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementInstancer.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `InstanceElement`, `ReleaseElement` | Partial through `RmlElement.InstanceElement`, `RmlDocument.CreateElement`, `CreateTextNode`, `RmlElement.Append`, detached subtree operations and `ReleaseDetached`. Callers can select a registered instancer, pass the proposed parent and initial attributes and choose a tag. The [managed custom element API](stylesheets.md#custom-elements) registers a session-owned native instancer, forwards the proposed parent and typed initial attributes, and releases per-instance behavior when the native element is destroyed. Arbitrary native subclass constructors and replacement of built-in instancers remain open. |
| `InitializeElementInstancerPools`, `ShutdownElementInstancerPools` | Internal helpers in the native `Detail` namespace. RmlUi manages these pools during session startup and shutdown. |

The header also declares pooled and templated native instancer implementations. They are not exposed as managed construction or memory-pool types.

`IRmlCustomElement` observes native `OnPropertyChange`, `OnPseudoClassChange`, `OnChildAdd` and `OnChildRemove` callbacks. Property IDs are borrowed for the callback. Child notifications carry a managed tag, ID and depth from the custom element. The depth follows the native notification range from the element itself through its grandchildren. Custom render callbacks can also submit a retained [mesh](graphics-inventory.md#geometryh) from their content box.

## EventInstancer.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/EventInstancer.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `InstanceEvent`, `ReleaseEvent` | Gap for implementing or registering a native event instancer. `RmlElement.DispatchEvent` and `RmlUi.RegisterEventType` expose event dispatch and registration, not custom native allocation or event subclasses. |

## EventListenerInstancer.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/EventListenerInstancer.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `InstanceEventListener` | Available through [`RmlUi.RegisterEventListenerInstancer`](event-attributes.md#native-inline-event-handlers) for inline `on*` attributes. RmlUi owns native attachment and calls the managed listener synchronously. The managed factory and Lua require the same session-wide registration slot. |

## ElementText.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementText.h) and [tree operations](../src/RmlUiSharp/RmlElement.Tree.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `SetText`, `GetText` | Partial through `RmlDocument.CreateTextNode`, `RmlElement.TextContent` and `SetText`. These are general managed tree operations rather than an exposed native `ElementText` object, and setting element text can replace child nodes. |
| `GenerateLine`, `ClearLines`, `AddLine`, `SuppressAutoLayout`, `GetLines` | Gap. Text line generation, line lists and native layout suppression are not public managed operations. |

The native public `Line` struct and `LineList` alias have no corresponding public managed text-line list. A managed text-run from the font engine interface is not an `ElementText.Line` replacement.

## ElementScroll.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementScroll.h) and [managed scrolling](../src/RmlUiSharp/RmlScrolling.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Update`, `EnableScrollbar`, `DisableScrollbar`, `UpdateScrollbar`, `GetScrollbar`, `GetScrollbarSize`, `FormatScrollbars`, `UpdateProperties` | Gap as direct operations on a native `ElementScroll` object. RmlUi manages scrollbar widgets and their layout internally. Managed element scrolling, scroll offsets and CSS overflow styles do not expose scrollbar creation, internal elements or per-orientation formatting. |

The native `Orientation` enum belongs to this unexposed helper. Context updates and CSS styling are higher-level behavior rather than substitutes for its public methods.

## ElementUtilities.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementUtilities.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetElementById` | Partial through `RmlElement.GetById` and document ID lookup. The standalone utility, including its exact root and tree semantics, is not directly exposed. |
| `GetElementsByTagName`, `GetElementsByClassName` | Partial through same-named `RmlElement` descendant queries. The tag utility's `stop_tag` argument and caller-supplied output list are not exposed. |
| `GetDensityIndependentPixelRatio` | Partial through a context's scale APIs. There is no standalone element utility with the native detached-element fallback. |
| `GetStringWidth` | Available through `RmlElement.MeasureText`, including the preceding Unicode character for native kerning and shaping. |
| `GetBoundingBox` | Available through `RmlElement.TryGetWindowBounds` for each concrete box area and the native automatic area that includes box-shadow ink overflow. |
| `GetClippingRegion` | Partial through `RmlElement.GetScissorRegion(forceClipSelf)` for the rectangular query. Native clip-mask geometry is not exposed. |
| `SetClippingRegion` | Gap for directly changing a render manager's clipping state. |
| `FormatElement`, `BuildBox`, `PositionElement` | Gap as standalone layout utilities. Box snapshots and `SetBox` or `SetOffset` are lower-level element operations and do not implement these helpers. |
| `ApplyTransform`, `ApplyDataViewsControllers` | Gap as standalone native utilities. Renderer transforms and data-model bindings do not expose these utility calls. |

`PositionAnchor` and its bit flags are not exposed as an equivalent managed utility argument.

## Stream.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Stream.h) and [document loading](../src/RmlUiSharp/RmlContext.Documents.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Close`, `Length`, `Tell`, `Seek`, `Read` | Partial through caller-provided `System.IO.Stream` inputs and the managed file interface. Explicit document, font and stylesheet stream inputs remain owned by the caller. Streams returned by the file interface are owned and closed by the bridge. This is not a public wrapper for native `Rml::Stream` or its overloads. |
| `GetStreamMode`, `GetSourceURL`, `IsEOS`, `Peek` | Gap as direct native stream operations. Managed load methods accept source URLs separately where supported, and standard .NET streams have their own capabilities and positions. |
| `Write`, `Truncate`, `PushFront`, `PushBack`, `PopFront`, `PopBack`, `IsReadReady`, `IsWriteReady` | Gap for native write, queue and asynchronous readiness operations. Managed input streams and their underlying .NET methods are not direct RmlUi stream APIs. |

Native `StreamMode` flags, stream-to-stream and string overloads, and protected stream setup are not exposed as a managed native-stream interface. The file interface has a separate [inventory](interface-inventory.md).

## Verification limits

Name presence alone does not establish semantic parity. Factory extension points, native memory ownership, callbacks, pointer lifetime and renderer or platform support require review against the pinned declarations and bridge. Check overloaded and multiline declarations manually when modifying these mappings.
