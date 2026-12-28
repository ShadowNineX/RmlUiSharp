# Using Lua from C#

The [RmlUi Lua manual](https://mikke89.github.io/RmlUiDoc/pages/lua_manual.html) covers scripting documents and attaching event handlers. RmlUiSharp exposes the upstream plugin and interpreter from C#. Lua is optional and is never enabled by loading the core assembly.

## Choose one interpreter

The [upstream requirements](https://mikke89.github.io/RmlUiDoc/pages/lua_manual/getting_started.html) target Lua 5.1 and later, including LuaJIT. Each package pairs a specific interpreter with its matching native bindings. The managed API is the same. Reference exactly one of these packages in an application.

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

Use `ui.IsLuaEnabled` to check registration. The C# interpreter methods throw `InvalidOperationException` when the plugin is disabled and `RmlException` for a failed Lua load or execution. Use `WithSystemInterface` to capture the interpreter's diagnostic via `LogMessage`. The document methods `LoadInlineScript` and `LoadExternalScript` follow the native virtual functions. Their base implementation does nothing without a scripting plugin, and errors are reported through logging.

## Compile a reusable chunk

`CompileLua` compiles trusted text without running it. Invoke the chunk on the session thread and ask Lua to return a specific number of values.

```csharp
using var chunk = ui.CompileLua("local prefix, name = ...; return prefix .. ' ' .. name", "greeting");
var values = chunk.Invoke(["Hello", "Miles"], resultCount: 1);
Console.WriteLine((string)values[0]!);
```

Arguments support `null` for nil, Boolean values, `int`, `long`, `double`, and strings encoded as UTF-8. Results are owned C# values. Lua 5.3 and later preserve integers as `long`; older versions and LuaJIT report numbers as `double`. The older versions reject integer arguments outside the exact double integer range. All supported interpreters share a limit of 250 requested results per call. Lua pads missing results with nil and discards extra results. Results containing tables, functions, or userdata are rejected. The interpreter restores the incoming stack after each compilation and call, including failures. Dispose a chunk to release its compiled function. Session shutdown releases any remaining chunks, including when hosting a supplied state.

## Exchange scalar globals

The session can copy scalar entries into and out of the selected interpreter's global table. Global names are exact strings and reads and writes bypass table metamethods.

```csharp
ui.SetLuaGlobalVariant("active", true).SetLuaGlobalIndex("selected", 0);
ui.ExecuteLua("assert(active and selected == 1); selected = 2");
int selectedIndex = ui.GetLuaGlobalIndex("selected"); // 1 in C#
```

`SetLuaGlobalVariant` accepts nil, Boolean, signed integer, double and UTF-8 string inputs. It uses RmlUi's native variant writer. Lua 5.1, 5.2 and LuaJIT reject integer writes outside the inclusive range −2⁵³ to 2⁵³ to avoid precision loss. `GetLuaGlobalVariant` copies an owned snapshot using the native reader. That reader represents every Lua number as a double, ends strings at the first NUL byte, and maps missing globals, nil, tables, functions and regular userdata to null. Native light userdata cannot cross the managed boundary. Use chunk results when you need an integer tag on Lua 5.3 or later or a string containing NUL.

`SetLuaGlobalIndex` and `GetLuaGlobalIndex` use the upstream zero-based to one-based conversion. They support minus one in C# as the no-selection value, represented by zero in Lua. The getter accepts whole numeric values in the range from zero through `int.MaxValue`. Use these methods on the session thread. Each call restores the interpreter stack on return, including conversion failures.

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
