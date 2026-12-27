# Data binding

Start with a class derived from `RmlObservableObject`. Mark the values you want to expose with `[RmlBind]` and call `SetProperty(ref field, value)` in their setters. Bind the model before loading your document. Set properties normally and keep calling `context.Update()` in your frame loop.

## Bind a C# view model

```csharp
using RmlUiSharp;

using var ui = RmlUi.Create();
using var context = ui.CreateContext("main", 800, 600);
var player = new Player();
using var model = context.CreateDataModel(player);

using var document = context.LoadDocumentFromMemory("""
    <rml><body data-model="player">
      <input id="name" type="text" data-value="name"/>
      <p>{{name}} — Score {{score}}</p>
    </body></rml>
    """).Show();
context.Update();

player.Score += 10;
context.Update();

[RmlModel("player")]
public sealed class Player : RmlObservableObject
{
    [RmlBind("name")]
    public string PlayerName { get; set => SetProperty(ref field, value); } = "Miles";

    [RmlBind]
    public int Score { get; set => SetProperty(ref field, value); }
}
```

- Only public instance properties marked with `[RmlBind]` are exposed. A name such as `DisplayName` becomes `display_name`. Pass an explicit alias to override it.
- `context.CreateDataModel("menu", player)` supplies the model name directly. This also works without `[RmlModel]`.
- Supported property types are `string`, `bool`, `int`, `float` and `double`. A null string reads as empty. Numbers must be finite. Fractional or out-of-range values cannot be written to an integer.
- A public setter enables two-way binding. Editing the input calls `PlayerName`'s setter. A getter-only property, an init-only property or a property with a private setter is read-only. Property exceptions propagate to the calling managed operation.
- `SetProperty` compares the old and new values and uses the caller's property name for change notifications. It returns true when the value changes. If a change also affects a computed property, call `OnPropertyChanged(nameof(Heading))` for that property.
- The same mechanism works on classes implementing `INotifyPropertyChanged`. Raise the event with the C# property name. Null or empty names refresh all marked properties. RmlUiSharp maps names to RML aliases and delivers the pending changes before the next update.
- Registration inspects the public properties of the declared generic type once and creates typed delegates. Pass the concrete type when attributes live on a derived class. No assembly scanning or dynamic code generation is required. Keep accessors free of calls back into RmlUi, since they run inside a native callback.

Use [attributed event handlers](event-attributes.md) for controller methods such as a save button click.

## Advanced control

When your engine tracks changes itself, you can bind a plain class and call `model.DirtyVariable("score")` with the RML name, or `model.DirtyAll()` after a batch. This is optional with `SetProperty`. Fluent bindings and attributed properties share RmlUi's `DataModelConstructor::BindFunc` and can coexist on one model.

### Bind individual values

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

The fluent scalar types are strings, finite `double` values and Booleans. Choose a type when binding and use the matching `Set` and `GetString`, `GetNumber` or `GetBoolean` methods. A mismatched type, duplicate name or unknown variable produces an `RmlException`. Numeric inputs passed from C# reject NaN and infinity. Names and strings reject embedded NUL characters.

For individual values the native model owns the variable storage. For marked properties the C# object owns it. RmlUi form controls can write to bound values, and the managed getters observe those changes after input processing. `Set` marks the named variable dirty. Call `context.Update()` to apply model changes to views. `IsDirty` observes a variable's dirty state, and `DirtyAll` requests that all bound views refresh on the next update.

The model is owned by its context and must be used on the RmlUi session's creating thread. Disposing it removes the native model and detaches it from documents. Disposing the context or session also invalidates it. Create a new model after removal if the same name is needed again. Bindings do not expose managed references or native pointers.

Arrays, nested structures, native data-event callbacks and custom transform functions remain open. RmlUi expressions and built-in views operate on the exposed scalar values. Consult the coverage inventory for the remaining upstream data model surface.
