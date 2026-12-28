# RmlUi 6.3 data binding and debugger API inventory

This compares public declarations in the pinned headers with the managed data binding and debugger APIs. Available means a corresponding managed operation exists. Partial means an overload, signature, ownership or behavior differs. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete parity. The [binding guide](data-binding.md) describes the supported managed workflow.

Run `dotnet run --file tools/inventory.cs` from the repository root to check declaration names across all inventory pages. Run `dotnet run --file tools/inventory.cs -- --self-test` to exercise missing-name detection, including a data registration method and a debugger function. If offline NuGet audit fails, add `-p:NuGetAudit=false`. The checker reads individual lines and is not a C++ parser or a managed parity test. Constructors, operators, free functions outside the specifically handled core and debugger headers, templates, multiline declarations, overloads, inheritance and implementation behavior need manual review.

## DataModelHandle.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataModelHandle.h). [RmlDataModel](../src/RmlUiSharp/RmlDataModel.cs) combines the managed binding and handle roles. This section overlaps the [core API inventory](api-inventory.md).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `IsVariableDirty`, `DirtyVariable`, `DirtyAllVariables` | Available as `IsDirty`, `DirtyVariable`, and `DirtyAll` with session and lifetime validation. |
| `GetModelHandle` | Partial. `RmlDataModel` combines the managed constructor and handle roles without exposing either native object. |
| `Bind`, `BindFunc` | Partial through managed scalar values, scalar lists, `BindRows`, `BindStructure`, `BindStructures`, attributed properties and `BindFunc<T>`. Supported managed scalar types and object-row shapes are narrower than arbitrary native variables. |
| `BindEventCallback`, `RegisterTransformFunc` | Partial through `BindEventCallback`, `[RmlCommand]` and `RegisterTransform`. Managed argument and result variants are restricted, and synchronous callbacks cannot re-enter RmlUi. Transforms apply to the owning context. |
| `BindCustomDataVariable`, `RegisterArray`, `RegisterStruct` | Partial through registered native scalar bindings, managed scalar lists and reference-type rows, and typed nested `BindStructure` and `BindStructures` schemas. Arbitrary native variables and container types remain unavailable. |
| `RegisterScalar`, `RegisterCustomDataVariableDefinition`, `GetDataTypeRegister` | Partial through `RmlDataModel.RegisterScalar<T, TValue>` and `BindScalar<T>`. Native RmlUi owns and reuses a context-scoped scalar `VariableDefinition` with a Boolean, string or 32-bit integer representation. Arbitrary native definitions and direct registry access remain gaps. |

## DataStructHandle.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataStructHandle.h) and [row bindings](../src/RmlUiSharp/RmlDataModel.Rows.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `RegisterMember` | Partial. `BindRows` and `[RmlRowType<T>]` discover public `[RmlBind]` scalar properties on reference-type rows. Public setters allow writes. Explicit `RmlStructure<T>` schemas also support typed getters and setters, nested structures and collections. The source generator emits typed schemas for accessible attributed object graphs, including private models inside an accessible, non-generic `partial class` and selected closed forms of generic models via `[assembly: RmlGenerateSchema<TModel>]`. `RegisterDataStructure<T>` provides reusable managed context schemas. Unselected generic forms require explicit schemas, and native member pointers remain unavailable. |

## DataTypeRegister.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataTypeRegister.h). This section covers both `TransformFuncRegister` and `DataTypeRegister`.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Register` | Partial through `RmlDataModel.RegisterTransform`, which registers a managed transform for the context and restricts values to supported managed variants. |
| `Call` | Available through `RmlDataModel.TryInvokeTransform`. Calls the model's native context registry, including built-ins. The return value distinguishes a missing transform from an existing transform that returns an empty variant. Results are owned managed snapshots using the supported variant types. |
| `RegisterDefinition`, `GetDefinition`, `GetTransformFuncRegister` | Gap. Managed callers do not directly manipulate native definitions or registry pointers. |

## DataVariable.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataVariable.h). The public classes here describe native variables and definitions rather than standalone managed objects.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Get`, `Set`, `Size`, `Child`, `Type` | Partial as model-level scalar and collection binding behavior. Managed getters, setters and row/list access are exposed through binding APIs, not through general `DataVariable` or `VariableDefinition` objects. Arbitrary native variants, child addresses and definitions remain unavailable. |
| `ReflectMemberNames`, `AddMember` | Partial through discovery of marked public scalar row properties. Managed callers can also build a typed nested schema through `RmlStructure<T>` or use generated attributed schemas. Direct inspection or mutation of native `StructDefinition` instances is not exposed. |
| `GetDefinition` | Gap for direct access to an underlying native variable definition. |

The free function `MakeLiteralIntVariable`, native definition constructors, pointer and member definition templates are not exposed as direct managed equivalents. The check does not inventory free functions in this header. [DataTypes.h](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataTypes.h) defines native callbacks, addresses and pointer traits rather than a corresponding managed registry API. Managed callback signatures and snapshots differ from those native aliases.

## ../Debugger/Debugger.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Debugger/Debugger.h) and [RmlDebugger](../src/RmlUiSharp/RmlDebugger.cs). The debugger requires its optional native component.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Initialise`, `Shutdown` | Partial through `RmlDebugger.Initialize` and `Dispose`. The managed wrapper checks lifetime and shuts down with the host context or session. |
| `SetContext` | Available through `SetContext`, with managed session and context validation. |
| `SetVisible`, `IsVisible` | Available through the `IsVisible` property. The getter reflects computed visibility after the host context updates. |

## Verification limits

The checker verifies names within the relevant section, not mapping accuracy or all overloads. Native type and callback ownership, update timing, object lifetimes, renderer support and AOT constraints require separate review and focused tests. Recheck the pinned header, bridge and managed implementation when changing a row.
