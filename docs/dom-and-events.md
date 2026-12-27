# DOM, events and input

A context owns documents. A document exposes its root and supports ID and selector queries. `Append` returns the new child, while setters return the element for chaining.

```csharp
var status = document["status"];
status.SetText("Ready").SetClass("active").SetStyle("color", "white");
var child = status.Append("span").SetText("!");
using var subscription = document["button"].Subscribe("click", e =>
    status.SetText($"Clicked {e.TargetId}"));
```

`SetText` inserts plain text. `SetInnerRml` parses markup and replaces children, so only use trusted markup. Replacing children through markup changes, closing a document or disposing its context invalidates affected `RmlElement` references. Query again after structural changes. `Value` and `SetValue` apply to form controls. `Bounds` reflects layout, so update the context before relying on it.

## Detached elements

Create elements and text nodes through the document, then insert them into an element from the same document. `AppendChild` and `InsertBefore` transfer a detached root to the parent. `RemoveChild` and `ReplaceChild` return the removed subtree as a detached root, which can be reinserted or released. `Clone` creates another detached root.

```csharp
var item = document.CreateElement("span").SetClass("label");
item.AppendChild(document.CreateTextNode("Ready"));
document["status"].AppendChild(item);

var removed = document["status"].RemoveChild(item);
document["status"].InsertBefore(removed);
```

`IsDetached` is true for roots and descendants in a detached subtree. Call `ReleaseDetached` only on a detached root that is no longer needed. Releasing it invalidates every reference to that subtree. Detached roots are also released when their originating document, context or session closes. Insertion rejects a different originating document and cycles. `TextContent` reads raw text recursively. `AppendChild` can also create a non-DOM child with `dom: false`.

Use [event attributes](event-attributes.md) to register controller methods in one call. `On` keeps the listener until RmlUi detaches it. A subtree held by `RemoveChild` can retain its listeners. `Subscribe` returns a disposable subscription for earlier cancellation. Event data currently contains type, target ID and value. Native events are queued and managed handlers are dispatched after native input, `Click`, or `Update` returns, before the managed call returns. Handlers can edit the DOM. `DispatchEvents` also drains the queue explicitly. These deferred handlers cannot synchronously cancel the native event that already occurred.

Forward mouse position, buttons, wheel, leave, key transitions and text input from the window system using the context methods. Send text separately from key events so composed text works. The returned boolean is RmlUi's propagation result, where `true` means the input may propagate to the application. Forward coordinates in the context's pixel space. Call `Update` once per frame before rendering and after input or DOM changes, then call `Render`. All session operations and subscription disposal belong on the creating thread.
