# RmlUi 6.3 data binding and debugger API inventory

This compares public declarations in the pinned headers with the managed data binding and debugger APIs. Available means a corresponding managed operation exists. Partial means an overload, signature, ownership or behavior differs. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete parity. The [binding guide](data-binding.md) describes the supported managed workflow.

Run `dotnet run --file tools/inventory.cs` from the repository root to check declaration names across all inventory pages. Run `dotnet run --file tools/inventory.cs -- --self-test` to exercise missing-name detection, including a data registration method and a debugger function. If offline NuGet audit fails, add `-p:NuGetAudit=false`. The checker reads individual lines and is not a C++ parser or a managed parity test. Constructors, operators, free functions outside the specifically handled core and debugger headers, templates, multiline declarations, overloads, inheritance and implementation behavior need manual review.

## DataModelHandle.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataModelHandle.h). [RmlDataModel](../src/RmlUiSharp/RmlDataModel.cs) combines the managed binding and handle roles. This section overlaps the [core API inventory](api-inventory.md).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `IsVariableDirty`, `DirtyVariable`, `DirtyAllVariables` | Available as `IsDirty`, `DirtyVariable`, and `DirtyAll` with session and lifetime validation. |
| `GetModelHandle` | Partial. `RmlDataModel` combines the managed constructor and handle roles without exposing either native object. |
| `Bind`, `BindFunc` | Partial through managed scalar values, scalar lists, `BindRows`, `BindStructure`, `BindStructures`, attributed properties and `BindFunc<T>` for scalar and enum callbacks. `BindVariantFunc`, `MemberVariant`, and `CollectionOfVariants` support changing scalar variant types while preserving exact representations. Supported managed object-row shapes are narrower than arbitrary native variables. |
| `BindEventCallback`, `RegisterTransformFunc` | Partial through `BindEventCallback`, `[RmlCommand]` and `RegisterTransform`. Managed argument and result variants are restricted, and synchronous callbacks cannot re-enter RmlUi. Transforms apply to models using the same native registry. |
| `BindCustomDataVariable`, `RegisterArray`, `RegisterStruct` | Partial through registered native scalars, typed structures and arrays, and model-owned containers. `BindMap` and `BindMapRows` expose writable runtime scalar members with replacement methods. `BindDataTree` publishes a recursive snapshot. `BindLiveDataTree` adds live scalar leaves with fixed container shape. `BindDynamicDataTree` uses a native custom definition to resolve current array lengths, keyed children, member names, and writable scalar leaves from managed providers. Arbitrary C++ definition subclasses stay native. |
| `RegisterScalar`, `RegisterCustomDataVariableDefinition`, `GetDataTypeRegister` | Partial through `RmlDataModel.RegisterScalar<T, TValue>` and `BindScalar<T>`. Native RmlUi owns scalar definitions for strings, Booleans, signed and unsigned integers, floating-point values, vectors and colors. Models can use the context default registry or an explicit session-owned registry. Arbitrary native definitions and direct raw registry access remain gaps. |

## DataStructHandle.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataStructHandle.h) and [row bindings](../src/RmlUiSharp/RmlDataModel.Rows.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `RegisterMember` | Partial. `BindRows` and `[RmlRowType<T>]` discover public `[RmlBind]` scalar properties on reference-type rows. Public setters allow writes. Explicit `RmlStructure<T>` schemas also support typed getters and setters, nested structures and collections. `ValueStructure` on explicit reference and value schemas binds nested CLR structs as native named structure members with whole-value replacement. `Collection` binds a scalar list member of either schema as a native array, with direct item writes to mutable lists. The source generator emits typed schemas for accessible attributed object graphs, including private models inside an accessible, non-generic partial class, struct or record, and selected closed forms of generic models via `[assembly: RmlGenerateSchema<TModel>]`. `RegisterDataStructure<T>` provides reusable managed context schemas. Unselected generic forms require explicit schemas, and native member pointers remain unavailable. |

## DataTypeRegister.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataTypeRegister.h). This section covers both `TransformFuncRegister` and `DataTypeRegister`.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Register` | Partial through `RmlDataModel.RegisterTransform` and `RmlDataModelRegistry.RegisterTransform`. Both restrict values to supported managed variants. An explicit shared registry can register transforms before a context or model exists. |
| `Call` | Available through `RmlDataModel.TryInvokeTransform` and `RmlDataModelRegistry.TryInvokeTransform`. Both call the selected native registry, including built-ins, and distinguish a missing transform from one that returns an empty variant. Results are owned managed snapshots. |
| `RegisterDefinition` | Partial through `RegisterScalar<T, TValue>`, which registers a native definition for a managed scalar. Root bindings use `BindScalar`, `BindScalars` or `BindScalarLists`. Explicit structure schemas use `MemberScalar` or `CollectionOfScalars`. Caller-created C++ definitions and arbitrary native family IDs remain open. |
| `GetDefinition` | Partial through `RmlContext.GetRegisteredScalarDefinition<T>` and `RmlDataModelRegistry.GetRegisteredScalarDefinition<T>`, which describe the scalar registered for a CLR type in the default or explicit registry. Lookup of arbitrary native C++ template types remains open. |
| `GetTransformFuncRegister` | Partial through `RegisterTransform` and `TryInvokeTransform` on a model or explicit shared registry. These operations use the same native registry as the model's data expressions. |

## DataVariable.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataVariable.h). The public classes here describe native variables and definitions rather than standalone managed objects.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Get`, `Set`, `Size`, `Child`, `Type` | Partial through `RmlDataModel.Variable(name)`, `RmlContext.GetDataModelVariable(modelName, name)` and `RmlContext.GetWritableDataModelVariable(modelName, name)`. Each call resolves named members and zero-based indices against the live native model. The addresses read native variants, sizes and definitions. Lua proxy addresses read existing scalar children and expose the raw length of a proxy's backing sequence. Native Lua `Child` and `Size` can invoke table metamethods, and `Child` can populate the proxy cache. The managed inspection skips those operations. `GetVariableKinds()` and `RmlContext.GetDataModelVariableKinds(name)` snapshot root types without evaluating their values. Both writable address types dirty the root on success. Lua writes support Boolean, number and string roots and previously materialized scalar children of Lua table roots. Other extension child writes remain a gap. |
| `ReflectMemberNames` | Available through `GetDefinition().MemberNames` on both address types for bound structure addresses. |
| `AddMember` | Partial through typed nested `RmlStructure<T>` and `RmlValueStructure<T>` schemas and generated attributed schemas. Changing an existing native definition remains open. |
| `GetDefinition` | Partial through `RmlDataVariable.GetDefinition` and `RmlReadOnlyDataVariable.GetDefinition`. Both use the native accessor and copy the definition's kind and reflected members. The returned snapshot remains valid when the binding changes or the model is disposed. |

The [native `RMLUICORE_API DataVariable MakeLiteralIntVariable(int value)`](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataVariable.h#L67) is used by `BindIntConstant` to bind a read-only native integer. Native definition constructors and pointer and member definition templates remain unavailable as direct managed equivalents. The check does not inventory free functions in this header. [DataTypes.h](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataTypes.h) defines native callbacks, addresses and pointer traits rather than a corresponding managed registry API. Managed callback signatures and snapshots differ from those native aliases.

## ../Debugger/Debugger.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Debugger/Debugger.h) and [RmlDebugger](../src/RmlUiSharp/RmlDebugger.cs). The debugger's native module is bundled with the core runtimes.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Initialise`, `Shutdown` | Partial through `RmlDebugger.Initialize` and `Dispose`. The managed wrapper checks lifetime and shuts down with the host context or session. If a managed callback fails after native initialization, the wrapper closes that generation before reporting the failure. |
| `SetContext` | Available through `SetContext`, with managed session and context validation. `ClearContext()` passes a null target to the [pinned debugger](https://github.com/mikke89/RmlUi/blob/6.3/Source/Debugger/DebuggerPlugin.cpp) and removes the inspection hook while keeping the host tools open. It leaves the target's next update to the caller. |
| `SetVisible`, `IsVisible` | Available through the `IsVisible` property. The getter reflects computed visibility after the host context updates. If the host unloads the menu, reads return false and writes have no effect. Dispose and reinitialize the debugger to recreate its tools. |

## Verification limits

The checker verifies names within the relevant section, not mapping accuracy or all overloads. Native type and callback ownership, update timing, object lifetimes, renderer support and AOT constraints require separate review and focused tests. Recheck the pinned header, bridge and managed implementation when changing a row.
