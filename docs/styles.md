# Inspecting styles

Use `element.GetStyle()` for access to the native style declarations behind an element. `GetSpecifiedProperty(id)` reads through the cascade before variable substitution, including inherited values and defaults. `GetResolvedLocalProperty(id)` resolves variables on an inline declaration or matching rule. `GetSpecifiedCustomProperty(name)` and `GetSpecifiedShorthand(id)` preserve variable expressions.

`CopyInlineDeclarations()` returns an owned dictionary copy with ordinary declarations, named custom properties and pending shorthand entries. Dispose the copy when finished. Keep using the element's fluent setters to edit classes and styles.

`ResolveRelativeLength(value, target)` uses native containing-block or typography measurements. Use `ResolvePropertyRelativeLength(id, value)` to take the target from a built-in or session-registered longhand. For example, a percentage for `RmlPropertyId.Width` uses the element's native containing-block width. Update layout before resolving these values. `HasDirtyProperties` reports pending native property recomputation.

After changing styles or classes, call `context.Update()` before inspecting computed position, display and float values or properties selected by stylesheet rules. `GetStyleProperty` follows RmlUi's property resolution and can find inherited properties. `GetLocalStyleProperty` checks the element's inline declarations and matching stylesheet rules without following inheritance. Either returns null when no property exists.

Use `TryGetParsedStyleProperty` to copy a concrete cascaded longhand for reuse in the same RmlUi session. The copy preserves its native unit and declaration source and can outlive the source document. Dispose it after using it with an API such as `SetStyle` or `Animate`. Use `TryGetParsedLocalStyleProperty` to copy only a concrete local declaration. For a local `var()` expression or shorthand placeholder, use the cascaded lookup to retrieve RmlUi's resolved value.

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

`GetLocalStyleProperties` snapshots inline declarations only. `IterateLocalProperties` also includes matching stylesheet properties and accepts an optional element to filter to properties inherited by that element. The filter element must belong to the same document. Returned properties and source information are snapshots, so later style changes do not mutate them. `Value` can contain a managed scalar, vector, color, `RmlColorStopList`, or `RmlBoxShadowList`. Opaque native values appear as null. `NumericValue` is meaningful for numeric units.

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

Pass a registered `RmlPropertyId` to `TryParsePropertyDeclaration`, or a registered `RmlShorthandId` to `TryParseShorthandDeclaration`, to parse by ID. Unknown names, unknown IDs and invalid declarations return false with an empty list. A custom property such as `--spacing` stores its expression. If a shorthand contains `var()`, RmlUi returns the shorthand expression and placeholders for the dependent properties. To inspect the final value, apply the declaration with `SetStyle`, update the context, then read the expanded property with `GetStyleProperty`. Use `GetLocalStyleProperty` to see the unresolved expression.

Parsed `decorator` and `mask-image` values provide read-only lists of `RmlDecoratorDeclaration` snapshots. Parsed `filter` and `backdrop-filter` values provide `RmlFilterDeclaration` lists. The lists keep native declaration order and hold copied properties keyed by the applicable effect specification's local IDs. Named decorator references preserve their authored name and paint area. Read the named rule's properties separately through the stylesheet. The lists support up to 64 nested effect levels and stay available after style replacement or session disposal.

## Work with a native property dictionary

Use a session-owned `RmlPropertyDictionary` to collect declarations before inspecting or merging them. A failed parse leaves the existing dictionary unchanged. Parsed values and their property definitions stay native until you take a managed snapshot.

```csharp
using var defaults = ui.CreatePropertyDictionary();
using var overrides = ui.CreatePropertyDictionary();
defaults.TryParseShorthand(RmlShorthandId.Margin, "4px");
overrides.TryParseDeclaration(RmlPropertyId.MarginLeft, "12px");
overrides.SetSource(new RmlPropertySource("styles/layout.rcss", 27, ".layout"));
defaults.Import(overrides, specificity: 10);
var left = defaults.Get("margin-left");
var declarations = defaults.Format();
```

Use `TryParseDeclaration(name, value)` when the name comes from an RCSS source. The ID overloads accept global IDs, including properties and shorthands registered in the current session. A shorthand with a variable reference retains its expression and pending longhands.

Call `SetPropertyDefaults()` on the merged dictionary when you need every registered longhand. It fills only missing entries, so explicit declarations keep their source and specificity. Calling it before merging can introduce default values that compete with another dictionary's declarations.

`Get`, `Remove`, and `CopyFrom` accept ordinary names, custom property names such as `--spacing`, and unresolved variable shorthand names. These operations and `TryParseDeclaration` also accept registered `RmlPropertyId` and `RmlShorthandId` values. Shorthand reads, removals and copies by ID target only unresolved variable shorthand entries; expanded shorthands reside in the longhand map. Unknown IDs return null or false. The element `SetStyle` overloads accept both registered property IDs and shorthand IDs with RCSS text. `Set` copies an ordinary `RmlParsedProperty`. `CopyFrom` overwrites regardless of specificity, while `Import` and `Merge` overwrite only when the incoming specificity is at least equal. A positive import specificity replaces the incoming specificity. Nonpositive import values keep it. `Merge` adds a signed offset, and an offset that would overflow is rejected before modification.

Use `element.SetStyles(defaults)` to apply longhands, case-sensitive custom properties and pending variable shorthands as inline declarations. The element retains its own copies, including source and specificity metadata. Incoming entries replace matching inline entries and leave other entries in place. RmlUi resolves variable expressions using the receiving element's styles during normal updates. A dictionary with a shorthand placeholder missing its corresponding expression is rejected before the element changes.

Use `element.ReplaceInlineStyles(saved)` to restore all inline declarations from a dictionary captured with `element.GetStyle().CopyInlineDeclarations()`. It removes inline entries absent from the saved copy and leaves matching stylesheet rules in the cascade. An empty dictionary clears all inline declarations. Update the context to apply the layout and inherited variable changes.

Restoring language and direction values copied from `lang` and `dir` attributes makes them explicit inline styles. Removing those attributes afterward preserves the restored values. Validation errors leave all existing inline styles intact. A managed callback that throws while releasing a displaced resource can report its exception after the replacement takes effect.

When a custom property used by `font-size`, `line-height`, or the `font` shorthand changes, the next context update resolves font metrics before dependent relative lengths and vertical alignment. Both single-property and dictionary setters use the same style pass.

`TryGetParsedProperty(id, out var value)` copies a concrete longhand into an independently owned `RmlParsedProperty`, suitable for applying or animating without another parse. Unknown/absent IDs, variable expressions and unresolved shorthand placeholders return false. Dispose the returned property when finished.


`Snapshot` returns owned entries from all three native maps. `PropertyCount` counts only entries in the ordinary map, including shorthand placeholders. Dictionaries belong to one UI session and can be disposed independently. Snapshots can outlive that session.

`Format()` uses RmlUi's native property formatter. It lists ordinary entries in increasing property ID order, with names and semicolon separators by default. Pass `includeNames: false` for value-only output or choose a non-NUL ASCII `delimiter`. The final entry has no trailing delimiter. Use `Snapshot` to inspect named custom properties and pending shorthand declarations.

## Property IDs and definitions

The session maps names and built-in IDs with `GetPropertyId`, `GetPropertyName`, `GetShorthandId`, and `GetShorthandName`. `GetRegisteredProperties`, `GetRegisteredInheritedProperties`, and `GetRegisteredPropertiesForcingLayout` return snapshots of the registered property IDs. `GetShorthandUnderlyingProperties` returns the property IDs expanded by a shorthand. `GetShorthandDefinition("border")` preserves its four ordered nested shorthands and the native parser mode. Each item has either a `Property` or `Shorthand` ID, plus `IsOptional` and `Repeats` flags. Look up a definition by ID or name with `GetPropertyDefinition` to inspect its name, default value, inheritance, layout effect, and relative-unit target. An unknown definition returns null.

Use `TryParseProperty` when a parsed value should be reused as a typed native property. Dispose the returned `RmlParsedProperty` when finished. Its `Value` is a managed snapshot, while passing the parsed property to an element requires a live handle.

For a parsed transform, `TryGetTransform` copies the native primitives in order, preserving units such as percentages and `em`. The snapshot stays readable after disposing the parsed property. Use `GetComputedStyle().Transform` to inspect the element's updated style after applying layout.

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

`parsed.GetDefinitionValue()` asks the original property definition to format a live parsed value and returns `(Text, Converted)`. RmlUi 6.3 reports `false` for keywords even when it supplies the name. For example, a width of `auto` returns `("auto", false)` while `48px` returns `("48px", true)`. The method preserves this flag independently of parse success. Use `parsed.Value.Text` when you only need the cached text. Both strings remain readable after disposal.

`GetLocalStyleProperty` also accepts an ID. Parsed values work with `Animate` and `AddAnimationKey`. An explicit animation start must use the same property ID as the target. An element or animation keeps its own copy, so you can dispose the parsed value immediately after applying it. Parsing an invalid ID or value returns false and no parsed property.


## Registering custom properties and parsers

Register longhands and shorthands before loading a stylesheet or document that refers to them. Unlike CSS variables beginning with `--`, a registered property has a native definition, parsed default, inheritance flag and numeric unit semantics. Use built-in parsers such as `length`, `number`, `keyword` and `colour`, or supply a managed parser.

```csharp
ui.RegisterStyleParser("brush-size", (value, parameters) =>
    parameters.TryGetValue(value, out int size)
        ? RmlParserValue.FromNumber(size, RmlUnit.Px)
        : null);

RmlPropertyId radius = ui.RegisterStyleProperty("brush-radius", "small",
    "brush-size", "small=4,large=16", inherited: true);
RmlShorthandId brush = ui.RegisterStyleShorthand("brush",
    ["brush-radius"], RmlShorthandType.Replicate);

element.SetStyle("brush", "large");
context.Update();
Console.WriteLine(element.GetStyleProperty(radius)?.NumericValue.Number); // 16
```

To validate an editor input against a registered parser without creating a property, use `TryParseStyleValue("length", "24px", out var result)`. For a parser that needs arguments, pass a string-to-integer dictionary. The values go directly into the native parameter map, with no automatic numbering. The result is a standalone snapshot with no property definition or source. Declaration parsers handle shorthands and deferred variable references.

Use an ordered chain when the same property accepts multiple RCSS syntaxes. For example, try named sizes before lengths and percentages.

```csharp
RmlPropertyId width = ui.RegisterStylePropertyWithParsers("brush-width", "small",
    [new("brush-size", "small=4,large=16"), new("length_percent")]);

element.SetStyle("brush-width", "24px");
```

The first parser that accepts a value supplies its result. The same order applies to the default. `RmlStyleProperty.ParserIndex` identifies the selected parser by its zero-based index in the chain. Registration validates all parser names and parameters before allocating a property ID. A parameter value after `=` must be a whole signed decimal integer. Explicit and implicit values must stay below `int.MaxValue` because RmlUi increments the counter after every parameter.

Call `ui.AddStylePropertyParser(width, "keyword", "compact=1")` to append a fallback to a custom longhand registered through the current session. Its parsed default stays the same. Loaded stylesheets retain their parsed declarations, and appending a parser leaves the document's update state unchanged. Future stylesheet loads and inline edits use the extended chain. Existing variable declarations use it when RmlUi next resolves the variable.

RmlUi caches expanded variable shorthands. A context update alone keeps the existing expansion after a parser is appended. To refresh existing inline shorthands, copy and reapply the inline dictionary. This keeps the original expressions, sources and specificity.

```csharp
using var inlineDeclarations = element.GetStyle().CopyInlineDeclarations();
element.SetStyles(inlineDeclarations);
context.Update();
```

For stylesheet rules, reload a file-backed document's styles, or parse and attach a fresh container from the retained in-memory RCSS. Supply the original source URL and starting line to preserve source metadata.

Call `ui.SetStylePropertyRelativeTarget(width, RmlRelativeTarget.LineHeight)` to change the reference for a custom longhand registered through the current session. `ResolvePropertyRelativeLength` uses the new target immediately. A fresh `GetPropertyDefinition` snapshot reports the new target, and previously captured snapshots and parsed values keep their original data.

- A parser receives the native parameter map as a read-only snapshot. For strings, keywords and RGBA8 colors use the corresponding `RmlParserValue` factory. Return null for an invalid input; do not throw across the native boundary or re-enter the session from a callback. Exceptions are reported at the managed call boundary.
- Property IDs and parser registrations are scoped to one RmlUi session, with finite native ID capacity. Duplicate property or shorthand names, unknown parsers, invalid defaults and invalid shorthand references are rejected before reserving an ID. The session owns parser delegates and native adapters until shutdown.
- Custom RCSS properties provide style data. Use `FallbackParsers` on an `RmlEffectProperty` or `RmlDecoratorProperty` for effect-local chains, with the constructor's parser tried first. Arbitrary effect specifications and opaque native property-value types remain open.

## Native computed styles

`GetStyleProperty` reports the cascaded declaration, including values such as `2em`. `GetComputedStyle()` captures actual native `ComputedValues`, including resolved font-size, line-height, margin, padding, color, opacity, flex and interaction values. Update the context before taking a snapshot. Snapshots are immutable copies; percentages can still be unresolved and `auto` remains distinct from pixels.

```csharp
context.Update();
RmlComputedStyle style = document["panel"].GetComputedStyle();
float width = style.Width.Resolve(availableWidth, defaultValue: 0);
float fontPixels = style.FontSize;
RmlColor color = style.Color;
RmlComputedLength rowGap = style.GetLength("row-gap");
IReadOnlyList<RmlComputedAnimation> animations = style.Animations;
RmlComputedTransitionList transitions = style.Transitions;
IReadOnlyList<RmlComputedTransformPrimitive> transform = style.Transform;
```

`Properties` contains named native values and computed flags prefixed with `@`. Typed convenience getters cover lengths, numbers, keywords, strings and colors. Some native keyword values are enum codes. Use the corresponding enum with `GetKeyword<T>()` or inspect the formatted `Text`. Native maximum lengths may use `float.MaxValue` for `none`. `RmlComputedLength.Resolve` mirrors native percentage resolution with a definite nonnegative base and returns a fallback for `auto` or indefinite percentages. Use the element's box API for actual rendered sizes.

`Animations` contains the keyframe declarations, including iteration count, delay, pause and alternate flags, and tween. `Transitions.Mode` distinguishes `none`, `all` and a list of properties, and `Transitions.Entries` reports timing, tween and reverse adjustment factors. Tween snapshots preserve the native name and carry an equivalent `RmlTween` for built-in easing. These lists describe computed declarations. Active animation queue state stays with the engine.

`Transform` captures the element's local transform primitives in native order. Layout-dependent translations and perspective retain their numeric units, and absolute angles use radians. If native interpolation decomposes a matrix, the primitive exposes the perspective, quaternion, translation, scale and skew components. The snapshot can outlive the element or the session. For the cascaded RCSS text and its source metadata, use `GetStyleProperty`.

Use `RmlTransformBuilder.AddMatrix(matrix)` to append a `System.Numerics.Matrix4x4` as one `matrix3d` primitive. Pass the same row-vector layout used by `RmlMatrix` and the managed renderer. The builder copies the coefficients in RCSS order, including translation and perspective.
