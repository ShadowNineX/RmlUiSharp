# Inspecting styles

After changing styles or classes, call `context.Update()` before inspecting computed position, display and float values or properties selected by stylesheet rules. `GetStyleProperty` follows RmlUi's property resolution and can find inherited properties. `GetLocalStyleProperty` checks the element's inline declarations and matching stylesheet rules without following inheritance. Either returns null when no property exists.

```csharp
context.Update();
RmlStyleProperty? width = element.GetStyleProperty("width");
if (width is not null)
{
    Console.WriteLine($"{width.Name} = {width.Text} ({width.Unit})");
    Console.WriteLine($"Source: {width.Source?.Path}");
}

foreach (RmlStyleProperty property in element.GetLocalStyleProperties())
    Console.WriteLine($"{property.Name}: {property.Text}");

float pixels = element.ResolveNumericValue(new RmlNumericValue(25, RmlUnit.Percent), 400);
```

`GetLocalStyleProperties` snapshots inline declarations only. `IterateLocalProperties` also includes matching stylesheet properties and accepts an optional element to filter to properties inherited by that element. The filter element must belong to the same document. Returned properties and source information are snapshots, so later style changes do not mutate them. `Value` contains a managed scalar, vector or color when supported and is null for opaque values. `NumericValue` is meaningful for numeric units.

`ResolveLength` resolves length units in the element's context and returns zero for other numeric units. `ResolveNumericValue` also handles percentages and numbers using the supplied base value, and supports angles and `x` units. Both reject non-finite numbers and unsupported units. The `Position`, `Display` and `Float` properties expose RmlUi's computed enum values.

## Parsing declarations

Use the running session's RCSS parser to check a value without modifying a document. A shorthand expands into its individual properties. Read them by name because native dictionaries have no guaranteed order.

```csharp
if (ui.TryParsePropertyDeclaration("margin", "4px 8px", out var margins))
{
    var left = margins.Single(p => p.Name == "margin-left");
    Console.WriteLine(left.NumericValue.Number); // 8
}
```

Unknown names and invalid declarations return false with an empty list. A custom property such as `--spacing` stores its expression. If a shorthand contains `var()`, RmlUi returns the shorthand expression and placeholders for the dependent properties. To inspect the final value, apply the declaration with `SetStyle`, update the context, then read the expanded property with `GetStyleProperty`. Use `GetLocalStyleProperty` to see the unresolved expression.

## Property IDs and definitions

The session maps names and built-in IDs with `GetPropertyId`, `GetPropertyName`, `GetShorthandId`, and `GetShorthandName`. `GetRegisteredProperties`, `GetRegisteredInheritedProperties`, and `GetRegisteredPropertiesForcingLayout` return snapshots of the registered property IDs. `GetShorthandUnderlyingProperties` returns the property IDs expanded by a shorthand. `GetShorthandDefinition("border")` preserves its four ordered nested shorthands and the native parser mode. Each item has either a `Property` or `Shorthand` ID, plus `IsOptional` and `Repeats` flags. Look up a definition by ID or name with `GetPropertyDefinition` to inspect its name, default value, inheritance, layout effect, and relative-unit target. An unknown definition returns null.

Use `TryParseProperty` when a parsed value should be reused as a typed native property. Dispose the returned `RmlParsedProperty` when finished. Its `Value` is a managed snapshot, while passing the parsed property to an element requires a live handle.

```csharp
if (ui.TryParseProperty(RmlPropertyId.Width, "48px", out var parsed))
{
    using var width = parsed;
    element.SetStyle(width);
    context.Update();
    RmlStyleProperty? current = element.GetStyleProperty(RmlPropertyId.Width);
    Console.WriteLine(current?.Text);
    element.RemoveStyle(RmlPropertyId.Width);
}
```

`GetLocalStyleProperty` also accepts an ID. Parsed values work with `Animate` and `AddAnimationKey`. An explicit animation start must use the same property ID as the target. An element or animation keeps its own copy, so you can dispose the parsed value immediately after applying it. Parsing an invalid ID or value returns false and no parsed property.
