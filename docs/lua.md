# Using Lua from C#

The [RmlUi Lua manual](https://mikke89.github.io/RmlUiDoc/pages/lua_manual.html) covers scripting documents and attaching event handlers. RmlUiSharp exposes the upstream plugin and interpreter from C#. Lua is optional and is never enabled by loading the core assembly.

## Choose one interpreter

Use `RmlUiSharp.Lua` and Lua 5.4 for new applications. The other packages support applications with an existing interpreter or script compatibility requirement. Reference exactly one package. Each pairs its interpreter with matching native bindings and exposes the same managed API. [Upstream interpreter requirements](https://mikke89.github.io/RmlUiDoc/pages/lua_manual/getting_started.html)

| Package | Interpreter |
| --- | --- |
| `RmlUiSharp.Lua` | Lua 5.4.9 |
| `RmlUiSharp.Lua51` | Lua 5.1.5 |
| `RmlUiSharp.Lua52` | Lua 5.2.4 |
| `RmlUiSharp.Lua53` | Lua 5.3.6 |
| `RmlUiSharp.Lua55` | Lua 5.5.1 |
| `RmlUiSharp.LuaJit` | LuaJIT 2.1, commit `b82d612fe6d4d9901e63cb9fb9d7ddd201b03180` |

Use `LuaExtensions.LuaVersion` to inspect the compiled interpreter. Version selection happens when adding a package. Future interpreters and arbitrary system Lua libraries require a matching native build. No system Lua install is required. Lua 5.1 uses a compatibility header for newer helper functions called by the RmlUi plugin.

## Run scripts

Only enable scripting for **trusted content**. Both the plugin-created state and `RmlLuaState.Create()` open Lua's standard libraries, which can read files and invoke operating-system functions. A custom RML file interface does not restrict those libraries.

Use document scripts and event handlers for UI behavior such as changing labels, classes, and selections. Keep the application state and resource lifecycle in C#, and expose the values and commands the document needs through data binding or a small managed object.

```csharp
using RmlUiSharp;

using var ui = RmlUi.CreateBuilder().WithLua().Build();
using var context = ui.CreateContext("hud", 640, 480);
using var document = context.LoadDocumentFromMemory("""
    <rml>
      <head>
        <title>Waiting</title>
        <script>label = 'Fly'</script>
      </head>
      <body id="menu">
        <button id="ready" onclick="document.title = label"/>
      </body>
    </rml>
    """).Show();

ui.ExecuteLua("label = 'Ready for takeoff'", "setup");
document["ready"].Click();
Console.WriteLine(document.Title);

document.Title = "Managed";
ui.ExecuteLua("assert(rmlui.contexts.hud.documents.menu.title == 'Managed')");
```

An event handler receives `event`, `element` and `document`. A top-level script can look up a document using its context name and body ID as shown above. A renderer and font are needed to display the button. The example uses headless DOM operations.

`ExecuteLuaFile("scripts/menu.lua")` uses the RmlUi file interface. In RML, use `<script src="menu.lua"></script>` inside `<head>` for a script relative to the document source URL. See [embedding scripts](https://mikke89.github.io/RmlUiDoc/pages/lua_manual/embedding_script.html) and [attaching events](https://mikke89.github.io/RmlUiDoc/pages/lua_manual/attaching_to_events.html).

Use `ui.IsLuaEnabled` to check registration. `ExecuteLua` and `ExecuteLuaFile` throw `InvalidOperationException` when the plugin is disabled and `RmlException` for a failed Lua load or execution. Use `WithSystemInterface` to capture the interpreter's diagnostic via `LogMessage`. Document scripts passed to Lua use its native document virtual functions and report interpreter errors through logging.

Use `TryExecuteLua(code, name)` or `TryExecuteLuaFile(path)` to branch on the native success status. Both return false for Lua syntax or runtime errors. File execution also returns false for missing, empty or incomplete files. The loader closes each opened stream before executing the script or returning a read failure. Invalid arguments, disabled or disposed sessions and exceptions from managed callbacks still throw. Managed listeners receive events the script already raised even if it fails. When a managed listener runs Lua, the outer event loop delivers any events raised by that call.

## Handling document scripts in managed code

Use the core builder's `WithDocumentScriptLoader` to receive trusted document scripts synchronously on the session's thread. Return `true` after handling a request and `false` to defer to the native document, including Lua when enabled.

```csharp
using var ui = RmlUi.CreateBuilder()
    .WithDocumentScriptLoader(script =>
    {
        if (script.Content is not { } text || !text.StartsWith("say ", StringComparison.Ordinal))
            return false;
        Console.WriteLine(text[4..]);
        return true;
    })
    .Build();
```

The callback runs during document loads, header replay and explicit calls to `RmlDocument.LoadInlineScript` and `LoadExternalScript`. It receives owned strings with the document source URL, inline text and its native source path and line, or the external path. RmlUi resolves external links in headers and templates before calling the loader. Explicit external calls pass the supplied path directly. Native reparses during stylesheet reload can also request scripts and have a null context name.

The loader cannot call RmlUi APIs during the callback. A loader exception stops the remaining header scripts and propagates from the initiating managed call. An initial load with a failed loader discards the incomplete document before it can enter the context. A load initiated by Lua returns `nil` to Lua before the exception propagates to C#.

## Compile a reusable chunk

`CompileLua` compiles trusted text without running it. Invoke the chunk on the session thread and ask Lua to return a specific number of values. Each UI session uses one interpreter. For recurring handlers and frame updates, compile the chunk or capture the function during setup and reuse `Invoke` with typed arguments.

Use `TryCompileLua(code, out var chunk, name)` to branch on the compiler result. When compilation fails, the method returns false with a null chunk. Lua syntax diagnostics go to the system log. Argument, session and managed callback errors still throw.

```csharp
using var chunk = ui.CompileLua("local prefix, name = ...; return prefix .. ' ' .. name", "greeting");
var values = chunk.Invoke(["Hello", "Miles"], resultCount: 1);
Console.WriteLine((string)values[0]!);
```

Arguments support `null` for nil, Boolean values, `int`, `long`, `double`, and strings encoded as UTF-8. You can also pass `System.Numerics.Vector2`, `(int X, int Y)`, `RmlColor` and `RmlColorF` as `Vector2f`, `Vector2i`, `Colourb` and `Colourf`. Lua owns a fresh copy for each argument and can retain it after the call.

Results are owned C# values. RmlUiSharp copies live `Vector2f`, `Vector2i`, `Colourb` and `Colourf` userdata into the corresponding managed vector and color types. Tables, functions and other userdata are rejected. Lua 5.3 and later preserve integers as `long`. Older versions and LuaJIT report numbers as `double` and reject integer arguments outside the exact double integer range. All supported interpreters share a limit of 250 requested results per call. Lua pads missing results with nil and discards extra results. The interpreter restores the incoming stack after each compilation and call, including failures. Dispose a chunk to release its compiled function. Session shutdown releases any remaining chunks, including when hosting a supplied state.

`chunk.TryInvoke(arguments, out var results, resultCount)` returns false with null results if Lua execution or value transfer fails. Argument, session and managed callback errors still throw. Events raised before a Lua error are delivered after execution or by the active event drain.

## Retain a function defined in Lua

`CaptureLuaFunction(name)` holds the function currently stored under an exact Lua global name. Use `TryCaptureLuaFunction` when a script may omit the function. Global lookup bypasses Lua's `__index` hook. Reassigning the global leaves the captured closure callable, including its original upvalues.

```csharp
ui.ExecuteLua("local prefix = 'Ready, '; function greet(name) return prefix .. name end");
using var greet = ui.CaptureLuaFunction("greet");
Console.WriteLine(greet.Invoke(["Miles"], resultCount: 1)[0]);
```

Captured functions use the same typed invocation, stack restoration, and session ownership as compiled chunks. Dispose them on the session thread.

Pass a live `RmlLuaFunction` or `RmlLuaChunk` from the same session as an argument to `Invoke` or `TryInvoke`. Lua receives the original closure with its current upvalues.

```csharp
using var apply = ui.CompileLua("local callback, name = ...; return callback(name)");
Console.WriteLine(apply.Invoke([greet, "Miles"], resultCount: 1)[0]);
```

Lua can save that function for later. Disposing the managed wrapper releases its registry reference while any Lua references keep the closure alive. Function arguments are specific to these calls. The global variant API, managed object methods and call results still use their existing value types.

To capture a function in a module table, pass the global name and the exact keys to follow.

```csharp
ui.ExecuteLua("ui_module = { messages = { greet = function(name) return 'Ready, ' .. name end } }");
using var greet = ui.CaptureLuaFunction("ui_module", ["messages", "greet"]);
```

Each key is a literal string, so a single key may contain dots. Use valid Unicode without embedded NUL. Lookup bypasses `__index` at each step. An empty path refers to the global itself. Captured functions receive the arguments supplied by the caller. For a method declared with Lua's colon syntax, bind the receiver in a Lua closure before capturing it.

## Exchange globals

The session can copy scalar, vector and color entries into and out of the selected interpreter's global table. Global names are exact strings and reads and writes bypass table metamethods.

```csharp
ui.SetLuaGlobalVariant("active", true).SetLuaGlobalIndex("selected", 0);
ui.ExecuteLua("assert(active and selected == 1); selected = 2");
int selectedIndex = ui.GetLuaGlobalIndex("selected"); // 1 in C#
```

`SetLuaGlobalVariant` accepts nil, Boolean, signed integer, double and UTF-8 string inputs using RmlUi's native variant writer. Lua 5.1, 5.2 and LuaJIT reject integer writes outside the inclusive range −2⁵³ to 2⁵³ to avoid precision loss. For scalars, `GetLuaGlobalVariant` uses RmlUi's native reader, which represents every Lua number as a double and ends strings at the first NUL byte. Missing globals, nil, tables, functions, threads and unsupported userdata map to null. Native light userdata cannot cross the managed boundary.

Use `ui.GetLuaGlobalScalar("caption")` for the scalar conversions of a chunk result. The copy preserves embedded NULs in UTF-8 strings and returns tagged integers as `long` on Lua 5.3 and later. Other numbers return as `double`. Nil and missing globals return null. Tables, functions, threads and userdata raise `RmlException`.

`SetLuaGlobalVariant` also copies `System.Numerics.Vector2`, `(int X, int Y)`, `RmlColor` and `RmlColorF` into Lua-owned `Vector2f`, `Vector2i`, `Colourb` and `Colourf` userdata, respectively. Both coordinates of a `Vector2i` retain their full 32-bit integer precision. `GetLuaGlobalVariant` returns the corresponding managed copy from live owned userdata, including values created by Lua constructors. Colors retain their RGBA channels.

```csharp
ui.SetLuaGlobalVariant("offset", new System.Numerics.Vector2(2, 4));
ui.ExecuteLua("offset.x = 8");
var offset = (System.Numerics.Vector2)ui.GetLuaGlobalVariant("offset")!;
```

## Expose a managed object

Use attributes to select which properties and methods RmlUi document scripts can access. A single Lua package reference brings in the core library and its source generator. The generator creates an `RmlLuaObject<T>` schema at compile time. Bind the object before loading the document.

```csharp
[RmlLuaObject]
public sealed partial class Menu
{
    [RmlLuaProperty] public string PageTitle { get; set; } = "Settings";
    [RmlLuaProperty("selection", Writable = true)] public int? SelectedItem { get; set; }
    [RmlLuaMethod("open")] public string OpenPage(int item) => $"{PageTitle} {item}";
    public string InternalNote { get; set; } = "";
}
```

```csharp
ui.BindLuaObject("menu", new Menu());
using var document = context.LoadDocumentFromMemory("""
    <rml>
      <head><script>menu.selection = 2</script></head>
      <body><button onclick="document.title = menu:open(menu.selection)">Open</button></body>
    </rml>
    """).Show();
```

By default, the schema includes only annotated public instance members declared on the partial class. Set `[RmlLuaObject(IncludeInheritedMembers = true)]` on a derived class to include annotated public instance members from its base classes. Virtual calls follow normal C# dispatch. The nearest annotated override supplies the Lua name and settings. Distinct members with the same Lua name produce a generator error.

Names default to lower snake case, so Lua reads `menu.page_title` and sees `nil` for `menu.internal_note`. Properties are read-only unless `Writable = true` selects a public setter. Methods use colon syntax and require exactly their declared arguments, up to 32. A `void` method returns Lua `nil`.

Use `bool`, `string`, `int`, `long`, `double`, `System.Numerics.Vector2`, `(int X, int Y)`, `RmlColor`, `RmlColorF` or nullable forms. Lua `nil` requires a nullable input. Vector and color inputs enable the same owned copies as the fluent schema. Integer inputs require whole values in range. For `long`, floating-point inputs must also be within ±2⁵³. Lua 5.3 and later can pass the full signed 64-bit range as integers. Conversion from a Lua integer to `double` must be exact. Invalid arguments fail before the setter or method runs.

### Let scripts create an annotated object

Register a factory to let trusted Lua scripts create a managed object through its annotated schema. The factory takes no Lua arguments. Scripts can configure the returned object through its writable properties.

```csharp
ui.BindLuaFactory("make_menu", static () => new Menu());
ui.ExecuteLua("local menu = make_menu(); menu.selection = 2");
```

Each call runs the supplied C# delegate on the session thread and returns a userdata whose members come from the schema captured at registration. Replacing the global leaves any saved factory references usable for the current session. Lua retains each created instance until its userdata and saved methods become unreachable. Session shutdown releases the factories and instances, including bindings held by a host-owned Lua state.

### Define the schema fluently

To select members separately for each binding, pass a schema explicitly.

```csharp
var schema = new RmlLuaObject<Player>()
    .Property("name", player => player.Name, (player, value) => player.Name = (string)value!)
    .Method("greet", (player, _) => $"Hello {player.Name}");
ui.BindLuaObject("pilot", player, schema);
ui.ExecuteLua("pilot.name = 'Miles'; assert(pilot:greet() == 'Hello Miles')");
```

Lua retains the object while its userdata or a bound method remains reachable. Replacing the global leaves existing references intact. Session shutdown releases all managed objects, including those referenced by a host-owned Lua state that outlives the session. A schema is copied when each object is bound. Callbacks cannot re-enter RmlUi. Methods accept up to 32 arguments and setters accept one value. By default, both accept only scalars.

Each binding creates distinct Lua userdata. By default, two bindings of the same managed instance compare unequal. Call `UseReferenceEquality()` before binding both views to make Lua's `==` and `~=` compare the underlying CLR references.

```csharp
var reader = new RmlLuaObject<Player>().UseReferenceEquality().Property("name", value => value.Name);
var editor = new RmlLuaObject<Player>().UseReferenceEquality().Method("rename",
    (value, args) => value.Name = (string)args[0]!);
ui.BindLuaObject("reader", player, reader).BindLuaObject("editor", player, editor);
ui.ExecuteLua("assert(reader == editor and not rawequal(reader, editor) and reader.rename == nil)");
```

Both bindings must be live and opted in. Existing bindings keep their original settings. The comparison uses `ReferenceEquals` and never invokes the object's `Equals` or `GetHashCode`. Each view keeps its own members and lifetime. Lua table keys and saved method receivers still use the exact userdata, so `editor.rename(reader, 'Miles')` fails.

Call `schema.AllowVectorAndColorArguments()` before `BindLuaObject` to also receive copies of owned Lua `Vector2f`, `Vector2i`, `Colourb` and `Colourf` values as `System.Numerics.Vector2`, `(int X, int Y)`, `RmlColor` and `RmlColorF`. This includes Lua constructors and values previously returned by managed members. Later edits to the Lua userdata leave the managed copy unchanged. The option applies to future bindings of this schema.

Methods and getters can return a scalar, `System.Numerics.Vector2`, `(int X, int Y)`, `RmlColor` or `RmlColorF`. Each vector or color becomes a fresh Lua-owned `Vector2f`, `Vector2i`, `Colourb` or `Colourf`. A script can edit or retain that copy after releasing the managed object. A later property read or method call gets a new copy.

Use `MethodWithResults` to return up to 32 supported values from one method. A `[RmlLuaMethod]` whose C# return type is `RmlLuaResults` selects the same behavior in the generated schema. `RmlLuaResults.Empty` returns zero values. A null element in `RmlLuaResults.From([value, null])` returns nil at that position. Ordinary methods still return one value, including nil for a generated void method.

```csharp
var schema = new RmlLuaObject<Dictionary<string, string>>()
    .MethodWithResults("try_read", (settings, args) =>
        settings.TryGetValue((string)args[0]!, out var value)
            ? RmlLuaResults.From([true, value])
            : RmlLuaResults.From([false, null]));
var values = new Dictionary<string, string> { ["theme"] = "dark" };
ui.BindLuaObject("settings", values, schema);
ui.ExecuteLua("local found, theme = settings:try_read('theme')");
```

`SetLuaGlobalIndex` and `GetLuaGlobalIndex` use the upstream zero-based to one-based conversion. They support minus one in C# as the no-selection value, represented by zero in Lua. The getter accepts whole numeric values in the range from zero through `int.MaxValue`. Use these methods on the session thread. Each call restores the interpreter stack on return, including conversion failures.

Call `ui.GetLuaGlobalLength("inventory")` to read a global's Lua length. The global lookup is raw. Lua can invoke the value's `__len` metamethod while computing the length. Strings report their UTF-8 byte length, including any embedded NUL bytes. Table lengths follow the selected interpreter's rules. The operation uses RmlUi's compatibility helpers on Lua 5.1 and LuaJIT and restores the incoming stack even if a metamethod fails.

## Context lifetime

Lua context wrappers and their `documents` collections borrow the native context. After the context closes, its old wrappers, collections, and saved iterators reject operations that need a live context. Look up a fresh wrapper through `rmlui.contexts` if a context with the same name is created again.

Element listeners receive the element's current owner document at each dispatch. If you retain a subtree with `RemoveChild`, a listener on an ordinary element in that subtree receives `nil` for `document` while detached. After `AppendChild` the next event receives the owner document again.

Event userdata and their parameter views are borrowed for the native dispatch. Lua errors report expired events, parameter lookups, and saved iterators after dispatch returns. A live event can be shared across listeners in the same dispatch, and its target and current element accessors return `nil` if the corresponding element has already been destroyed.

Lua document, element and control userdata borrow the native element. Saved methods, getters and casts check that the element is still live. The `attributes`, `child_nodes`, `style` and select `options` proxies check their owner on each access. Attribute and style iterators snapshot property names and read values from the live element. A detached element stays usable while its native owner is retained. An element whose native owner has released it raises a Lua error on access.

`Element.new` creates an owning Lua value. The element pointers returned by document factories transfer ownership exactly once when inserted. If a Lua callback runs garbage collection from inside a protected element call, collected native owners are released when the outermost call returns. Native objects still owned by Lua are released during session shutdown, including when a host-owned Lua state remains open.

`rmlui:RegisterTag` keeps the supplied Lua `ElementInstancer` alive for the UI session. Replacing a named registration changes subsequent instantiations and keeps the previous instancer alive for its existing elements. The fallback tag `*` is reserved for native control construction. Shutdown restores the native factory registrations before releasing the Lua instancers.

Calling `context:Update()` from a Lua tag instancer raises a Lua error for any context. A tag can be created while RmlUi is updating data models. Wait until instancing finishes before updating the context.

Document and element userdata, including element wrappers obtained from an event, are separate native borrows. Keep them within their native lifetimes, including when a context or document is removed.

## Host-owned state

```csharp
using var state = RmlLuaState.Create();
using var ui = RmlUi.CreateBuilder().WithLua(state).Build();
ui.ExecuteLua("assert(type(rmlui) ~= 'nil')");
var interpreter = ui.GetLuaState();
Console.WriteLine(interpreter.IsState(state)); // True
Console.WriteLine(interpreter.StackDepth);
```

Use `GetLuaState()` for a read-only view of either a built-in or host-owned interpreter. The view reports the current main-stack depth and can compare identity with a live state from the selected package. Both queries run on the session's creating thread. Disposing the session invalidates its view. Disposing a supplied state makes that handle unavailable for comparisons, while the session's lease keeps its interpreter usable through shutdown.

The session retains a reference to the state through native shutdown. Create a fresh `RmlLuaState` for each session because Lua globals can retain native objects from the session where they were created. Dispose the session first, then the state. `RmlLuaState` derives from `System.Runtime.InteropServices.SafeHandle`. It owns a Lua pointer and releases it through the same module that created it. The API accepts a state created by the selected package. Never exchange state pointers between independently built Lua libraries.
