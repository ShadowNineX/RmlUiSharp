# Loading and inspecting stylesheets

Load an RCSS container from a path, `FileInfo`, stream, string, or UTF-8 bytes. Stream and memory overloads accept an optional source URL and `beginLineNumber`, which defaults to 1 and is used in source metadata. A supplied stream is borrowed, read from its current position, and left open. RmlUi rejects an empty stylesheet. A missing file or an empty source raises `RmlException`.

```csharp
using var baseSheet = ui.LoadStyleSheetFromMemory(
    "#box { display:block; width:20px; height:10px; }", "ui/base.rcss", 1);
using var overrideSheet = ui.LoadStyleSheetFromMemory("#box { width:45px; }");
using var combined = baseSheet.Combine(overrideSheet);

document.SetStyleSheetContainer(combined);
context.Update();
Console.WriteLine(document["box"].Bounds.Width); // 45
```

`Combine` creates an owned container and leaves its inputs intact, including when an input has already been compiled. `Merge` changes its receiver and requires that receiver to be uncompiled. Later rules take precedence where selectors have equal specificity. `SetStyleSheetContainer` copies the container into the document, so disposing or changing the original does not change the document's copy. `GetStyleSheetContainer` returns a separately owned copy, or null when the document has none. Dispose each owned container when finished.

## Compile and inspect

Containers compile against a context so media queries can use its current dimensions. Before compilation, `GetCompiledStyleSheet` returns null. `UpdateCompiledStyleSheet(context)` reports whether compilation changed the result. A document's copied container is compiled for that document's context during updates, so separate contexts can select different media rules.

```csharp
combined.UpdateCompiledStyleSheet(context);
RmlStyleSheet? sheet = combined.GetCompiledStyleSheet();
if (sheet is not null)
{
    RmlKeyframes? fade = sheet.GetKeyframes("fade");
    RmlNamedDecorator? shine = sheet.GetNamedDecorator("shine");
    RmlSprite? pilot = sheet.GetSprite("pilot");

    foreach (RmlStyleProperty property in sheet.GetElementProperties(document["box"]))
        Console.WriteLine($"{property.Name}: {property.Text}");
}
```

`GetElementProperties` evaluates the sheet's selectors against the supplied element and its hierarchy, returning matching property snapshots. Keyframe, decorator, sprite and property results are snapshots too. `document.GetStyleSheet()` and `element.GetStyleSheet()` provide nullable live read-only views of the applicable compiled sheet. A detached element may have no sheet. Views are guarded by their owner and session lifetime. A borrowed view follows recompilation and replacement. Previously returned snapshots remain independent.

## Combine compiled sheets

Compiled sheets can also be combined independently of their containers. `Combine` returns an owned disposable `RmlCompiledStyleSheet`. Both `Combine` and `Merge` rebuild the selector index automatically. `BuildNodeIndex` is also available for an explicit rebuild.

```csharp
baseSheet.UpdateCompiledStyleSheet(context);
overrideSheet.UpdateCompiledStyleSheet(context);
var firstView = baseSheet.GetCompiledStyleSheet()!;
var secondView = overrideSheet.GetCompiledStyleSheet()!;
using var merged = firstView.Combine(secondView);
var matching = merged.GetElementProperties(document["box"]);
```

An owned compiled sheet remains independent of its input containers. Dispose it when finished. Operations on disposed containers, compiled sheets, documents, or views whose owner is disposed are rejected. Keep stylesheet operations on the owning UI thread.

`ui.ClearStyleSheetCache()` forces cached stylesheet files to be reloaded on subsequent loads. `ui.ClearTemplateCache()` clears the template cache. Existing owned containers and document copies retain their own contents.

## Inspecting effect properties

Decorators, filters and font effects each use their own property IDs. Resolve a property in the appropriate specification before indexing a snapshot. The effect value's `Name` is empty because a local ID has no global RCSS name.

```csharp
if (sheet?.GetNamedDecorator("shine") is { } shine &&
    ui.GetDecoratorSpecification(shine.Type)?.GetPropertyId("start-color") is byte start &&
    shine.Properties.TryGetValue(start, out var color))
{
    Console.WriteLine(color.Text);
}

var shadow = ui.GetFontEffectSpecification("shadow")!;
if (shadow.TryParsePropertyDeclaration("offset", "3px 5px", out var offsets))
    Console.WriteLine(offsets[shadow.GetPropertyId("offset-y")!.Value].NumericValue.Number); // 5
```

Use `ui.GetFilterSpecification("brightness")?.GetDefaultValue("value")` for one default or `GetDefaultValues()` to inspect all defaults. Missing specifications and unknown longhand names return null.

## Building a subtree

`InstanceElement` uses the proposed parent, instancer name, tag and initial attributes at creation time. The returned element stays detached until inserted. Use `ReleaseDetached()` if you decide to discard it.

```csharp
var parent = document["box"];
var input = parent.InstanceElement("input", "pilot", new Dictionary<string, object?>
{
    ["id"] = "name", ["type"] = "text", ["value"] = "Miles"
});
parent.AppendChild(input);
parent.InstanceElementText("<p>Flight log</p>");
using var snippet = File.OpenRead("ui/details.rml");
parent.InstanceElementStream(snippet);
```

Both factory parsing methods append children. The text method runs RmlUi translation and can interpret markup and data expressions. For literal text, use `parent.AppendChild(document.CreateTextNode(text))`. The stream method uses RmlUi's XML parser, so the stream can contain a wrapper such as `<body><p>Ready</p></body>`. Check the logging callback for diagnostics even when the native parser returns true.

Use `ui.IsStructuralDataView("for")` to check a view type. `ui.GetStructuralDataViewAttributeNames()` returns the registered attribute names with their prefix, including `data-for`.

## Custom elements

Register a managed factory before loading documents with the custom tag. Each native element receives its own managed behavior. Native RmlUi continues to own the element and call its registered instancer for deletion; there are no raw native pointers in managed behavior callbacks.

```csharp
ui.RegisterElementInstancer("my-gauge", args =>
{
    Console.WriteLine(args.Attributes.GetValueOrDefault("id"));
    return new Gauge();
});

sealed class Gauge : IRmlCustomElement
{
    public RmlIntrinsicDimensions? GetIntrinsicDimensions() =>
        new(new System.Numerics.Vector2(80, 20), 4);

    public void OnDefaultAction(RmlEvent value)
    {
        Console.WriteLine(value.Type);
    }
}
```

The tag can be used in markup, such as `<my-gauge id="speed"/>`, or created detached using `InstanceElement` or `CreateElement`. Initial and changed attributes are immutable managed snapshots. Returning null from the factory rejects creation; callback exceptions are reported by the calling managed operation. Lifecycle hooks observe update, layout, resize, render, density and stylesheet changes. Return null from the intrinsic-size callback to use ordinary layout. A replaced element can supply finite dimensions or the native -1 unspecified sentinel. Use the `OnRender(RmlElementRenderContext)` overload to submit indexed triangles with `context.Draw(vertices, indices, textureSource)`. Coordinates are relative to the content box; native RmlUi applies its transform and clipping and resolves optional file textures against the document. The immediate-mode geometry is copied and released by the native render manager during each call. The parameterless `OnRender()` remains an observation hook.

Use `HasElementInstancer` to check explicit registration, rather than the wildcard fallback. Existing native registrations cannot be replaced. Registrations last for the session, and each instance receives one release notification upon destruction, including detached instances. Do not re-enter RmlUi during callbacks.
