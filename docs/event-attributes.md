# Attributed event handlers

`context.LoadView("menu.rml", model)` automatically connects `[RmlOn]` methods on the model. For a separate controller, use `RmlOn` to connect public controller methods to elements already present in a document. Bind after loading the document and retain the returned subscription for as long as the handlers are needed.

```csharp
using RmlUiSharp;

var controller = new MenuController();
using var bindings = document.BindEvents(controller);

public sealed class MenuController
{
    [RmlOn("click", "#save")]
    public void Save(RmlEvent e)
    {
        Console.WriteLine($"Clicked {e.TargetId}");
    }

    [RmlOn("click")]
    public void AnyDocumentClick() { }
}
```

A handler must be a public, non-generic instance method returning `void`. It can take no parameters or one `RmlEvent` by value. Multiple attributes on one method register multiple handlers. A null selector attaches to the document root. Use `[RmlOn("click", "#menu", Capture = true)]` to capture a descendant event before its target. The handler itself is deferred. Otherwise every current descendant matching the selector is bound. A selector with no matches causes an exception. All handlers and targets are validated before any listeners are attached.

`BindEvents<T>` discovers public methods on the declared type `T`. Pass a controller with its concrete static type when its derived methods carry attributes. Public methods are annotated for trimming and Native AOT. The binding does not scan assemblies or create controllers dynamically.

For [data model commands](data-binding.md#commands-and-transforms), including dynamically generated rows, use `[RmlCommand]` and an RML `data-event-click` expression. For synchronous cancellation, use [Intercept](dom-and-events.md#events).

Bindings are a snapshot. Elements added later do not acquire handlers automatically. Dispose the returned subscription to stop listening early. RmlUi also detaches listeners on destruction. A detached subtree kept for reuse may retain them. Bind and dispose on the session's owning thread. Handlers run after native event dispatch, using the same deferred behavior as `RmlElement.Subscribe`.

## Native inline event handlers

Register a factory before loading documents that use native inline handlers such as `onclick="launch"`. The factory receives the attribute value and the element's tag and ID at instancing time. Treat `Value` as a command name or interpret it in your application. Return null for values that the factory does not handle. RmlUi also calls the factory for inline attributes added or changed after document load.

```csharp
using RmlUiSharp;

using var ui = RmlUi.Create()
    .RegisterEventListenerInstancer(args => args.Value == "launch" ? new LaunchListener() : null);
using var context = ui.CreateContext("flight", 640, 480);
using var doc = context.LoadDocumentFromMemory("<rml><body><button onclick='launch'>Go</button></body></rml>").Show();

sealed class LaunchListener : IRmlInlineEventListener
{
    public RmlEventPropagation ProcessEvent(RmlEvent e)
    {
        Console.WriteLine($"Launch requested by {e.TargetId}");
        return RmlEventPropagation.Continue;
    }
}
```

Use `OnAttach` and `OnDetach` for lifecycle notifications. Attribute replacement or removal, document destruction, and session shutdown detach native listeners. Replacing an inline attribute with a typed value through `SetAttribute` or `SetAttributes` detaches the listener and preserves the new value's type. A retained detached element can keep its listener until the element is destroyed. `onclickcapture` listens during native capture. Keep capture and bubble versions of the same event attribute on separate elements because RmlUi 6.3 tracks inline listeners by event ID on each element.

The factory and listener run during native work. Keep their callbacks on the session thread and avoid calling into RmlUi from them. Use `RmlElement.Subscribe` for deferred handlers that edit the DOM. An inline listener can return `Stop` or `StopImmediate` to cancel an interruptible event. The session accepts one inline listener factory, and Lua uses the same slot.

Use `ReplaceEventListenerInstancer` to change a registered managed factory. The replacement creates listeners for fresh markup and for inline attributes added or changed on existing elements. Existing listeners continue receiving events until their normal detach. The Lua factory remains under the Lua plugin's ownership.

## Native event construction

Use `RmlUi.RegisterEventInstancer` to receive a snapshot before RmlUi constructs an event. Return null for ordinary native construction, or return an `RmlEventInstancePlan` with an optional release action. RmlUi calls the factory when dispatch requires an event object, including native events with listeners or default actions.

Use `ReplaceEventInstancer` to change a registered managed factory for future events. Each event keeps the parameter changes and release action that its factory supplied.

For a custom native event, the plan can add typed parameters or replace existing values. RmlUi reserves `mouse_x` and `mouse_y` for its coordinate projection. Event type, target, phase and propagation remain under native dispatch control. If the factory or parameter conversion fails, RmlUi dispatches the original event to synchronous listeners before the managed call reports the failure. If instancing or event release fails, deferred subscriptions queued by that native call are discarded. Notifications from earlier successful calls stay queued in order. Factory and release callbacks run synchronously and cannot call back into RmlUi.
