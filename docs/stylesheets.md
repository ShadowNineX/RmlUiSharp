# Loading and inspecting stylesheets

Load an RCSS container from a path, `FileInfo`, stream, string, or UTF-8 bytes. Stream and memory overloads accept an optional source URL and `beginLineNumber`, which defaults to 1 and is used in source metadata and diagnostics. Native line numbers stay at `int.MaxValue` once they reach that limit, and parsing continues. A supplied stream is borrowed, read from its current position, and left open. RmlUi rejects an empty stylesheet. A missing file or an empty source raises `RmlException`.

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

`ClearStyleSheetContainer` removes the container from the document. The document's container and compiled stylesheet getters return null immediately. After the next context update, the document uses its inline declarations, inherited values and native defaults. Save an owned copy with `GetStyleSheetContainer` before clearing to reinstall its rules later.

## Reload a container

Use `Reload(stream)` or `ReloadFromMemory` with RCSS text or UTF-8 bytes to replace an owned container's rules. The load uses the same stream ownership, source URL and starting line conventions as the original load. If parsing fails or a load callback throws, the container keeps its previous rules and compilation. A successful reload returns the previous contents as an independently owned container. Dispose it on the session thread. Disposal can invoke release callbacks for those rules.

```csharp
using var previous = combined.ReloadFromMemory("#box { display:block; width:60px; height:10px; }");
combined.UpdateCompiledStyleSheet(context);
document.SetStyleSheetContainer(combined);
context.Update();
```

The replacement starts uncompiled. While it is uncompiled, `GetCompiledStyleSheet` returns null, and already obtained views of the container throw `RmlException` when queried. The same views follow the replacement after `UpdateCompiledStyleSheet`. Documents that previously copied the container keep their own rules until a container is installed again.

## Compile and inspect

Containers compile against a context so media queries can use its current dimensions. Before compilation, `GetCompiledStyleSheet` returns null. `UpdateCompiledStyleSheet(context)` reports whether compilation changed the result. A document's copied container is compiled for that document's context during updates, so separate contexts can select different media rules.

`GetMediaQueries()` on a container or document copies the parsed features and match results. Use the document method to inspect the currently installed rules, including the match results after a resize or theme change. An uncompiled container returns null for each query's active state. Snapshots can outlive the session and contain only blocks with parsed media features.

`GetMediaBlocks()` includes all parsed blocks in cascade order, including base rules. To inspect an individual block's contents, use its `Index` with `OpenMediaBlockStyleSheet`. This works before compilation and for inactive blocks. Dispose the returned read-only sheet on the session thread. The opened sheet remains available if you reload or dispose its source. Call `GetMediaBlocks()` again to resolve indices after a reload or replacement.

```csharp
var block = combined.GetMediaBlocks().Blocks.FirstOrDefault(b => b.Features.ContainsKey("min-width"));
if (block is not null)
{
    using var rules = combined.OpenMediaBlockStyleSheet(block.Index);
    foreach (var property in rules.GetElementProperties(document["box"]))
        Console.WriteLine($"{property.Name}: {property.Text}");
}
```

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

## Copy and apply matching declarations

Compile a candidate sheet against the context, then copy its matching rules into an owned property dictionary. This lets you try candidate styles on one element without installing the sheet on the document.

```csharp
using var candidate = ui.LoadStyleSheetFromMemory("""
    #box { --spacing: 8px; padding: var(--spacing); width: 72px; }
    """, "ui/preview.rcss");
candidate.UpdateCompiledStyleSheet(context);

if (candidate.GetCompiledStyleSheet() is { } preview && document.GetById("box") is { } box)
{
    using var declarations = preview.CopyElementDeclarations(box);
    box.SetStyles(declarations);
    context.Update();
}
```

The dictionary preserves source locations, custom properties, and pending variable shorthands. `SetStyles` applies the declarations as inline styles alongside existing ones. Use `ReplaceInlineStyles` when the dictionary should replace all inline declarations. Named resources resolve against the element's active stylesheet.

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

Use `parent.InstanceElementStreamWithCData(snippet, ["raw-note"])` to add character data tags for one append. A registered node handler can consume the raw contents as `RmlXmlDataKind.CData` and suppress ordinary processing.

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

Implement `IRmlDefaultActionPolicy` on a custom element to decide whether RmlUi runs its base action for an event. For example, return `false` from `ShouldRunBaseDefaultAction` for a `focus` event to skip the base changes to the `focus` and `focus-visible` pseudo-classes. Listeners still receive the event, and `OnDefaultAction` runs after the decision. The policy receives an owned event snapshot and must avoid re-entering RmlUi. If it throws, RmlUi runs the base action and the observer before the calling operation reports the exception.

Override `IRmlCustomElement.IsPointWithinElement` to match a nonrectangular hit shape. The callback receives the point in pixels from the main border box's top-left corner and the border-box size. RmlUi projects context hit-test points onto the element's plane, applies its pointer-event and clipping rules, and uses its ordinary box test when the override returns null.

Implement `IRmlCustomElement.GetBaseline()` to align an inline icon with neighboring text or controls. Return the pixel offset from the bottom margin edge, measured upwards. For example, return `4f` for a baseline four pixels above that edge. Return `null` to keep RmlUi's computed baseline. Use finite values and keep the result stable during layout. Reading `element.Layout.Baseline` also invokes the callback.

Use `HasElementInstancer` to check whether a tag has an explicit registration. Use `ReplaceElementInstancer(tag, factory)` to change the factory for a custom tag while its managed registration is active. New markup and programmatic creation use the replacement. Existing elements and direct clones of them use their original factory. Clone recreates descendants from markup using the current registrations. Cross-document import rejects a subtree if any of its managed elements has a factory that is no longer active. The session keeps earlier factories alive through shutdown, and each instance receives one release notification upon destruction, including detached instances. Do not re-enter RmlUi during callbacks.

## Custom decorators

Register before loading sheets that use the decorator. Native RmlUi parses the arguments against the given ordered local schema, then calls the factory with named immutable property snapshots. Set `FallbackParsers` to try additional registered parsers after a property's first parser rejects a value. Each decorator instance may serve several elements. Native RmlUi retains and releases the generated meshes. Callbacks run synchronously on the UI thread and must not re-enter RmlUi.

```csharp
ui.RegisterDecoratorInstancer("solid-quad", [new("tint", "red", "color")],
    properties => new SolidQuad((RmlColor)properties["tint"].Value!));

// RCSS: decorator: solid-quad(blue) content-box;
sealed class SolidQuad(RmlColor color) : IRmlCustomDecorator
{
    public void GenerateGeometry(RmlDecoratorGeometryContext context)
    {
        // Premultiply the supplied color and include computed element opacity.
        var alpha = color.Alpha / 255f * context.Opacity;
        var tint = new RmlColor((byte)MathF.Round(color.Red * alpha),
            (byte)MathF.Round(color.Green * alpha), (byte)MathF.Round(color.Blue * alpha),
            (byte)MathF.Round(255 * alpha));
        context.AddMesh([new(new(0, 0), tint), new(new(context.Size.X, 0), tint),
            new(context.Size, tint), new(new(0, context.Size.Y), tint)], [0, 1, 2, 0, 2, 3]);
    }
}
```

Paint-box coordinates are translated through native RmlUi's border offset, transforms and clipping. Rounded corners must be represented by the submitted mesh. The optional filename passed to `AddMesh` is resolved relative to the document. Override `OnRelease` for managed resources associated with the decorator instance.

Use `RegisterDecoratorInstancerWithResources` to look up resources in the active stylesheet. Call `GetTexture` on the factory's context to resolve a filename relative to the decorator property's declaration. Call `GetSprite` to read sprite metadata and load its atlas relative to the `@spritesheet` declaration. Both methods return null if the requested resource is unavailable. Retain the returned texture in the decorator and submit it with `AddMeshWithTexture`. RmlUi loads the resource on the renderer drawing the element. For sprites, divide `Sprite.Rectangle` coordinates by the atlas dimensions from `GetTextureSize` on the geometry context to build the mesh UVs. The resource reference belongs to the decorator instance that looked it up. The native render manager and arbitrary element data handles remain internal.

Use `GetSpriteMetadata` to read an existing sprite's rectangle, display scale, and source from the factory callback without loading the atlas. The copied metadata remains available after the callback, including when a later atlas lookup fails.

Use `ReplaceDecoratorInstancer` to change the factory for a registered managed decorator. `ReplaceDecoratorInstancerWithResources` preserves resource access for a decorator originally registered with that capability. Replacement keeps the existing RCSS property definitions, parsers and shorthand. Existing instances keep their behavior, including generated paint-box data, until RmlUi releases them. A compiled stylesheet reuses its cached instances for the same declaration and source. Load a fresh stylesheet to instantiate those declarations with the replacement. For linked stylesheets, `ClearStyleSheetCache()` makes later loads parse a fresh copy. A file-backed document can use `ReloadStyles()` to refresh its sheet.

## Custom filters

Register a native RCSS filter schema before loading documents using it. The factory receives immutable named snapshots of parsed property values. Return a renderer request using a supported filter name and resolved parameters; native RmlUi compiles and releases the renderer handle. `RmlFilterContext` is borrowed for the synchronous callback and resolves CSS lengths using the element's actual metrics. Return null to decline compilation.

```csharp
ui.RegisterFilterInstancer("soft-blur", [new("radius", "2px", "length")],
    properties => new SoftBlur(properties["radius"].NumericValue));

// RCSS: filter: soft-blur(0.5em);
sealed class SoftBlur(RmlNumericValue radius) : IRmlCustomFilter
{
    public RmlCustomFilterPlan Compile(RmlFilterContext context) =>
        new("blur", new(1, context.ResolveLength(radius), default, default));

    public RmlFilterInsets ExtendInkOverflow(RmlFilterContext context)
    {
        float extent = 3 * Math.Max(context.ResolveLength(radius), 1);
        return new(extent, extent, extent, extent);
    }
}
```

The native render manager applies the filter and extends clipping for ordinary filters. Backdrop filters bypass the overflow callback. Geometry stays in the renderer. Use `RmlFilterParameters` for the standard amount, sigma, straight-alpha color and offset values. Override `OnRelease` for managed resources. Like other native callbacks, do not re-enter RmlUi.

Use `ReplaceFilterInstancer` to change the factory for a registered managed filter. The original property definitions, parsers and shorthand still apply. Active ordinary and backdrop filters keep their current instances and compiled resources until RmlUi retires them. A new effect can use the replacement even when its declaration comes from a stylesheet loaded before the change.

For renderer-specific parameters, return `RmlCustomFilterPlan.FromParameters` from `Compile`.

```csharp
return RmlCustomFilterPlan.FromParameters("custom-kernel", new Dictionary<string, object?>
{
    ["sample-radius"] = context.ResolveLength(radius),
    ["passes"] = 2,
    ["preserve-alpha"] = true
});
```

Implement `IRmlFilterParameterRenderer.CompileFilterWithParameters` to receive a read-only dictionary of native values for both built-in and custom filters. Named plans accept booleans, integer and floating-point scalars, strings, vectors, colors, `RmlColorStopList`, `RmlBoxShadowList`, and null. The renderer can retain the snapshot. It also receives the standard parameter projection, which `IRmlRenderer.CompileFilter` continues to use for renderers with the original contract.

## Custom font effects

`RegisterFontEffectInstancer` creates effects when RmlUi parses anonymous `font-effect` declarations. The default FreeType font engine uses the managed metrics and texture hooks. Color and layer are captured at creation. Shared textures support offsets without generating new glyph bitmaps.

`ReplaceFontEffectInstancer` changes the factory for future parses and keeps the original property definitions, parsers and shorthand. Existing declarations retain their effects and glyph atlases. Reparse or reload a stylesheet to use the replacement. Each replacement changes the native fingerprint even for identical RCSS. Within one factory generation, equivalent property values must produce equivalent effects because FreeType can reuse the same atlas.

```csharp
ui.RegisterFontEffectInstancer("offset-text", [new("offset", "2px", "length"), new("tint", "red", "color")],
    properties => new OffsetText((int)properties["offset"].NumericValue.Number, (RmlColor)properties["tint"].Value!));

// RCSS: font-effect: offset-text(2px blue);
sealed class OffsetText(int offset, RmlColor tint) : IRmlCustomFontEffect
{
    public RmlColor Color => tint;
    public RmlGlyphEffectMetrics? GetGlyphMetrics(RmlGlyphBitmap glyph, RmlGlyphEffectMetrics original) =>
        glyph.Format == RmlGlyphBitmapFormat.A8 ? original with { OriginX = original.OriginX + offset } : null;
}
```

Set `HasUniqueTexture` to true to generate a new glyph atlas. Adjust dimensions and origin in `GetGlyphMetrics`, then use `GenerateGlyphTexture` to write premultiplied RGBA8 pixels with `texture.GetRow(y)`. Rows exclude adjacent glyphs and padding. Source bitmap data is read-only and both views are borrowed only during callbacks. The original bitmap may be absent. Generated metrics are bounded to 4096 pixels per side. The native engine controls texture packing, cache and lifetime; custom font engines receive the effect descriptions instead of the default glyph-generation hooks.
