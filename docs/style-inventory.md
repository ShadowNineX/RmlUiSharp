# RmlUi 6.3 box and style API inventory

This inventory compares the pinned public headers with the managed box, animation and style APIs. Available means a corresponding managed operation exists. Partial means an overload, signature, ownership or behavior differs. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete behavioral parity.

Each section covers public declarations in its own header. Constructors, destructors, operators, protected hooks, private members and public fields are outside the declaration-name check. The native `Property` data fields and `Tween` callback constructor are therefore described separately below. See also the [core API inventory](api-inventory.md).

Run `dotnet run --file tools/inventory.cs` from the repository root to check all inventory pages. Run `dotnet run --file tools/inventory.cs -- --self-test` to exercise missing-name detection for an interface, control and `RenderBox.GetFillSize`. The standard-library-only checker finds distinct public declaration names on individual lines. It is not a C++ parser or a managed parity test. Review overloads, multiline declarations, templates, inherited members and behavior manually. If offline NuGet audit fails, add `-p:NuGetAudit=false`.

## Box.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Box.h). Managed [RmlBox and related types](../src/RmlUiSharp/RmlBox.cs) represent box data independently of native pointers. `RmlElement.GetBox`, `SetBox`, `AddBox`, and `BoxCount` provide element access.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetPosition`, `GetSize`, `GetEdge`, `GetCumulativeEdge`, `GetSizeAcross`, `GetFrameSize` | Available as same-named `RmlBox` calculations, subject to managed argument validation. `GetSize` supports the content and area forms. |
| `SetContent`, `SetEdge` | Partial through immutable `RmlBox` values. Change `Content` with a `with` expression and use `WithEdge` to obtain a new box, then assign it to an element with `SetBox` or `AddBox`. |

## RenderBox.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/RenderBox.h). `RmlRenderBox` is a managed value snapshot. `RmlElement.GetRenderBox` obtains a snapshot for an element box.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetFillSize`, `GetFillOffset`, `GetBorderOffset`, `GetBorderWidths`, `GetBorderRadius` | Partial through `FillSize`, computed `FillOffset`, `BorderOffset`, `BorderWidths`, and `BorderRadius` properties. `FillBounds` combines the border position and fill inset in the same coordinate space as `BorderOffset`. Edge and corner sets use managed value types. |
| `SetFillSize`, `SetBorderOffset`, `SetBorderWidths`, `SetBorderRadius` | Partial through `with` expressions on the immutable snapshot. These produce a managed value rather than mutating the element's native render box. |

## Tween.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Tween.h) and [managed animation API](../src/RmlUiSharp/RmlElement.Animation.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `reverse`, `to_string` | Available through `RmlTween.Reverse()` and `ToString()`. Reversal returns an immutable value. The native engine formats the name. |

[Animation and custom tweens](animation.md) covers standalone evaluation, named curves, mixed incoming and outgoing curves and managed callbacks. `RmlTween` equality uses value semantics, including .NET delegate equality for custom functions.

## Property.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Property.h) and [managed element style operations](../src/RmlUiSharp/RmlElement.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `ToString`, `GetNumericValue` | Available through [style snapshots](styles.md). `RmlStyleProperty.Text` and `ToString()` return the native formatted value. `NumericValue` stores the native numeric result. `RmlUi.FormatNumericValue` calls `Property::ToString` for a standalone numeric property without a definition. |
| `Get` | Partial through `Value` for scalar, vector, color, and decoration-list variants. The snapshot also includes unit, specificity, parser index and source. Native definition pointers and engine-owned objects stay in RmlUi. |

## PropertyDefinition.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertyDefinition.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `AddParser`, `SetRelativeTarget` | Partial through `RegisterStyleProperty` and `RegisterStylePropertyWithParsers`. A new definition accepts an ordered parser chain, per-parser arguments and a relative target. After registration, `RmlPropertySpecification.AddParser` and `SetRelativeTarget` edit independent local longhands, and `RmlUi.AddStylePropertyParser` and `SetStylePropertyRelativeTarget` edit global custom longhands registered through the session. Appending a parser requires a parsed default. Built-in and effect definitions are available for inspection. |
| `ParseValue`, `GetValue` | Available through `RmlUi.TryParseProperty` and `RmlParsedProperty.GetDefinitionValue()` for a retained global property. Use `RmlEffectSpecification.TryParseValue` for direct parsing by a local longhand ID. Both return the native conversion result alongside the formatted text, including false for recognized keywords. |
| `IsInherited`, `IsLayoutForced`, `GetDefaultValue`, `GetRelativeTarget`, `GetId` | Available on [RmlPropertyDefinition](styles.md#property-ids-and-definitions) returned by `RmlUi.GetPropertyDefinition` by ID or name. `RmlElementStyle.ResolvePropertyRelativeLength` uses the live definition's relative target while evaluating an element's supplied value. |

## StyleSheetSpecification.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StyleSheetSpecification.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Initialise`, `Shutdown` | Partial. The RmlUi session manages native initialization and shutdown. Individual stylesheet specification lifecycle calls are not exposed. |
| `RegisterParser`, `GetParser`, `RegisterProperty`, `RegisterShorthand` | Partial through `RegisterStyleParser`, `HasPropertyParser`, `TryParseStyleValue`, `RegisterStyleProperty`, `RegisterStylePropertyWithParsers` and `RegisterStyleShorthand`. Native definitions are registered in the session registry. Custom Flex registration requires three distinct longhands that accept the native defaults for omitted values and `none`. Parser pointers remain native. |
| `GetProperty`, `GetRegisteredProperties`, `GetRegisteredInheritedProperties`, `GetRegisteredPropertiesForcingLayout` | Available through `RmlUi.GetPropertyDefinition` and the corresponding property ID sets on the session. |
| `GetShorthandUnderlyingProperties` | Available through the session for global shorthands. `RmlEffectSpecification.GetShorthandUnderlyingProperties` applies the same recursive union to an effect or independent specification's local IDs. |
| `GetShorthand` | Available through `RmlUi.GetShorthandDefinition` by name or ID, including ordered items, parser type and inheritance. |
| `GetPropertySpecification` | Partial. The session exposes global IDs, default values, metadata, declaration parsing and shorthand expansion. `RmlUi.CreatePropertySpecification` creates an independent native specification with local registration and parsing. Direct access to the global specification object remains native. |
| `ParsePropertyDeclaration` | Available through `RmlUi.TryParsePropertyDeclaration` for snapshots or `RmlPropertyDictionary.TryParseDeclaration` for repeated parsing into a session-owned native dictionary. |
| `GetPropertyId`, `GetShorthandId`, `GetPropertyName`, `GetShorthandName` | Available as same-named `RmlUi` methods. Tests verify all 99 built-in property IDs and 20 shorthand IDs. |
