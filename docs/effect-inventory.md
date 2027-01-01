# RmlUi 6.3 effect, property and sprite inventory

This inventory compares the pinned public headers with managed rendering callbacks, effect specification views, property snapshots and stylesheet inspection. Available means a corresponding managed operation exists. Partial means an overload, signature, ownership or behavior differs. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete behavioral parity.

Each section covers public declarations in its own header, including multiple classes and public structs where relevant. Constructors, destructors, operators, protected hooks and private members are outside the declaration-name check. Read overloads and public fields alongside the tables. The checker is line-based rather than a C++ parser or a managed parity test. See [style inventory](style-inventory.md) for the global stylesheet specification and [stylesheet inventory](stylesheet-inventory.md) for compiled sheets.

## Decorator.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Decorator.h). Native `Decorator`, `DecoratorInstancer` and `DecoratorInstancerInterface` are distinct extension interfaces.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GenerateElementData`, `ReleaseElementData`, `RenderElement` | Partial through `IRmlCustomDecorator.GenerateGeometry`: retained native geometry is generated for each paint box, rendered by RmlUi and released automatically. `WithRenderCallback` opts into per-frame scoped drawing of those same retained meshes. The callback can change the transform, narrow the scissor, or draw one retained mesh with a borrowed same-manager file or callback texture via `DrawRetainedMeshWithFileTexture` or `DrawRetainedMeshWithTexture`. `SetElementData` attaches a managed object to one native paint box and optionally runs a release callback when that data is retired. The frame callback reads that object through `ElementData`. The native decorator restores drawing state and retains ownership of its per-element data. |
| `InstanceDecorator` | Available through `RmlUi.RegisterDecoratorInstancer` and `RegisterDecoratorInstancerWithResources`, with a local RCSS schema and immutable named property snapshots. |
| `GetSprite` | Partial through `RmlDecoratorInstantiationContext.GetSprite`, which finds the sprite in the active stylesheet and returns copied metadata and an atlas texture. `RmlStyleSheet.GetSprite` separately inspects metadata without loading the atlas. |
| `GetTexture` | Partial through `RmlDecoratorInstantiationContext.GetTexture` and `RmlDecoratorGeometryContext.AddMeshWithTexture`. The lookup uses the decorator property's native declaration source. A resource reference belongs to the creating decorator instance and resolves on the renderer that paints each element. |
| `GetRenderManager` | Partial through `RmlDecoratorInstantiationContext.GetRenderManager`. The callback-scoped view identifies the instancing manager and queries dimensions of explicit texture sources in the same file cache as the context API. Geometry callbacks retain their renderer-specific texture size lookup when the decorator is reused on another manager. |

The native invalid decorator-data handle constant and protected decorator texture helpers are not independent managed extension APIs.

## Filter.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Filter.h). Native `Filter` and `FilterInstancer` are separate from the renderer's compiled filter callback.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `CompileFilter` | Partial through `IRmlCustomFilter.Compile`, which delegates to the native render manager with built-in `RmlFilterParameters` or a named dictionary created by `RmlCustomFilterPlan.FromParameters`. Opt-in managed renderers receive the named values through `IRmlFilterParameterRenderer`. `RmlFilterContext.ResolveNumericValue` resolves typed RCSS values with the active element's metrics and a caller-supplied base for numbers and percentages. Engine-owned variant objects stay in native RmlUi. |
| `ExtendInkOverflow`, `InstanceFilter` | Available through `RmlUi.RegisterFilterInstancer`, `ReplaceFilterInstancer`, parsed named property snapshots and `IRmlCustomFilter.ExtendInkOverflow`. Replacing a factory keeps its RCSS schema and active instances. The native pipeline owns compiled handles and uses overflow only for ordinary filters. |

## FontEffect.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FontEffect.h), [font engine API](../src/RmlUiSharp/Fonts.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `HasUniqueTexture`, `GetGlyphMetrics`, `GenerateGlyphTexture` | Available through `IRmlCustomFontEffect` selection of shared or unique textures, native glyph metrics, read-only bitmap view and bounded writable RGBA8 glyph rows. Replacement font engines can inspect `RmlFontEffect.HasUniqueTexture` and invoke native glyph effects through `RmlMeshWriter` with packed glyph buffers or strided atlas rectangles. |
| `GetColour`, `GetLayer`, `GetFingerprint` | Partial through the `Color`, `Layer`, and `Fingerprint` values in `RmlFontEffect` summaries passed to `IRmlFontEngine.PrepareEffects`; custom effects also configure their color and layer at creation. |
| `SetColour`, `SetLayer`, `SetFingerprint` | Partial: custom managed effects set color and layer at construction; the native RCSS parser calculates the fingerprint. Direct mutation of a cached native effect is not exposed. |

`RmlEffectLayer` represents the native front and back layers. The protected alpha-to-color helper and native effect ownership are not exposed.

## FontEffectInstancer.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FontEffectInstancer.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `InstanceFontEffect` | Available through `RmlUi.RegisterFontEffectInstancer` with parsed property snapshots and native instance ownership. |
| `GetPropertySpecification` | Partial through `RmlUi.GetFontEffectSpecification`, returning a session-guarded `RmlEffectSpecification` view for a named registered effect. Local property IDs and snapshots replace direct native specification access. |

Custom font effect registration accepts ordered properties with a parser chain for each property. Native fingerprints use the parsed property values.

## EffectSpecification.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/EffectSpecification.h) and [RmlEffectSpecification](../src/RmlUiSharp/RmlEffectSpecification.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetPropertySpecification` | Partial through `RmlUi.GetDecoratorSpecification` and `GetFilterSpecification`. The read-only managed view supports local property IDs, defaults and declaration parsing; it does not expose a native `PropertySpecification` object. |

Custom decorator, filter and font-effect registration supports local properties with ordered parser chains and a fall-through or replicate shorthand. The first parser that accepts a value determines its parser index and typed value for both the default and declarations. Supply the first parser in the existing property constructor and use `FallbackParsers` for additional registered parsers and their arguments. Registration validates the complete schema before publishing the native instancer.

## PropertySpecification.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertySpecification.h). The global stylesheet specification, effect specifications and independent specifications each have their own numeric IDs.

`RmlUi.CreatePropertySpecification(name)` creates a session-owned RCSS specification with its own definitions. Register properties and shorthands through `RmlPropertySpecification` and use its read-only `View` for lookups and declaration parsing. The parser names in each property chain refer to the session's registered parsers, including custom managed parsers.

```csharp
var spec = ui.CreatePropertySpecification("outline-options")
    .RegisterProperty("extent", "2px", "length")
    .RegisterProperty("tone", "white", "color")
    .RegisterShorthand("outline", ["extent", "tone"], RmlShorthandType.FallThrough);
using var declarations = spec.View.CreatePropertyDictionary();
declarations.TryParseDeclaration("outline", "4px blue");
declarations.SetPropertyDefaults();
var snapshot = declarations.Snapshot();
```

Independent specifications accept explicit numeric IDs using overloads with the ID first. Longhand IDs range from 1 to 127 and shorthand IDs range from 1 to 254. Each declaration kind automatically allocates the lowest free ID when omitted, even when explicit IDs leave gaps. An ID is stable for the session once registered. `SetRelativeTarget(id, target)` changes a local longhand's reference target and leaves existing snapshots unchanged. Call `AddParser(id, "keyword", "compact=1,wide=2")` to append a fallback parser to an existing local longhand. Native RmlUi tries the existing parsers first. The default must already be parsed and is preserved.

Use `view.TryParseValue(id, value, out var property, out var converted)` to send raw input directly to a local longhand's parser chain. This lets a parser read text such as `var(--extent)` literally. `TryParseDeclaration` recognizes that text as an RCSS variable expression. On a successful direct parse, `property.Text` contains the text written by the definition's native conversion and `converted` holds its Boolean result. For example, a parsed keyword can have text even when `converted` is false.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `RegisterProperty`, `RegisterShorthand` | Partial through `RmlPropertySpecification` on an independent specification. Supports ordered parser chains, property flags, relative targets, explicit local IDs and local shorthand members. Existing effect specifications remain read-only. |
| `GetProperty` | Available through global and local property definition snapshots by name or ID. Local definitions include the property flags, relative target, and parsed default. |
| `GetRegisteredProperties`, `GetRegisteredInheritedProperties`, `GetRegisteredPropertiesForcingLayout` | Available through the three registered property list methods on the global session and the local effect view. |
| `GetShorthand` | Available through global and local shorthand definitions by name or ID, with each direct item and its flags in declaration order. Use the local view's `GetShorthandUnderlyingProperties` to collect the distinct longhand IDs beneath nested shorthand items. Native local definitions contain IDs without reverse-name lookup. |
| `ParsePropertyDeclaration` | `RmlUi.TryParsePropertyDeclaration` snapshots a named global declaration or a global longhand by ID. `RmlEffectSpecification.TryParseDeclaration` snapshots a single local declaration. `RmlLocalPropertyDictionary.TryParseDeclaration` stores repeated declarations by name or local longhand ID. An unsuccessful parse leaves existing entries intact. |
| `ParseShorthandDeclaration` | `RmlUi.TryParseShorthandDeclaration` snapshots a global shorthand by ID. Use `TryParseDeclaration` by name or `TryParseShorthand` by local ID in a local specification. `RmlLocalPropertyDictionary.Snapshot` includes pending variable expressions by shorthand ID and their placeholders by longhand ID. |
| `SetPropertyDefaults` | Both `RmlPropertyDictionary` and `RmlLocalPropertyDictionary` fill missing longhands from their current specifications. `RmlEffectSpecification.GetDefaultValues` snapshots local defaults directly. |
| `PropertiesToString` | `Format` on either dictionary uses the native longhand map and orders it by property ID, with optional property names and a non-NUL ASCII delimiter. |

## PropertyDictionary.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertyDictionary.h) and [session-owned dictionaries](styles.md#work-with-a-native-property-dictionary).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `SetProperty`, `RemoveProperty`, `GetProperty` | Available through `RmlPropertyDictionary.Set`, `Remove`, `Get`, and `CopyFrom`. `Set` retains an independent copy of the parsed ordinary property. `TryGetParsedProperty` returns an independent native copy of a concrete longhand for reuse in styles or animations. `TryParseDeclaration`, `Get`, `Remove` and `CopyFrom` also accept the registered `RmlPropertyId`. Local dictionaries support single-entry `Get`, `Remove` and `CopyFrom` by name or local longhand ID. |
| `SetCustomProperty`, `RemoveCustomProperty`, `GetCustomProperty` | Available in both dictionary types by case-sensitive name through `TryParseDeclaration`, `CopyFrom`, `Remove`, and `Get`. Reads return owned snapshots. |
| `SetVarShorthand`, `RemoveVarShorthand`, `GetVarShorthand` | Available in both dictionary types by name. Global dictionaries also accept `RmlShorthandId`. Local dictionaries use `GetVariableShorthand`, `RemoveVariableShorthand` and `CopyVariableShorthandFrom` for their shorthand IDs. Copying or removing a pending shorthand operates on its expression. Its longhand placeholders are separate entries. |
| `Empty`, `GetNumProperties`, `GetProperties`, `GetCustomProperties`, `GetVarShorthands` | Available through `IsEmpty`, `PropertyCount`, and `Snapshot`. Snapshots include all three categories and do not expose mutable native maps. |
| `Import`, `Merge`, `Clear`, `SetSourceOfAllProperties` | Available through `Import`, `Merge`, `Clear`, and `SetSource` in both dictionary types. Local composition requires the same native specification, including when two effect names share it. Equal incoming specificity wins, and an overflowing merge offset leaves the target unchanged. |

## Spritesheet.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Spritesheet.h) and [stylesheet snapshots](../src/RmlUiSharp/RmlStyleSheet.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetSprite` | Available through `RmlSpriteSheetList.GetSprite` for declarations, `RmlStyleSheet.GetSprite` for compiled metadata, and `RmlDecoratorInstantiationContext.GetSprite` for an active decorator's metadata and renderer-managed atlas. |
| `AddSpriteSheet`, `Merge`, `Reserve`, `NumSpriteSheets`, `NumSprites` | Available for managed authoring through `RmlSpriteSheetList.AddSpriteSheet`, `Merge`, `Reserve`, `SpriteSheetCount` and `SpriteCount`. Later definitions take precedence for duplicate names. |

Native `Sprite` carries a rectangle and a pointer to its `Spritesheet`. Native `Spritesheet` carries its name, definition line, display scale and texture source. `RmlSprite` snapshots the rectangle, sheet name, image and definition sources, definition line, and display scale without exposing those pointers or a mutable native spritesheet object.

`RmlSpriteSheetList.GetSpriteSheet(index)` returns an owned snapshot of one authored declaration, including sprite definitions hidden by later declarations. Use `ReplaceSpriteSheet` to edit the declaration at the same position, `RemoveSpriteSheetAt` to bring earlier definitions into scope, or `AddSpriteSheet` to copy a declaration into another list.

```csharp
var declaration = sprites.GetSpriteSheet(1);
sprites.ReplaceSpriteSheet(1, declaration with { ImageSource = "icons-dark.tga" });
using var spriteRules = sprites.BuildStyleSheet(ui);
```

`BuildStyleSheet` parses one typed RCSS declaration per source and line, then appends the resulting rules into a fresh uncompiled container. Apps install or combine that container through the ordinary stylesheet APIs. Renderer cache ownership and relative atlas resolution remain in the native stylesheet and render manager. The managed authoring API supports nonempty declarations with simple ASCII names, RCSS-representable image sources, and the pinned RCSS resolution range. A compiled native stylesheet exposes sprite lookup by name. Its private list only retains the winning sprite definition per name, so direct enumeration or reconstruction of original declarations remains unavailable.
