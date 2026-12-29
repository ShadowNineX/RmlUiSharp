# RmlUi 6.3 foundational headers

This page records how the [pinned include tree](https://github.com/mikke89/RmlUi/tree/6.3/Include/RmlUi) relates to .NET. Some headers configure the native build or collect other includes. For templates, an equivalent managed operation on a bound object does not expose a general-purpose C++ container. See the [complete audit](header-coverage.md) for the scope of the automated declaration check.

## ../Core.h

Umbrella include for the core API. Reference the `RmlUiSharp` package and import `RmlUiSharp` in C#. The [core inventory](api-inventory.md) records the free functions of the separate `Core/Core.h` header.

## ../Debugger.h

Umbrella include for the native debugger. [Debugger operations](data-inventory.md) are available through the core package.

## ../Lua.h

Umbrella include for the optional Lua integration. The [extension inventory](extension-inventory.md) distinguishes managed script execution from native helper APIs. Installing core alone does not load Lua.

## ../Config/Config.h

Native configuration for containers, strings, smart pointers, hashes, transforms and runtime type information. The bridge and engine agree on the standard-library container configuration. C# consumes strings, spans, numerics and typed views at the boundary. Substituting C++ types requires a consistent native rebuild.

## Header.h

Linkage, export visibility and compiler-specific annotations for the core shared library. These belong to native builds and have no independent managed operation.

## ../Debugger/Header.h

Native debugger symbol visibility. The package supplies the corresponding runtime binary for each supported target.

## ../Lua/Header.h

Native Lua symbol visibility. The [optional Lua packages](extensions.md) supply binaries for the selected interpreter.

## Platform.h

Compile-time platform and compiler detection. Consumers select compatible native assets through .NET runtime identifiers. A native platform macro alone does not imply the package supports that target.

## Debug.h

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Assert` | Available through `RmlUi.ReportAssertion(message, fileName, lineNumber)`. It returns true to continue or false when the logger requests a debugger break. The method itself never triggers a breakpoint. |

The native reporter sends the literal message, a newline and `fileName:lineNumber` at Assert severity. It preserves negative line numbers and uses dynamic formatting beyond the ordinary log buffer. On desktop Windows the default logger opens a modal dialog. Supply an `IRmlSystemInterface.LogMessage` implementation that returns true or false to handle the decision directly. Returning null delegates to the native logger. The assertion macros and non-recursion guard remain native.

## Log.h

`RmlUi.LogMessage` calls `Message` with the requested `RmlLogType`. `RmlUi.LogParseError` calls `ParseError` and reports Error severity. RmlUi prefixes parse errors with `fileName:lineNumber: ` or `fileName: ` for negative line numbers. Both methods take literal text, including percent signs, and reject embedded NUL and malformed UTF-16. The native calls use a 1,024-byte buffer with a formatting bound of 1,022 bytes, retaining up to 1,021 UTF-8 bytes including any prefix. If that cutoff splits a UTF-8 sequence, `IRmlSystemInterface.LogMessage` receives a replacement character. Managed callback exceptions propagate to the initiating C# operation. On desktop Windows, the default handler displays a modal dialog for Assert severity.

## Profiling.h

Compile-time native profiling instrumentation. No C# control surface for the native profiler macros. Measuring host-side render and update calls does not expose individual native zones.

## Dictionary.h

`GetIf` and `Get` provide typed C++ dictionary access. In managed code, use `TryGetValue` on snapshots and `GetAttribute<T>` for native conversion with a fallback. Mutating a snapshot cannot edit the native dictionary. See [attributes](attributes.md) and [property dictionaries](effect-inventory.md).

## Types.h

Shared aliases for strings, bytes, vectors, colors, transforms, native handles, collections, event parameters, elements, attributes and effect resources. They map by use site in the [value](value-inventory.md), [graphics](graphics-inventory.md), [interface](interface-inventory.md) and [data](data-inventory.md) inventories. Conversion supports a subset of variant alternatives. Pointer and lifetime conventions are specific to each API. No general C# equivalent for native pointer aliases, STL hashing or arbitrary script objects is provided.

## Span.h

C++ `data`, `size`, `empty`, `begin` and `end` correspond to borrowed buffers, lengths, emptiness and iteration. Managed methods expose `ReadOnlySpan<T>` or owned snapshots. A callback span is valid only for the callback. Copy data that must outlive the call.

## StableVector.h

Native indexed storage with recyclable slots. `insert`, `erase`, `empty`, `size`, `reserve`, `clear`, `for_each` and indexing are internal container operations. No public managed stable-vector container or persistent slot index is exposed.

## ObserverPtr.h

`GetObserverPtr`, `get`, `reset`, dereference, null checks and comparisons implement native observation without ownership. The bridge uses observers for elements and checks that an element still exists before resolving a stored ID. C# callers use managed wrappers with document and session lifetime guards. Pool helpers `AllocateObserverPtrBlock`, `DeallocateObserverPtrBlockIfEmpty`, `InitializeObserverPtrPool` and `ShutdownObserverPtrPool` stay internal to RmlUi.

## Traits.h

`Release` and native releasers mediate deletion through the owning module. Bound resources use explicit disposal or a documented ownership transfer. `RmlElement.MatchesNativeClassOf` uses the pinned [`GetClassIdentifier` and `IsClass` declarations](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Traits.h#L71-L85) for exact class or subclass checks against another live element. The bridge keeps the class identifiers native. `GetNewId`, `Id`, `GetStaticClassIdentifier`, `rmlui_dynamic_cast`, `rmlui_static_cast` and `rmlui_type_name` remain native type machinery.

## UniqueRenderResource.h

Native move-only resource ownership uses `InvalidHandle` and boolean validity checks. The protected `Clear`, `ReleaseInDerived` and `MoveFrom` operations stay internal. Managed renderers implement resource callbacks and release their own resources. See the [graphics inventory](graphics-inventory.md).

## Containers/robin_hood.h

Vendored map and set implementation. The bridge and pinned engine use `RMLUI_NO_THIRDPARTY_CONTAINERS`. This dependency's own templates are outside the RmlUi declaration check.

## Containers/itlib/flat_map.hpp

Vendored flat-map implementation excluded by the standard-library container configuration. No managed dependency or public replacement template.

## Containers/itlib/flat_set.hpp

Vendored flat-set implementation excluded by the standard-library container configuration. No managed dependency or public replacement template.
