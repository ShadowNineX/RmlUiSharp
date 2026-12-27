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

A handler must be a public, non-generic instance method returning `void`. It can take no parameters or one `RmlEvent` by value. Multiple attributes on one method register multiple handlers. A null selector attaches to the document root. Otherwise every current descendant matching the selector is bound. A selector with no matches causes an exception. All handlers and targets are validated before any listeners are attached.

`BindEvents<T>` discovers public methods on the declared type `T`. Pass a controller with its concrete static type when its derived methods carry attributes. Public methods are annotated for trimming and Native AOT. The binding does not scan assemblies or create controllers dynamically.

Bindings are a snapshot. Elements added later do not acquire handlers automatically. Dispose the returned subscription to stop listening early. RmlUi also detaches listeners on destruction. A detached subtree kept for reuse may retain them. Bind and dispose on the session's owning thread. Handlers run after native event dispatch, using the same deferred behavior as `RmlElement.Subscribe`.
