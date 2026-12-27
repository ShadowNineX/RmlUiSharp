# Data binding

Create a model and bind its variables before loading documents that reference it. Use the same context to update the document after changing values.

```csharp
using var ui = RmlUi.Create();
using var context = ui.CreateContext("main", 800, 600);
using var model = context.CreateDataModel("view")
    .Bind("name", "Tails")
    .Bind("score", 12.0)
    .Bind("active", true);

using var document = context.LoadDocumentFromMemory("""
    <rml><body data-model="view">
      <p>Hello {{name}}. Score {{score}}</p>
      <input type="text" data-value="name" />
      <div data-if="active">Ready</div>
    </body></rml>
    """).Show();

context.Update();
model.Set("score", 42.0);
context.Update();
string currentName = model.GetString("name");
```

The supported scalar types are strings, finite `double` values and Booleans. Choose a type when binding and use the matching `Set` and `GetString`, `GetNumber` or `GetBoolean` methods. A mismatched type, duplicate name or unknown variable produces an `RmlException`. Numeric inputs passed from C# reject NaN and infinity. Names and strings reject embedded NUL characters.

The native model owns the variable storage. RmlUi form controls can write to bound values, and the managed getters observe those changes after input processing. `Set` marks the named variable dirty. Call `context.Update()` to apply model changes to views. `IsDirty` observes a variable's dirty state, and `DirtyAll` requests that all bound views refresh on the next update.

The model is owned by its context and must be used on the RmlUi session's creating thread. Disposing it removes the native model and detaches it from documents. Disposing the context or session also invalidates it. Create a new model after removal if the same name is needed again. Bindings do not expose managed references or native pointers.

Arrays, custom structures, event callbacks, transform functions and arbitrary C# property binding are not supported by this API yet. RmlUi expressions and built-in views operate on the exposed scalar values. Consult the coverage inventory for the remaining upstream data model surface.
