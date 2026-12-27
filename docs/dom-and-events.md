# DOM, events and input

A context owns documents. A document exposes its root and supports ID and selector queries. `Append` returns the new child, while setters return the element for chaining.

```csharp
var status = document["status"];
status.SetText("Ready").SetClass("active").SetStyle("color", "white");
var child = status.Append("span").SetText("!");
using var subscription = document["button"].Subscribe("click", e =>
    status.SetText($"Clicked {e.TargetId}"));
```

`SetText` inserts plain text. `SetInnerRml` parses markup and replaces children, so only use trusted markup. Replacing children, removing elements through markup changes, closing a document or disposing its context invalidates affected borrowed `RmlElement` references. Query again after structural changes. `Value` and `SetValue` apply to form controls. `Bounds` reflects layout, so update the context before relying on it.

`On` keeps the listener until its element is detached. `Subscribe` returns a disposable subscription for earlier cancellation. Event data currently contains type, target ID and value. Native events are queued and managed handlers are dispatched after native input, `Click`, or `Update` returns, before the managed call returns. Handlers can edit the DOM. `DispatchEvents` also drains the queue explicitly. These deferred handlers cannot synchronously cancel the native event that already occurred.

Forward mouse position, buttons, wheel, leave, key transitions and text input from the window system using the context methods. Send text separately from key events so composed text works. The returned boolean is RmlUi's propagation result, where `true` means the input may propagate to the application. Forward coordinates in the context's pixel space. Call `Update` once per frame before rendering and after input or DOM changes, then call `Render`. All session operations and subscription disposal belong on the creating thread.
