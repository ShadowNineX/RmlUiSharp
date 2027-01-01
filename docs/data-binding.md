# Data binding

Use a partial class with `[RmlModel]` and mark each property you want to expose with `[RmlBind]`. The compiler generates the setters. Change properties normally and keep calling `context.Update()` in your frame loop. No per-property refresh calls are needed.

## Bind a C# view model

```csharp
using RmlUiSharp;

using var ui = RmlUi.Create();
using var context = ui.CreateContext("main", 800, 600);
var player = new Player();
using var view = context.LoadViewFromMemory("""
    <rml><body data-model="player">
      <input id="name" type="text" data-value="name"/>
      <p>{{name}} — Score {{score}}</p>
    </body></rml>
    """, player).Show();
context.Update();

player.Score += 10;
context.Update();

[RmlModel("player")]
public sealed partial class Player
{
    [RmlBind("name")]
    public partial string PlayerName { get; set; } = "Miles";

    [RmlBind]
    public partial int Score { get; set; }
}
```

Use `context.LoadView("menu.rml", player)` for a path, `context.LoadView(stream, player, "menu.rml")` for a stream, or `context.LoadViewFromMemory(utf8, player)` for bytes. These call the same [document loaders](getting-started.md) as the fluent API. A view exposes `Document` and `ViewModel`. It owns the document, event subscriptions and RML data model. The C# object stays yours. Dispose the view before reusing the model name in the same context. To share one model across several documents, call `CreateDataModel` once and load each document independently.

Use `context.LoadViewWithModelName("wingmate.rml", player, "wingmate")` or `context.LoadViewFromMemoryWithModelName(markup, player, "wingmate")` to choose the registration name. Use `data-model="wingmate"` in the markup. The explicit name overrides `[RmlModel]`, so the same C# type can back several independent views with distinct names in one context. A view model loaded this way can also omit `[RmlModel]`.

To show a bound dialog with focus on the document itself, chain `context.LoadView("menu.rml", player).Show(RmlModalFlag.Modal, RmlFocusFlag.Document)`. Pass `RmlScrollFlag.None` as the third argument to leave scroll positions alone.

`context.GetDataModel(name)` finds a C#-created model, and `context.GetDataModels()` returns a snapshot keyed by name. `context.RemoveDataModel(name)` disposes a model created through the C# context API and returns whether it existed. Dispose a view as well if its model was removed separately, so its document and event subscriptions are released. Use `context.GetDataModelNames()` for an ordinal-sorted snapshot of all names registered in the native context, including names created by Lua or other native extensions. If a native model name contains invalid UTF-8, the snapshot throws `DecoderFallbackException`.

Use `context.RemoveNativeDataModel(name)` to remove any model registered in the context. It matches the exact name, including an empty name registered by a native extension, and returns false when the name is absent. Removing a model invalidates any owning C# wrapper and Lua aliases. A new model can use the same name, and named addresses resolve that model on subsequent accesses. Existing documents keep their DOM content, with their previous data bindings detached.

Lua can open a model already created in C#. Removing that model from its context invalidates each Lua alias and nested table proxy. Reading or writing an invalidated alias or proxy reports `DataModel closed`. Lua `Context:CloseDataModel` resolves the name within that context and only acts on a model opened from Lua.

## Bind variables after loading a document

Create a model before loading any document that names it in `data-model`. By default, RmlUi warns when a view references an unbound variable. After binding the variable, reload the document to initialize a view that failed to resolve it.

When values arrive after the document loads, create the model with `allowMissingVariables: true`. Views read native defaults while a variable is missing. For example, `{{caption}}` starts as empty text without a missing-variable warning. Bind the variable, mark it dirty and update the context to refresh those views.

```csharp
using var model = context.CreateDataModel("panel", allowMissingVariables: true);
using var document = context.LoadDocumentFromMemory("""
    <rml><body data-model="panel"><p>{{caption}}</p></body></rml>
    """).Show();
context.Update();

model.Bind("caption", "Ready").DirtyVariable("caption");
context.Update();
```

Wait until a variable is bound before writing to it from RML.

## Property conventions

- Only public instance properties marked with `[RmlBind]` are exposed. A name such as `DisplayName` becomes `display_name`. Pass an explicit alias to override it.
- `context.CreateDataModel("menu", player)` supplies the model name directly. This also works without `[RmlModel]`.
- Supported scalar types are `string`, `bool`, `int`, `float` and `double`. A null string reads as empty. Numbers must be finite. Fractional or out-of-range values cannot be written to an integer.
- A public setter enables two-way binding. Editing the input calls `PlayerName`'s setter. A getter-only property, an init-only property or a property with a private setter is read-only. Property exceptions propagate to the calling managed operation.
- Use a partial class, including any containing classes. With no explicit base, the generator supplies `RmlObservableObject`. It also supports classes already derived from that base. A handwritten auto-property with no `partial` keyword remains untouched.
- The same mechanism works on classes implementing `INotifyPropertyChanged`. Raise the event with the C# property name. Null or empty names refresh all marked properties. RmlUiSharp maps names to RML aliases and delivers the pending changes before the next update.
- Registration inspects the public properties of the declared generic type once and creates typed delegates. Pass the concrete type when attributes live on a derived class. No assembly scanning or dynamic code generation is required. Keep accessors free of calls back into RmlUi, since they run inside a native callback.

A view automatically connects [attributed event handlers](event-attributes.md). Loading a document independently lets you bind a separate controller instead.

## Collections

Use `ObservableCollection<T>` for lists that change while the view is open. An ordinary getter is enough for a collection you keep. Use a generated partial property when you replace the entire collection as well.

```csharp
using System.Collections.ObjectModel;
using RmlUiSharp;

using var ui = RmlUi.Create();
using var context = ui.CreateContext("menu", 800, 600);
var menu = new Menu();
using var view = context.LoadViewFromMemory("""
    <rml><body data-model="menu">
      <p>{{items.size}} actions</p>
      <button data-for="action : items">{{action}}</button>
      <div data-alias-first="items[0]">
        <button data-event-click="first = 'Taxi'">Rename first action</button>
      </div>
    </body></rml>
    """, menu).Show();

menu.Items.Add("Land");
context.Update();

[RmlModel("menu")]
public sealed partial class Menu
{
    [RmlBind] public partial ObservableCollection<string> Items { get; set; } = ["Fly"];
}
```

- A one-dimensional array, `List<T>` or another reference type implementing `IReadOnlyList<T>` works for each supported scalar. A null collection appears empty. The fluent equivalent is `model.Bind("items", menu.Items)`.
- RmlUi evaluates `data-for`, `items.size` and `items[0]` using its native array definition. Only indices are stored in the native bridge. Reads come from your collection.
- An array or writable `IList<T>` accepts item assignments, even if the collection property has only a getter. Wrap the list with `AsReadOnly()` to prevent this. In RmlUi 6.3, use a loop variable or `data-alias` on the left of an event assignment. The parser accepts brackets for reads but rejects them on the left of `=`.
- Change the collection on the UI thread. `INotifyCollectionChanged` triggers updates automatically. After modifying a plain array or list from C#, call `model.DirtyVariable("items")` or replace the property through a generated setter. Replacing a collection moves the subscription at the next update. Disposing the model detaches it.

## Collections of objects

Expose an array of structures to RML by marking the collection and the scalar properties on each row. Here the page observes both a new player and a score change. Both appear on the next update.

```csharp
using System.Collections.ObjectModel;
using RmlUiSharp;

using var ui = RmlUi.Create();
using var context = ui.CreateContext("hud", 800, 600);
using var view = context.LoadViewFromMemory("""
    <rml><body data-model="team">
      <p>{{players.size}} players</p>
      <p data-for="player : players">{{player.name}} — {{player.score}}</p>
    </body></rml>
    """, new Team()).Show();

var player = new Player { Name = "Miles" };
view.ViewModel.Players.Add(player);
player.Score += 10;
context.Update();

[RmlModel("team")]
public sealed partial class Team
{
    [RmlBind] public partial ObservableCollection<Player> Players { get; set; } = [];
}

public sealed partial class Player
{
    [RmlBind] public partial string Name { get; set; } = "";
    [RmlBind] public partial int Score { get; set; }
}
```

- The source generator supplies row type metadata on a partial property, including trimming roots for Native AOT. For an ordinary getter, declare `[RmlBind, RmlRowType<Player>] public ObservableCollection<Player> Players { get; } = [];`. The fluent equivalent is `model.BindRows("players", players)`. Explicit handwritten row metadata is also rooted by the generator for Native AOT.
- The native array and structure definitions handle `players[0].name`, `players.size` and loop variables. To edit a row from RML, use a loop variable or alias, such as `data-alias-player="players[0]"` with `data-event-click="player.score = 10"` on a child button. Row properties with getter-only, private or init-only setters are read-only to RML. A read-only list can still contain editable objects.
- Each distinct object that implements `INotifyPropertyChanged` gets one subscription per bound collection. Removing its last occurrence detaches it on the next update. Disposing the model detaches all subscriptions. Use `ObservableCollection<T>` to observe list changes. You can also bind a plain list or array and call `DirtyVariable` after changing its membership.
- A null list is empty. Individual rows must be non-null reference objects. Use a closed row class with public, marked scalar properties. For nested lists and object-valued members use the fluent schema below; the attributed row shortcut remains scalar-only.

## Arrays of scalar lists

`BindLists` binds a root collection of scalar lists. Each row has its own size, including zero for null rows. RML can read `scores[1][0]` and `scores[1].size`, and write scalar entries in mutable rows. A writable array or list can also be edited through `model.Variable("scores").At(1).At(0)`.

```csharp
IReadOnlyList<int>?[] scores = [new[] { 4, 8 }, new[] { 12 }, null];
model.BindLists("scores", scores);
```

Observable outer and inner collections refresh on the next context update. Call `DirtyVariable("scores")` after changing a plain array or list from C#.

Use `BindScalarLists` for the same shape when the cells use a scalar codec registered in the context. Reads retain the registered type and precision. Writes require a decoder and a writable row.

## Mixed scalar lists

Use `BindVariants("results", results)` for a root list with mixed scalar variants such as strings, exact 64-bit integers and null. Null entries occupy an index and read as empty variants. RML can iterate the list with `data-for`. Item assignments require a writable `IList<object?>` or an array whose element type accepts the value. A covariantly accepted list such as `List<string>` supports reads. Observable list changes refresh RML on the next update. Call `DirtyVariable("results")` after externally mutating a plain list or array.

## Nested structures and collections

For hierarchical models, declare an explicit typed schema instead of flattening your C# objects or using reflection. A root structure uses `BindStructure`; a root collection of structures uses `BindStructures`. Both expose native RML addresses and accept the same schema builder.

Use `BindStructureFunc("selection", () => current, schema => schema.UseRegisteredSchema())` when the root reference can change. Call `DirtyVariable("selection")` after replacing `current` with another non-null object. The refreshed RML expressions and existing variable addresses use the new object. Notifications from the previous object and its detached collections stop dirtying the binding. A failed refresh retains the last valid object. Use the same typed schema as `BindStructure`.

```csharp
using var model = context.CreateDataModel("workspace")
    .BindStructure("workspace", workspace, schema => schema
        .Member("name", value => value.Name)
        .Structure("brush", value => value.Brush, brush => brush
            .Member("radius", value => value.Radius, (value, radius) => value.Radius = radius))
        .Collection("layers", value => value.Layers, layer => layer
            .Member("name", value => value.Name)
            .Collection("weights", value => value.Weights)));
```

```xml
<rml><body data-model="workspace">
  <p>{{workspace.name}}</p>
  <input type="range" min="1" max="100" data-value="workspace.brush.radius"/>
  <div data-for="layer : workspace.layers">
    <p>{{layer.name}}: {{layer.weights.size}} weights</p>
  </div>
</body></rml>
```

- `Member` supports the same scalar types as the rest of the model. The optional setter enables native two-way edits; no setter means read-only. `Collection` accepts a scalar list or a list of objects with another schema. Nest these operations to describe deeper structures.
- Use `.MemberVariant("selection", row => row.Selection, (row, value) => row.Selection = value)` when a member can change type, for example from a label to a 64-bit identifier or an empty variant. It uses the same values and validation as `BindVariantFunc`, including exact types on reads and writes. The schema still declares the member name and location up front.
- Use `.CollectionOfVariants("results", row => row.Results)` for a named list with mixed scalar variants. A null item is an empty variant at its index. A null list is empty. Item assignments require a writable list and must fit the element type of a typed array.
- A null list is empty; object-valued structure members and collection rows must be non-null. Scalar lists accept item edits when the underlying list is writable.
- Object and collection notifications are tracked by reference across the whole declared tree, even when the same object occurs more than once. Replacements and removals update subscriptions on the next context update. Plain objects and lists require `DirtyVariable` after external changes. A failed refresh preserves the previous valid topology and can be retried after correcting the source.
- Configure the schema once when binding. Callbacks run synchronously on the UI thread; do not re-enter RmlUi from them. Disposing the model or context releases the subscriptions.
- This is a typed, AOT-friendly alternative to the flat attributed binding API. Automatic discovery of nested attributed properties, arbitrary custom Variant types, and context-wide native type registration are still open.

## Value-type structures

Use `MemberEnum` in reference or value schemas to expose an enum without registering a codec. Reads use signed 64-bit variants, or unsigned 64-bit variants for enums backed by `ulong`. Assignments accept whole numeric values, Booleans and decimal integer text within the enum's underlying range. Unnamed values are supported. A value-type update returns the whole updated struct.

Use `MemberVariant` in a value-type schema when a member can change between supported variant types such as a label, an exact 64-bit identifier, and an empty variant. Its optional update callback receives the exact assigned value and returns the complete updated struct. The same replacement and writable collection rules apply as for other value-type members.

Use `BindValueStructure` to expose members of a struct or record struct. Supply a getter for the current value. For each writable member, supply an update function that takes the current value and returns the complete replacement. The root replacement callback stores it.

```csharp
FlightPlan plan = new(80, "Scout");
model.BindValueStructure("plan", () => plan, schema => schema
    .Member("altitude", value => value.Altitude, (value, altitude) => value with { Altitude = altitude })
    .Member("call_sign", value => value.CallSign),
    replace: value => plan = value);

readonly record struct FlightPlan(int Altitude, string CallSign);
```

Use `MemberScalar` for a member with a registered codec. A member is read-only when its update function is omitted. Call `DirtyVariable("plan")` after replacing the value outside the binding.

Use `ValueStructure` inside a reference or value schema to expose a struct property at a nested address, such as `flight.plan.altitude`. A writable member requires a replacement callback at each level that stores a value type. A reference parent can assign its property directly. A value parent returns its own updated value.

```csharp
Flight flight = new(new FlightPlan(80, "Scout"));
model.BindValueStructure("flight", () => flight, schema => schema
    .ValueStructure("plan", value => value.Plan, plan => plan
        .Member("altitude", value => value.Altitude, (value, altitude) => value with { Altitude = altitude }),
        update: (value, plan) => value with { Plan = plan }),
    replace: value => flight = value);

readonly record struct Flight(FlightPlan Plan);
```

Use `BindValueStructures` with an `IReadOnlyList<T>` of records or structs to expose an indexed root such as `plans[0].altitude`. The same schema applies to each item. A member write reads the current item, computes its replacement, and writes it through the current index of an array or writable `IList<T>`. Read-only lists reject writes. Member callbacks must leave the list unchanged. A detected collection change or change to the target count or value rejects the binding write. Equal records in lists without notifications have no distinct identity to check, so a callback must never reorder them. Collection notifications refresh the array topology on the next context update or variable access. For other lists, call `DirtyVariable` after external changes.

For a root collection on an attributed reference model, mark the list and the row's scalar properties with `[RmlBind]`. A public setter or init accessor lets RML write through a whole-row copy when the list is writable. Getter-only members stay read-only. For positional record properties, use `[property: RmlBind]`.

```csharp
[RmlModel("flight")]
public sealed partial class FlightViewModel
{
    [RmlBind] public partial IReadOnlyList<FlightRow> Plans { get; set; } = [new(80, "Scout")];
}

public readonly record struct FlightRow([property: RmlBind] int Altitude, [property: RmlBind] string CallSign);
```

Generated value rows support the ordinary attributed scalar types. Use the fluent value schema for nested value graphs, enum members, or registered codecs.

Use `CollectionOfValueStructures` inside a reference or value schema for a nested address such as `flight.plans[0].altitude`. Pass an item recipe or reuse a registered schema. Each getter should return the same list until the model refreshes. An absent list exposes an empty collection. A writable array or list can replace an item even when a value-type parent is getter-only. Keep callbacks free of topology changes, and use collection notifications or `DirtyVariable` after changing the backing graph.

Use `Collection("altitudes", plan => plan.Altitudes)` in a value-type schema to expose a list of strings, Booleans or standard numeric values. RML can read `plan.altitudes.size` and `plan.altitudes[0]` and loop over the list. A mutable list accepts item writes even when the containing value has no replacement callback. A null list is empty. Call `DirtyVariable` after replacing the list or editing a collection that does not send change notifications.

Use `RegisterDataValueStructure<T>` to share a value-type schema across models in one context. A registered recipe runs each time a model binds it. `HasDataValueStructure<T>()` checks the registration and `UnregisterDataValueStructure<T>()` removes it from future bindings. Existing bindings keep their members. Duplicate registrations and recursive registered schemas are rejected.

```csharp
context.RegisterDataValueStructure<FlightPlan>(schema => schema
    .Member("altitude", plan => plan.Altitude, (plan, altitude) => plan with { Altitude = altitude }));

FlightPlan plan = new(80, "Scout");
FlightPlan[] plans = [new(90, "Delta")];
model.BindValueStructure("plan", () => plan, schema => schema.UseRegisteredSchema(), replace: value => plan = value)
    .BindValueStructures("plans", plans);
```

For a recipe with only read-only members, use `BindValueStructure("plan", () => plan)` or `ValueStructure("plan", value => value.Plan)` inside a reference or value schema. For a writable nested recipe, pass `schema => schema.UseRegisteredSchema()` as the child configuration and provide the parent replacement callback as usual.

## Commands and transforms

Use `[RmlCommand]` for actions invoked from RML expressions. RmlUi resolves the arguments in each row, including rows added after the document loads. This works independently of [selector-based events](event-attributes.md).

```csharp
[RmlModel("menu")]
public sealed partial class Menu
{
    [RmlBind] public string[] Items { get; } = ["Fly", "Land"];
    [RmlBind] public partial string Choice { get; private set; } = "Waiting";

    [RmlCommand]
    public void ChooseItem(RmlDataEvent data) => Choice = (string)data.Arguments[0]!;

    [RmlCommand("reset")]
    public void ResetChoice() => Choice = "Waiting";
}
```

```xml
<rml><body data-model="menu">
  <p>{{choice}}</p>
  <div data-for="action, index : items">
    <button data-event-click="choose_item(action, index)">{{action}}</button>
  </div>
  <button data-event-click="reset()">Reset</button>
</body></rml>
```

Pass a `Menu` instance to `LoadView`. A parameterless command ignores any arguments. A command accepting `RmlDataEvent` can read `Event` and `Arguments`. Commands run inside native dispatch, so change view model properties directly and leave DOM work to deferred listeners. The next `context.Update()` applies the resulting notifications.

Fluent registration is useful when composing models at runtime. Register functions before loading a document that refers to them.

```csharp
using var model = context.CreateDataModel("pilot")
    .Bind("name", "Miles")
    .BindEventCallback("save", data => Console.WriteLine(data.Event.TargetId))
    .RegisterTransform("label", args => $"{args[1]} {args[0]}");
```

The RML expression `{{name | label('Pilot')}}` displays `Pilot Miles`. The piped value becomes the first argument. Argument and result types follow the [event parameter mappings](dom-and-events.md#events). A transform can run while a document loads as well as during an update. Avoid side effects and re-entry into RmlUi. Exceptions return to the calling managed operation.

Commands disappear when their model is removed. RmlUi shares transforms among models that use the same registry. The default registry lasts until its context closes, and an explicit shared registry lasts until the session closes. Reusing a name in the same registry or using a built-in name throws an exception.

For a command that changes plain backing values, use `[RmlCommand(DirtyAllVariables = true)]` or pass `dirtyAllVariables: true` to `BindEventCallback`. After the command returns successfully, the bridge refreshes managed collection sizes and nested paths, then marks the native variables dirty so the next context update reads their current values. Keep changes inside the command in your managed state because native dispatch is still active. If a refresh callback throws, the outer managed operation reports the error. A failing tree retains its prior shape, and earlier bindings may already have refreshed.

Use `BindEventHandler` when the command needs to control event delivery. Return `RmlEventPropagation.Continue` for normal delivery. For an interruptible event, `Stop` lets other listeners at the current level finish, and `StopImmediate` also skips them. Both stop later levels and native default actions. Earlier capture listeners have already run. Set `dirtyAllVariables: true` to refresh the model after a successful handler.

## Computed properties and custom setters

If one change also affects a computed property, use a custom setter for that input. `SetProperty` returns true on change and raises the notification using the caller's property name. The compiler-generated `field` holds the value.

```csharp
[RmlModel("cart")]
public sealed class Cart : RmlObservableObject
{
    [RmlBind]
    public int Quantity
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
                OnPropertyChanged(nameof(Total));
        }
    }

    [RmlBind] public int Total => Quantity * 5;
}
```

## Source generator

The `RmlUiSharp` package includes the compiler component in `analyzers/dotnet/cs/`. No analyzer reference or manual registration is needed for a normal NuGet consumer. Use C# 14 or newer, the defaults for .NET 10 and 11. The generator implements marked partial properties and emits typed registrations for supported nested attributed graphs, including handwritten object and collection properties. It emits ordinary C# with no runtime Roslyn dependency.

| Diagnostic | How to resolve it |
| --- | --- |
| RML001 | Use a public instance partial property with a public getter and a setter in a partial class. |
| RML002 | Use a supported scalar, scalar list, flat row list, or an accessible, acyclic attributed object graph. |
| RML003 | Derive from `RmlObservableObject`, omit the base class or supply your own change-notifying property implementation. |
| RML004 | Keep the event from `RmlObservableObject` or implement the setter yourself using your existing event. |
| RML005 | A handwritten nested graph is unsupported. Use accessible public instance members, a finite acyclic schema, non-null objects, and supported scalar or collection types, or use explicit `RmlStructure` binding. |
| RML006 | Select an accessible closed generic model class declared in the same assembly and use supported binding types in that form. |

### Automatic nested schemas

Marked reference objects and collections can declare nested structures directly with attributes. The source generator registers typed getters, writable scalar setters and collection accessors. `CreateDataModel(model)` and `LoadViewFromMemory(rml, model)` use them without reflection over nested members or runtime generic code generation, including Native AOT.

```csharp
[RmlModel("party")]
public sealed partial class PartyViewModel
{
    [RmlBind] public partial Party CurrentParty { get; set; } = new();
}
public sealed class Party
{
    [RmlBind] public ObservableCollection<Player> Players { get; } = [new()];
}
public sealed partial class Player
{
    [RmlBind] public partial int Score { get; set; } = 7;
    [RmlBind] public ObservableCollection<int> History { get; } = [1, 2];
}
```

RML can read `current_party.players[0].score` and `current_party.players[0].history[1]`. Use native RML aliases for assignment: `<div data-alias-player="current_party.players[0]"><button data-event-click="player.score = 27"/></div>`. Observable property and collection replacement refreshes the tree on update. Call `DirtyVariable` after manual mutations of non-observable data. Null collection properties appear empty and cannot be assigned from RML as a whole. Structure objects and object-list elements must be non-null.

Generated schema graphs must be acyclic and at most 64 levels deep. A private nested model can use the same attributes inside a top-level class, struct, or record that is non-generic, accessible within the assembly, and declared `partial`. The generator registers the schema inside that container, where it can name private graph types. Bound properties still need public getters. Use explicit `RmlStructure<T>` schemas for types inaccessible from the generated registration and other specialized graphs. Existing `[RmlRowType<T>]` and flat generated row bindings continue to work.

#### Closed forms of generic models

Use an assembly attribute to select each closed form that needs a generated nested schema. This works with public and internal generic models whose bound types are accessible from the assembly. For example, `Menu<int>` exposes `current.value` as a number, while `Menu<string>` exposes it as a string.

```csharp
[assembly: RmlGenerateSchema<Menu<int>>]
[assembly: RmlGenerateSchema<Menu<string>>]

[RmlModel("menu")]
internal sealed partial class Menu<T>
{
    [RmlBind] public partial Row<T> Current { get; set; } = new();
}

internal sealed class Row<T>
{
    [RmlBind] public T Value { get; set; } = default!;
}
```

The model must be defined in the assembly that selects it, so different consumers cannot register competing schemas for the same type. The generator substitutes the closed type arguments before checking the graph and emits ordinary typed accessors. Select a generic base class separately if its declared properties supply a nested schema inherited by another model. Unselected forms, private generic models inaccessible from an assembly-level initializer, and unsupported member types require explicit schemas.
Use `model.BindIntConstant("threshold", 900)` to expose a read-only 32-bit integer in RML. Read it through `model.Variable("threshold").TryGetValue(out var value)` to receive an `int` with its exact value. Variable writes to an integer constant are rejected.

## Inspect native variables

Use `context.GetDataModelVariableKinds(name)` to inspect root variable kinds in a C#- or native-created model by name. A missing model returns null and an existing empty model returns an empty snapshot. The snapshot remains readable after the model is removed. RmlUi's Lua model definition reports table proxies as scalar variables in this inspection.

Use `BindMap("settings", values)` to bind a structure with keys supplied at runtime. The model copies strings, Booleans and finite numeric values from the supplied dictionary. Initial `int`, `float` and `double` values use native doubles. `uint`, `long`, `ulong`, `Vector2`, `Vector3`, `Vector4`, `RmlColor` and `RmlColorF` keep their exact variant type. Assignments to these integer members reject fractions and overflow. Vector and color members accept only values of the matching type with finite components. Map entries cannot be null.

Member names begin with an ASCII letter and contain only ASCII letters, digits and underscores, so RML can address them with expressions such as `settings.title`. `ReplaceMap("settings", snapshot)` replaces the complete map and marks its root dirty. Create the model with `allowMissingVariables: true` when views may read keys before the map supplies them.

RML assignments and variable addresses can change existing map members using their current scalar type. Pass `writable: false` when binding to reserve changes for `ReplaceMap`. Replacing a map can add, remove or retype a member. Previously obtained addresses resolve the new members, while definition snapshots retain the keys captured at the time of inspection.

Use `BindMapRows("records", rows)` for a native array of maps whose member names can differ from row to row. Each row uses the same key and scalar rules as `BindMap`. RML can render the array with `data-for="record : records"`, and C# addresses rows with `At(index)`. In an RML event, assign an indexed row member through a `data-alias` for that row. Use `ReplaceMapRows("records", snapshot)` to publish a new array of rows and refresh its views. Existing addresses keep their indices and resolve the current row on each access. For RML fields that may be absent from a row, enable `allowMissingVariables` when creating the model.

Use `BindDataTree("snapshot", data)` for a read-only snapshot with nested dictionaries and lists supplied at runtime. Use `IReadOnlyDictionary<string, object?>` for a map or `IReadOnlyList<object?>` for a list. A nested leaf can contain any value supported by `BindVariantFunc`, including null. Map keys follow the `BindMap` rules. The model copies shared containers once per occurrence and rejects cycles. Each snapshot can contain up to 64 levels and 65,536 nodes, including the root.

Use `BindWritableDataTree("snapshot", data)` to allow C# and RML to replace the values of existing scalar leaves. Writes can change a leaf's variant type, including to or from null, and mark the root dirty. The model updates its own copy. Invalid values, missing addresses and writes to containers or their `.size` property leave the snapshot and dirty state intact.

Use `BindLiveDataTree("snapshot", data)` when a recursive tree contains values owned by the application. Put a `RmlDataTreeLeaf` wherever a scalar should read through a getter. Supply a setter that returns `true` to accept a write, or return `false` without changing the source. Callback-backed leaves can hold any supported variant, including null. Ordinary leaves remain read-only copies. Call `DirtyVariable` after an external value changes to refresh its RML views. Use `ReplaceDataTree` to change the shape or replace the callbacks. The model retains the active callbacks until the tree is replaced or the model is disposed.

Use `BindDynamicDataTree` when the caller owns the shape as well as the values. An `RmlDataTreeObject` resolves member names and looks up children by key. An `RmlDataTreeArray` resolves its length and looks up children by zero-based index. Return null for a missing child. An `RmlDataTreeLeaf` supplies a scalar and an optional setter. Unlike a published tree, the next address read follows changes to the caller's keys, lengths and child kinds without a replacement call. Mark the root dirty to refresh existing RML views.

```csharp
var entries = new Dictionary<string, RmlDataTreeNode>();
var settings = new RmlDataTreeObject(() => [.. entries.Keys], key => entries.GetValueOrDefault(key));
model.BindDynamicDataTree("settings", settings);

entries["volume"] = new RmlDataTreeLeaf(() => audio.Volume);
model.DirtyVariable("settings");
```

Shape callbacks run on the session thread and can be called several times per operation. Keep lookups free of side effects, and avoid re-entering RmlUi from lookup or leaf callbacks. Reflection reports the names supplied by the object callback, so keep its results consistent with keyed lookup. For a `data-for` source, expose an empty array when all entries are removed so RmlUi clears the generated rows. If a provider throws while updating views, correct the source and dirty the root again before the next update.

`ReplaceDataTree("snapshot", data)` publishes a complete replacement with the same root kind and preserves the bound tree's write policy. Existing addresses resolve the new members and indices on their next operation. Supply an empty list to clear an existing `data-for` binding. If its container address disappears, upstream RmlUi retains the previously generated rows until the address resolves again.

Use `RegisterListMapDefinition("channels", ["east", "west"])` on a model to register a structure of read-only numeric lists. The definition remains available for the lifetime of the model's registry. Register each exact name once per registry.

Call `BindListMap("samples", "channels", snapshot)` on any model that uses the same registry. Each model gets its own copy of the lists. The dictionary must contain every registered member, with a list of finite doubles for each member. Empty lists are allowed. RML can iterate `samples.east` with `data-for` and inspect `samples.east.size`. Use `ReplaceListMap("samples", snapshot)` to publish new list contents together and refresh the root's views.

Chain registration and binding with `model.RegisterListMapDefinition("channels", ["east", "west"]).BindListMap("samples", "channels", snapshot)`. Both binding and replacement accept dictionaries with array or list values, such as `Dictionary<string, double[]>` and `Dictionary<string, List<double>>`.

Use `context.GetDataModelVariable("Lua", "title").TryGetValue(out var title)` to read a bound variable from a named model. Use `GetDefinition()` to snapshot the native kind and reflected structure members, and `GetArraySize()` to read the current length of a native array. A read-only address resolves against the current model in that context each time, including a replacement with the same name. A missing model or address returns false from `TryGetValue` and null from `GetDefinition` or `GetArraySize`. The original context must still be live.

Lua tables report a scalar proxy definition. Use `Member("name")` for a string key and `At(0)` for the first Lua integer key, which is 1. `TryGetValue` reads Boolean, number and string leaves through those paths. The read checks existing proxy slots and then raw backing keys without creating slots, calling `__index` or invoking debug hooks. A nil proxy slot shadows the backing key. Missing keys, userdata and strings containing NUL return false. `GetDefinition` continues to report native definitions and leaves Lua proxy child lookup to `TryGetValue`.

Use `GetLuaTableRawLength()` for the backing sequence length of a Lua table proxy. It returns null for an unavailable address or a value without a native proxy. A nested Lua table becomes a proxy when Lua or RmlUi materializes it. The length follows Lua's raw sequence boundary, with no `__len` call or count of the proxy's additional slots. `GetArraySize()` remains available for native arrays.

For trusted Lua scripts that own a model, capture a Lua function to evaluate a proxy explicitly. Define `function evaluate_item(key) return model.items[key] end` in the same scope as the Lua model, then capture and call it from C#.

```csharp
using var evaluate = ui.CaptureLuaFunction("evaluate_item");
object? item = evaluate.Invoke(["status"], resultCount: 1)[0];
```

Proxy evaluation can call the backing table's `__index` and cache the result in the model. `TryInvoke` reports a Lua error as a failed call and restores the interpreter stack. To evaluate the backing table's length, expose that table as a Lua global and use `GetLuaGlobalLength`. The table's `__len` can run during that call.

Use `context.GetWritableDataModelVariable("Lua", "title").TrySetValue("Ready")` to assign a named variable. Managed models use their usual binding conversions, including writable structure members and array entries. Lua model writes support existing Boolean, number and string variables. Supply a Boolean, a string encodable as UTF-8, an `int` or a finite `float` or `double`. Unsupported native definitions and rejected variants return false. A CLR value without a managed variant representation or a Lua write with invalid text encoding can throw. An accepted write marks the native root dirty, so the next context update refreshes its views.

A Lua proxy child needs a materialized slot before C# can assign it. Lua and RML can materialize slots when they access the child. Every proxy on the path must belong to the addressed root. A C# raw read leaves the proxy cache as it was. Assignments to missing or nil slots, tables, userdata and proxies belonging to another root return false. An accepted write updates the existing model slot and leaves its backing Lua table untouched.

Use `TryMaterializeLuaScalar()` on a writable named address to copy an existing raw Boolean, number or string into the model slot before calling `TrySetValue`. Every table along the path must already be a materialized proxy belonging to the addressed root. The operation also succeeds for an existing scalar slot. A missing raw key, a cached nil, or a nonscalar value returns false. Materializing a slot preserves the backing table and the root's dirty state. Subsequent backing-table assignments remain visible to roots that have no cached slot for that key. Use this operation on the session thread outside Lua callbacks.

When Lua adds variables to a model created in C#, both writable address types use the definition of the addressed variable. Managed bindings retain their conversions, and Lua variables use the checked Lua assignment. Lua debug hooks are suspended during the internal storage operation. Subsequent Lua calls use the previously registered hook and its configured mask and count.

After changing storage directly, call `context.DirtyDataModelVariable("Lua", "rows")` to refresh views of a bound root on the next context update. For example, appending to a Lua model's backing sequence this way lets `data-for` pick up the new rows. `IsDataModelVariableDirty` reads the current native dirty flag. Both methods resolve exact model and root names within the context and return false for missing roots.

Call `model.GetVariableKinds()` to discover the root variables bound to a model and whether each is a scalar, array, or structure. The read-only snapshot leaves values unevaluated and stays valid after the model is disposed. Event callbacks belong to a separate native registry.

Use `model.Variable("players").At(0).Member("name")` to navigate a native binding. `GetDefinition()` reports the current shape and copies the member names of structures. `GetArraySize()` reads the current length of an array. A missing address has no definition.

```csharp
var name = model.Variable("players").At(0).Member("name");
if (name.TryGetValue(out var currentName) && currentName is string)
    name.TrySetValue("Pilot");
```

The view resolves its address on each call, so the same index can identify a different item after a collection change. Writes run through the native scalar's conversion and setter. Successful writes mark the bound root dirty. Access views on the session thread while their model is live. A definition snapshot can outlive the model.

Use `context.GetRegisteredScalarDefinition<T>()` to inspect a custom scalar in the context's default registry, or `registry.GetRegisteredScalarDefinition<T>()` to inspect an explicit shared registry. The snapshot reports the native variant representation and whether the registration supplies a decoder.

## Advanced control

When your engine tracks changes itself, you can bind a plain class and call `model.DirtyVariable("score")` with the RML name, or `model.DirtyAll()` after a batch. This is optional with `SetProperty`. Fluent and attributed bindings can coexist on one model. Both use native variable definitions that report rejected conversions or failed callbacks to RmlUi.

### Register custom scalars

The default type registry belongs to one context. To share scalar definitions, list-map definitions and transforms across selected models in one session, create a registry with `ui.CreateDataModelRegistry()`. Pass it to `context.CreateDataModelWithRegistry(name, registry)` for a new model or to `context.CreateDataModelWithRegistry(viewModel, registry)` for an attributed object. Pass an explicit name with the attributed object to override its `[RmlModel]` name.

Register type definitions through a model that uses the shared registry. Call `registry.RegisterTransform` or `registry.TryInvokeTransform` directly, including before any context exists. These registrations last for the session. Each model keeps its own bound values and event callbacks.

Models created without an explicit registry continue to use their context's default registry, including Lua-created models. Lua can still attach bindings to an existing C# model by name. Managed structure schema recipes registered with `RegisterDataStructure` stay on the context that defined them. Custom scalar members within those schemas use the bound model's selected registry.

Register a managed scalar type once through a model. Bind it into any model using the same registry, including models created after the registering model is disposed. Choose a native representation such as `int`, `bool`, or `string`.

```csharp
model.RegisterScalar<Quantity, int>(static quantity => quantity.Value,
    static (int input, out Quantity quantity) =>
    {
        quantity = new(input);
        return input >= 0;
    });
model.BindScalar("quantity", () => stock, value => stock = value);

readonly record struct Quantity(int Value);
```

RmlUi owns the registered scalar definition. Supported representations are strings, Booleans, signed and unsigned 32-bit and 64-bit integers, single and double precision numbers, `Vector2`, `Vector3`, `Vector4`, `RmlColor` and `RmlColorF`.

A native assignment converts the variant to the registered representation before invoking the decoder. Integer assignments reject fractions and overflow. Integer text must be a complete base-ten integer with a minus sign permitted for signed types. Floating text allows an invariant decimal point, sign and exponent. Floating assignments reject nonfinite values, overflow and trailing characters. Vector and color assignments require the same native type and finite floating components. Invalid values never reach the decoder.

Return false from the decoder to leave the bound value untouched. Omit the binding setter for a read-only variable, or omit the decoder for a read-only type. Call `DirtyVariable` after a change made outside the binding. Keep callbacks synchronous and free of calls into RmlUi.

Use `RegisterScalarUpdate<T, TValue>` when a write should preserve information from the current managed scalar, such as a unit stored alongside a quantity. Its updater receives the current value and the checked native assignment, and returns a replacement. A rejected update leaves the value and dirty state intact. This works with standalone scalars, writable scalar list items, and scalar members of reference or value structures. A value structure uses one parent snapshot to read the member and compute the whole replacement. Indexed updates are rejected if the target changes before the replacement is stored. Keep the updater free of changes to the bound object or its collection.

Register the same type separately in each distinct registry that uses it. Use `BindScalar` for a root or `MemberScalar` to apply the registered definition to a member of an explicit structure schema. That member also works when the structure is nested or used as a list item. Supply a setter only when the registration provides a decoder.

Use `BindScalars` for a root list and `CollectionOfScalars` for a list inside an explicit structure schema. Indexed reads preserve the registered representation. Writes require both a decoder and a writable list. Observable collection changes reach RML on the next context update. A null nested list appears empty. Attributed properties and ordinary `Member` and `Collection` declarations keep their existing type rules.

### Call transforms from C#

Use `model.TryInvokeTransform("format", [1.25, 2], out var value)` to call the same registry used by the model's RML pipes. This works for native built-ins and for transforms registered by any model using that registry. A missing name returns false. An existing transform can return true with an empty result. The result is a managed snapshot with the supported variant's original type. Exceptions from managed transform delegates propagate to the caller. The built-in `round` and `format` transforms accept finite numbers and complete numeric strings, including signed strings. Invalid or overflowing inputs produce an empty result. `format` precision must be a whole number from 0 to 32.

### Reusable context structure schemas

Register a typed schema once per context, then bind independent objects or collections into any data model in that context. Registrations are evaluated when a model binds, not when they are registered. For nested types, `Structure` and `CollectionOfStructures` reuse the matching registration.

```csharp
context.RegisterDataStructure<Player>(p => p.Member("score", value => value.Score, (value, score) => value.Score = score));
context.RegisterDataStructure<Party>(p => p.CollectionOfStructures("players", value => value.Players));
using var model = context.CreateDataModel("lobby").BindStructure("party", new Party());
```

Register each type before binding the graph. Duplicate registrations and recursive registered schemas are rejected. `HasDataStructure<T>()` queries the registry and `UnregisterDataStructure<T>()` removes a schema from future bindings without invalidating existing models. Other contexts have independent registrations. The native structure and variable definitions remain per model, so this is not a direct binding of arbitrary native C++ template types.
### Bind getters and setters

Use `BindFunc` when an engine already owns the data and exposes callbacks. The delegates run synchronously on the session thread. The getter is evaluated when RmlUi needs the value. Omit the setter for a read-only expression.

`BindFunc` also accepts `uint`, `long`, `ulong`, `Vector2`, `Vector3`, `Vector4`, `RmlColor` and `RmlColorF`. Read and write these bindings through `model.Variable(name)` in C#. The native variable preserves the exact type and rejects out-of-range integers, nonfinite components and mismatched vector or color types. Each binding owns its getter and setter without taking a registration slot in the context. The existing `int`, `float` and `double` callbacks continue to use RmlUi double values.

Bind a C# enum with the same getter and setter pattern. RML expressions and `TryGetValue` see a numeric variant. Most enums use the signed 64-bit representation used by upstream RmlUi. Enums backed by `ulong` use an unsigned 64-bit variant to preserve the entire CLR range. Assignments accept unnamed values within the enum's underlying integer range and reject fractions and overflow. Use `RegisterScalar` and `BindScalar` for an application-specific representation such as a string.

```csharp
int lives = 3;
using var model = context.CreateDataModel("hud")
    .BindFunc("lives", () => lives, value => lives = value)
    .BindFunc("can_respawn", () => lives > 0);

model.Set("lives", 0); // Calls the setter and refreshes the lives binding.
model.DirtyVariable("can_respawn"); // A separate expression depends on the same variable.
context.Update();
```

Changing the captured variable directly does not send a notification. Use observable properties for automatic updates. Avoid calling RmlUi from a getter or setter.

Use `BindVariantFunc` when a computed value can change type. For example, a selection can start as a label, become an exact 64-bit identifier, then clear to an empty variant.

Use `BindVariantSetter` when RML can assign a scalar but the application provides no getter. The setter receives the exact assigned variant, including null for an empty variant. Reads through the variable address return false.

```csharp
object? selection = "Autopilot";
model.BindVariantFunc("selection", () => selection, value => selection = value);
var selected = model.Variable("selection");
selected.TrySetValue(9_007_199_254_740_993UL);
selected.TrySetValue(null);
```

The setter receives the assigned type directly. Supported values include the numeric and other non-enum `BindFunc` types, `byte`, `sbyte`, `RmlColorStopList`, `RmlBoxShadowList` and `null`. Native pointers and nonfinite numbers are rejected before the setter runs. A successful `TryGetValue` with a null result means the variable holds an empty variant. This binding leaves custom scalar registrations unchanged.

### Custom native data views and controllers

Register a view or controller before loading documents that use its binding. A registration belongs to the RmlUi session. Each matching element attached to a data model receives a separate binding instance.

```csharp
ui.RegisterDataViewInstancer("statusflag", _ => new StatusFlag())
  .RegisterDataControllerInstancer("step", _ => new StepController());

sealed class StatusFlag : IRmlCustomDataView
{
    public RmlDataViewMutation? Update(object? value) =>
        RmlDataViewMutation.ToggleClass("active", value is true);
}

sealed class StepController : IRmlCustomDataController
{
    public object? ProcessEvent(RmlEvent eventData, object? currentValue) =>
        currentValue is double count ? count + 1 : null;
}
```

```xml
<div data-model="hud">
  <span data-statusflag="count > 0">In use</span>
  <button data-step-click="count">Add</button>
</div>
```

In `data-statusflag`, RmlUi compiles and evaluates the expression and schedules the view when one of its dependency roots becomes dirty. Add a modifier after the type for a binding-specific option. The view can set or remove a string attribute or toggle a class on its element. Inline handlers and model-binding attributes are reserved.

In `data-step-click`, `click` names the event and `count` is the destination model address. Nested addresses and scoped aliases use the native resolver. The controller handles events targeting its own element. It receives the event snapshot and current variable value. Return null to leave the variable alone. RmlUi converts supported replacement values using the destination binding and marks the root dirty after a successful write.

Type names start with a lowercase ASCII letter and may contain lowercase ASCII letters, digits and underscores. Bundled RmlUi types and the `model` name used by `data-model` are reserved. A custom type may have one view and one controller registration. A factory can decline an individual binding by returning null. Native release calls `OnRelease` once for each created instance.

The factories, views, and controllers run synchronously on the session's thread. Use the supplied snapshots and return values within the callback. Calls into the session are rejected during native callbacks. Controller event callback failures surface at the dispatch boundary and drop the failed call's deferred subscription snapshots.

Controller addresses must have nonempty path segments and complete, nonnegative integer indices. Invalid destinations are rejected before the factory runs. A failed scalar getter prevents the dependent view or controller from applying a change. A failed setter leaves a previously clean variable clean.

#### Structural views

Use `RegisterStructuralDataViewInstancer` for a view that owns the children of its bound element. Register it before loading RML. On ordinary containers such as `div`, the default XML handler captures the raw contents and supplies that template to the factory as `OriginalInnerRml` at the first scheduled update. Programmatic elements and specialized handlers without a raw template use the initial child markup. Use the exact `data-type="expression"` attribute without a modifier or trailing hyphen.

To create a structural binding programmatically, call `parent.InstanceStructuralDataElement("div", "for", "entry : items", "<span>{{entry}}</span>")` and append the returned node to the model-bound parent. RmlUi receives the template as trusted, unparsed markup and instantiates it after the row alias becomes available. A registered managed structural view can use the same factory method and receives the exact template as `OriginalInnerRml`.

If a native `data-for` row factory declines an instantiation, the completed rows stay attached. Dirty the source variable to retry. An update recreates missing row indices while preserving surviving siblings. Detached or reparented rows remain with their new owner.

```csharp
ui.RegisterStructuralDataViewInstancer("conditional", binding => new Conditional(binding.OriginalInnerRml));

sealed class Conditional(string template) : IRmlStructuralDataView
{
    public string? Render(object? value) => value is true ? template : "";
}
```

```xml
<div data-model="hud">
  <div data-conditional="visible"><span>{{status}}</span></div>
</div>
```

Return trusted RML from `Render` to replace the DOM children. The new children inherit the element's data model and may declare their own bindings. Returning null keeps the existing children, an empty string clears them, and identical output keeps the existing child instances. Like native `data-for`, a structural binding takes precedence over other data bindings on that same element. Use a distinct type name from any controller. Reattaching the element creates a new view with the original template. Generated structural views can nest to a depth of 64.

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

The fluent nested schemas cover managed reference objects, value types, and scalar or object lists. The generated schemas cover reference objects and supported collections. Reusable context structure registries accept managed typed recipes. Consult the coverage inventory for the remaining upstream data model surface.
