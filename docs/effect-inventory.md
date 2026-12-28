# RmlUi 6.3 effect, property and sprite inventory

This inventory compares the pinned public headers with managed rendering callbacks, effect specification views, property snapshots and stylesheet inspection. Available means a corresponding managed operation exists. Partial means an overload, signature, ownership or behavior differs. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete behavioral parity.

Each section covers public declarations in its own header, including multiple classes and public structs where relevant. Constructors, destructors, operators, protected hooks and private members are outside the declaration-name check. Read overloads and public fields alongside the tables. The checker is line-based rather than a C++ parser or a managed parity test. See [style inventory](style-inventory.md) for the global stylesheet specification and [stylesheet inventory](stylesheet-inventory.md) for compiled sheets.

## Decorator.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Decorator.h). Native `Decorator`, `DecoratorInstancer` and `DecoratorInstancerInterface` are distinct extension interfaces.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GenerateElementData`, `ReleaseElementData`, `RenderElement` | Partial through `IRmlCustomDecorator.GenerateGeometry`: retained native geometry is generated for each paint box, rendered by RmlUi and released automatically. Arbitrary per-element data handles remain native. |
| `InstanceDecorator` | Available through `RmlUi.RegisterDecoratorInstancer` and `RegisterDecoratorInstancerWithResources`, with a local RCSS schema and immutable named property snapshots. |
| `GetSprite` | Partial through `RmlDecoratorInstantiationContext.GetSprite`, which finds the sprite in the active stylesheet and returns copied metadata and an atlas texture. `RmlStyleSheet.GetSprite` separately inspects metadata without loading the atlas. |
| `GetTexture` | Partial through `RmlDecoratorInstantiationContext.GetTexture` and `RmlDecoratorGeometryContext.AddMeshWithTexture`. The lookup uses the decorator property's native declaration source. A resource reference belongs to the creating decorator instance and resolves on the renderer that paints each element. |
| `GetRenderManager` | Partial through `RmlDecoratorInstantiationContext.GetRenderManager`. The callback-scoped view identifies the instancing manager and queries dimensions of explicit texture sources in the same file cache as the context API. Geometry callbacks retain their renderer-specific texture size lookup when the decorator is reused on another manager. |

The native invalid decorator-data handle constant and protected decorator texture helpers are not independent managed extension APIs.

## Filter.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Filter.h). Native `Filter` and `FilterInstancer` are separate from the renderer's compiled filter callback.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `CompileFilter` | Partial through `IRmlCustomFilter.Compile`, which delegates to the native render manager with built-in `RmlFilterParameters` or a named dictionary created by `RmlCustomFilterPlan.FromParameters`. Opt-in managed renderers receive the named values through `IRmlFilterParameterRenderer`. Engine-owned variant objects stay in native RmlUi. |
| `ExtendInkOverflow`, `InstanceFilter` | Available through `RmlUi.RegisterFilterInstancer`, parsed named property snapshots and `IRmlCustomFilter.ExtendInkOverflow`. The native pipeline owns compiled handles and uses overflow only for ordinary filters. |

## FontEffect.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FontEffect.h), [font engine API](../src/RmlUiSharp/Fonts.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `HasUniqueTexture`, `GetGlyphMetrics`, `GenerateGlyphTexture` | Available through `IRmlCustomFontEffect` selection of shared or unique textures, native glyph metrics, read-only bitmap view and bounded writable RGBA8 glyph rows. Replacement font engines can inspect `RmlFontEffect.HasUniqueTexture` and invoke native glyph effects through `RmlMeshWriter`. |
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
spec.View.TryParseDeclaration("outline", "4px blue", out var declaration);
```

Independent specifications accept explicit numeric IDs using overloads with the ID first. Longhand IDs range from 1 to 127 and shorthand IDs range from 1 to 254. Each declaration kind automatically allocates the lowest free ID when omitted, even when explicit IDs leave gaps. An ID is stable for the session once registered. `SetRelativeTarget(id, target)` changes a local longhand's reference target and leaves existing snapshots unchanged.

| Upstream function names | Status and managed mapping |
| --- | --- |
| `RegisterProperty`, `RegisterShorthand` | Partial through `RmlPropertySpecification` on an independent specification. Supports ordered parser chains, property flags, relative targets, explicit local IDs and local shorthand members. Existing effect specifications remain read-only. |
| `GetProperty` | Available through global and local property definition snapshots by name or ID. Local definitions include the property flags, relative target, and parsed default. |
| `GetRegisteredProperties`, `GetRegisteredInheritedProperties`, `GetRegisteredPropertiesForcingLayout` | Available through the three registered property list methods on the global session and the local effect view. |
| `GetShorthand` | Available through global and local shorthand definitions by name or ID, with each direct item and its flags in declaration order. Use the local view's `GetShorthandUnderlyingProperties` to collect the distinct longhand IDs beneath nested shorthand items. Native local definitions contain IDs without reverse-name lookup. |
| `ParsePropertyDeclaration` | Available through `TryParseDeclaration` by name or local property ID. Its snapshot includes local properties, named custom properties, and pending variable shorthand declarations with local placeholders. `TryParsePropertyDeclaration` returns only the local longhand entries. For global declarations, the corresponding overload on `RmlPropertyDictionary` updates an existing dictionary. Effect-local output dictionaries remain open. |
| `ParseShorthandDeclaration` | Available by name through `TryParseDeclaration` or by local ID through `TryParseShorthand`. Both preserve the original expression and local longhand placeholders for a variable shorthand. `TryParseShorthandDeclaration` returns only the local longhand entries. For global declarations, the corresponding overload on `RmlPropertyDictionary` updates an existing dictionary. Effect-local output dictionaries remain open. |
| `SetPropertyDefaults` | Partial. `RmlPropertyDictionary.SetPropertyDefaults` fills missing global longhands using the current session's registered definitions. Effect-local defaults are available as snapshots through `RmlEffectSpecification.GetDefaultValues`. |
| `PropertiesToString` | Available for global declarations through `RmlPropertyDictionary.Format`, with optional names and a non-NUL ASCII delimiter. The pinned formatter uses the ordinary property map and orders it by property ID. Arbitrary effect-local dictionaries remain open. |

## PropertyDictionary.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertyDictionary.h) and [session-owned dictionaries](styles.md#work-with-a-native-property-dictionary).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `SetProperty`, `RemoveProperty`, `GetProperty` | Available through `RmlPropertyDictionary.Set`, `Remove`, `Get`, and `CopyFrom`. `Set` retains an independent copy of the parsed ordinary property. `TryGetParsedProperty` returns an independent native copy of a concrete longhand for reuse in styles or animations. `TryParseDeclaration`, `Get`, `Remove` and `CopyFrom` also accept the registered `RmlPropertyId`. |
| `SetCustomProperty`, `RemoveCustomProperty`, `GetCustomProperty` | Available by name through `TryParseDeclaration`, `CopyFrom`, `Remove`, and `Get`. Native values remain session-owned and reads return snapshots. |
| `SetVarShorthand`, `RemoveVarShorthand`, `GetVarShorthand` | Available by shorthand name or `RmlShorthandId` through `TryParseDeclaration`, `CopyFrom`, `Remove`, and `Get`. Copies preserve unresolved expressions without reparsing. |
| `Empty`, `GetNumProperties`, `GetProperties`, `GetCustomProperties`, `GetVarShorthands` | Available through `IsEmpty`, `PropertyCount`, and `Snapshot`. Snapshots include all three categories and do not expose mutable native maps. |
| `Import`, `Merge`, `Clear`, `SetSourceOfAllProperties` | Available through `Import`, `Merge`, `Clear`, and `SetSource`. Preserve pinned specificity comparison and equal-specificity replacement, with validation for offsets that would overflow. |

## Spritesheet.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Spritesheet.h) and [stylesheet snapshots](../src/RmlUiSharp/RmlStyleSheet.cs).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetSprite` | Available through `RmlSpriteSheetList.GetSprite` for declarations, `RmlStyleSheet.GetSprite` for compiled metadata, and `RmlDecoratorInstantiationContext.GetSprite` for an active decorator's metadata and renderer-managed atlas. |
| `AddSpriteSheet`, `Merge`, `Reserve`, `NumSpriteSheets`, `NumSprites` | Available for managed authoring through `RmlSpriteSheetList.AddSpriteSheet`, `Merge`, `Reserve`, `SpriteSheetCount` and `SpriteCount`. Later definitions take precedence for duplicate names. |

Native `Sprite` carries a rectangle and a pointer to its `Spritesheet`. Native `Spritesheet` carries its name, definition line, display scale and texture source. `RmlSprite` snapshots the rectangle, sheet name, image and definition sources, definition line, and display scale without exposing those pointers or a mutable native spritesheet object.

`RmlSpriteSheetList.BuildStyleSheet(ui)` parses one typed RCSS declaration per source and line, then appends the resulting rules into a fresh uncompiled container. Apps install or combine that container through the ordinary stylesheet APIs. Renderer cache ownership and relative atlas resolution remain in the native stylesheet and render manager. The managed authoring API supports nonempty declarations with simple ASCII names, RCSS-representable image sources, and the pinned RCSS resolution range. Direct mutation and counts of an existing stylesheet's private native list remain gaps.
