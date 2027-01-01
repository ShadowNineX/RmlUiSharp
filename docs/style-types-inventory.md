# RmlUi 6.3 style, typography and interaction types inventory

This compares the pinned public headers with the managed surface. Available means a corresponding managed operation or value exists. Partial means signatures, ownership or behavior differ. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete parity. See also the [style API inventory](style-inventory.md), [factory inventory](factory-inventory.md) and [host interface inventory](interface-inventory.md).

Run `dotnet run --file tools/inventory.cs` from the repository root to check declaration names across inventory pages. If offline NuGet audit fails, add `-p:NuGetAudit=false`. The checker reads individual lines and is not a C++ parser or a managed parity test. Constructors, operators, free functions, `.inl` definitions, templates, enums, fields, overloads, multiline declarations and inherited members require manual review.

## Animation.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Animation.h). `RmlComputedStyle.Animations` and `.Transitions` copy the native declaration lists and their timing, flags, iteration count, property IDs and reverse adjustment factors. `RmlComputedTween` retains the native name and reconstructs built-in tweens. Individual managed declarations use C# value equality. `RmlUi.CreateAnimationProperty` and `CreateTransitionProperty` copy managed declarations into owned native properties for normal style application. Those factories accept built-in tweens. `RmlElement.Animate` and `AddAnimationKey` also support managed easing delegates for imperative animations. The underlying mutable lists, native callback identity and running animation queue remain internal. The constructed-property tests in [ComputedStyleTests.cs](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs) cover authoring and computed readback.

## ComputedValues.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ComputedValues.h). `CommonValues`, `InheritedValues` and `RareValues` are native storage structs. `RmlElement.GetComputedStyle()` captures native resolved scalar, length/percentage/auto, color, string and keyword values with typed accessors and flags. It also copies animation and transition declarations and the ordered local transform with its unresolved operands or native decomposed components. Native storage setters and copy operations remain gaps. `RmlComputedLength.Resolve` follows native length/percentage fallback semantics. See [native computed styles](styles.md#native-computed-styles) for snapshot usage.

The named native getters below map to computed snapshots, resolved values or flags. Font-face access, native setter and copy operations, and supplementary storage fields need separate review.
`width`, `height`, `margin_top`, `margin_right`, `margin_bottom`, `margin_left`, `padding_top`, `padding_right`, `padding_bottom`, `padding_left`, `top`, `right`, `bottom`, `left`, `z_index`, `border_top_width`, `border_right_width`, `border_bottom_width`, `border_left_width`, `box_sizing`, `display`, `position`, `float_`, `clear`, `overflow_x`, `overflow_y`, `visibility`, `background_color`, `border_top_color`, `border_right_color`, `border_bottom_color`, `border_left_color`, `has_decorator`.

`font_family`, `cursor`, `font_face_handle`, `font_size`, `letter_spacing`, `has_letter_spacing`, `has_font_effect`, `font_style`, `font_weight`, `font_kerning`, `pointer_events`, `focus`, `text_align`, `text_decoration`, `text_transform`, `white_space`, `word_break`, `color`, `opacity`, `line_height`, `language`, `direction`.

`RmlComputedStyle.LineHeight` reads the resolved pixels from `line_height`. `LineHeightInheritance` copies the native inheritance value as a unitless font-size multiplier or resolved pixels. RmlUi normalizes percentages to multipliers when computing line height.

`min_width`, `max_width`, `min_height`, `max_height`, `vertical_align`, `animation`, `transition`, `perspective`, `perspective_origin_x`, `perspective_origin_y`, `transform`, `transform_origin_x`, `transform_origin_y`, `transform_origin_z`, `has_local_transform`, `has_local_perspective`, `align_content`, `align_items`, `align_self`, `flex_direction`, `flex_wrap`, `justify_content`, `flex_grow`, `flex_shrink`, `flex_basis`.

`border_top_left_radius`, `border_top_right_radius`, `border_bottom_right_radius`, `border_bottom_left_radius`, `border_radius`, `text_overflow`, `text_overflow_string`, `clip`, `drag`, `tab_index`, `image_color`, `row_gap`, `column_gap`, `overscroll_behavior`, `scrollbar_margin`, `has_mask_image`, `has_filter`, `has_backdrop_filter`, `has_box_shadow`, `CopyNonInherited`, `CopyInherited`.

## ConvolutionFilter.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ConvolutionFilter.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Initialise`, `Run` | Partial through `RmlConvolutionFilter` square and rectangular kernel constructors and the synchronous `Run` method. Coefficients must be finite and nonnegative. Native Sum and Dilation accept a packed A8 or RGBA8 source, a strided destination, and signed source offsets. Transparent edges, destination RGB and row padding follow native behavior. |

Managed callers supply coefficients at construction. Native kernel row pointers stay inside the synchronous call. The native byte conversion assumes nonnegative opacity, so signed kernels are outside the managed contract.

## DataTypes.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataTypes.h). Managed `BindFunc`, `BindEventCallback` and `RegisterTransform` provide partial equivalents for native data callback aliases, with supported managed variants and callback restrictions. C# variables build native addresses through `Member` and `At`. Commands can opt in to native model invalidation after a successful callback. Native address containers, member-pointer aliases, `PointerTraits` and `Dereference` remain native. See the [data inventory](data-inventory.md) for variable and registry behavior.

## DecorationTypes.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DecorationTypes.h). `RmlStyleColorStop` preserves an authored color stop with its numeric position and unit. `RmlColorStop` carries a resolved float position to renderer callbacks. `RmlBoxShadow` preserves native premultiplied color, offsets, blur radius, spread distance and the inset flag in owned property and event values.

## Element.inl

[Pinned definitions](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Element.inl). Templated `GetProperty`, `SetAttribute` and `GetAttribute` are partial through `RmlElement.GetStyleProperty`, `GetStyle` and [typed attribute operations](attributes.md). Typed attributes expose supported stored variants and checked conversions with fallback values. Style snapshots copy supported property values. Arbitrary native template conversions and engine-owned `Variant` values remain native.

## FontGlyph.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FontGlyph.h). Native `FontGlyph` carries bearing, advance, bitmap pointer, dimensions, format and optional owned data. `WeakCopy` and `FontGlyphMap` have no direct public managed equivalents. A custom `IRmlFontEngine` supplies text geometry and textures through managed callbacks, rather than exposing native glyph bitmap ownership.

## FontMetrics.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FontMetrics.h). `RmlFontMetrics` provides a managed value for the native size, ascent, descent, line spacing, x-height, underline position, underline thickness and ellipsis flag. Font engine callbacks exchange this value without exposing the native struct pointer. `RmlElement.TryGetFontMetrics` copies metrics for the resolved font face without measuring a string. After font resource release, a detached tree needs to be attached and updated before it resolves a face again.

## ID.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ID.h). `RmlPropertyId` and `RmlShorthandId` expose built-in IDs and lookup APIs. Custom and reserved native sentinel values are not managed enum members. Native `EventId` is represented in event snapshots and registration results rather than a matching public enum. `MediaQueryId` and `FontFaceId` are not exposed as matching managed enums.

## Input.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Input.h). `RmlKey` and `RmlModifiers` map native key identifiers and modifier flags. `RmlContext` forwards key, mouse, wheel and text input. `RmlMouseButton` is a managed convenience for mouse button indices rather than an enum from this header. Native sentinels and any platform host's key translation remain separate concerns.

## PropertiesIteratorView.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertiesIteratorView.h). `AtEnd` and iterator operators are partial through `RmlElement.IterateLocalProperties`, which returns managed property snapshots instead of a native live iterator. The optional inherited-by filter is exposed. Native iterator invalidation and reference ownership do not transfer to the returned snapshots.

## PropertyIdSet.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertyIdSet.h). Construct an owned `RmlPropertyIdSet` from existing property ID snapshots. Use `With` for `Insert`, `Without` for `Erase`, `IsEmpty` for `Empty`, and `Count` for `Size`. The default set is empty, the managed equivalent of `Clear`. `Contains` tests membership. Enumeration follows native ID order through an independent copy. `Union` and `Intersect` return new values. The native bitset, its `begin` and `end` iterators, and iterator-based erasure remain engine-owned.

```csharp
var inherited = new RmlPropertyIdSet(ui.GetRegisteredInheritedProperties());
var layout = new RmlPropertyIdSet(ui.GetRegisteredPropertiesForcingLayout());
RmlPropertyIdSet inheritedLayout = inherited.Intersect(layout);
```

## PropertyParser.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertyParser.h). `ParseValue` is partial through [managed RCSS parsers](styles.md#registering-custom-properties-and-parsers). The callback receives a UTF-8 string and native parameter-map snapshot and returns a supported numeric, string, keyword or RGBA8 value. `RmlUi.TryParseStyleValue` also invokes a registered parser directly with raw text and a string-to-integer parameter map, returning an independent snapshot. Opaque native values and subclass-specific state remain native.

## RenderInterfaceCompatibility.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/RenderInterfaceCompatibility.h). The managed `RmlLegacyRendererAdapter` takes an `IRmlLegacyRenderer` through the usual renderer registration path. It exposes straight-alpha draw and upload callbacks, per-texture compiled geometry with retry after a decline, and scissor and transform state.

Both adapter routes evict compiled variants before releasing their texture so hosts can reuse handles. Legacy masks use translated rectangular bounds. The native registration option exercises the upstream adapter's virtual draw and release dispatch with managed callbacks. [Legacy renderer tests](../tests/RmlUiSharp.Tests/LegacyRendererAdapterTests.cs)

| Upstream function | Status and managed mapping |
| --- | --- |
| `GetAdaptedInterface` | `RmlLegacyRendererAdapter.GetAdaptedInterface()` provides a stable registration token for the native compatibility interface and selects immediate host draws. Use `GetAdaptedInterface(compileGeometry: true)` to opt into host compilation. Both tokens borrow the interface for the adapter owner's lifetime. |
| `CompileGeometry`, `RenderGeometry`, `RenderCompiledGeometry`, `ReleaseCompiledGeometry`, `ReleaseGeometry` | The managed callbacks accept owned host handles and borrowed mesh data. Opt-in native compilation uses the upstream per-texture cache before dispatching compiled draws and releases to the host. |
| `LoadTexture`, `GenerateTexture`, `ReleaseTexture` | Host callbacks supply source textures and straight-alpha uploads and release the corresponding handles. |
| `EnableScissorRegion`, `SetScissorRegion`, `EnableClipMask`, `RenderToClipMask`, `SetTransform` | The adapter maps scissor and transforms to host callbacks and approximates clip masks with rectangles. |

## ScrollTypes.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ScrollTypes.h). `RmlScrollBehavior`, `RmlScrollAlignment` and `RmlScrollParentage` represent the native options. `RmlElement.ScrollIntoView` accepts the individual options in place of a public native `ScrollIntoViewOptions` struct. Managed scrolling also provides `ScrollTo` and context defaults.

## StyleSheetTypes.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StyleSheetTypes.h). `RmlKeyframe`, `RmlKeyframes` and `RmlNamedDecorator` are partial snapshots of the native keyframe and named decorator fields. Native instancer pointers are not exposed. Style property snapshots expose parsed decorator and filter declarations in native order. The snapshots preserve named references, paint areas and local argument IDs. `GetMediaQueries()` copies parsed features, negation, and match status from a document or stylesheet container. Stylesheet indices, node references and mutable native maps remain in Core.

## StyleTypes.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StyleTypes.h). `RmlPosition`, `RmlDisplay`, `RmlFloat`, `RmlFontStyle`, `RmlFontWeight`, `RmlDirection` and `RmlKerning` represent selected native enums in their managed contexts. Most other native style enums and value structs, including length-percentage, number-auto, line-height and vertical-align wrappers, are not direct public managed equivalents. The computed clip value reads `GetNumber` and `GetType` to distinguish a numeric policy from the native keywords.

## TextShapingContext.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TextShapingContext.h). The managed `RmlTextShapingContext` supplies language, direction, kerning and letter spacing in pixels to `RmlUi.TryMeasureText` and `RmlElementRenderContext.TryDrawText`. `RmlTextRun` carries those values with the resolved face and text for managed font-engine callbacks. The managed values use managed strings, while the native context borrows its language string. Shaping behavior depends on the active engine. See [font measurement and drawing](fonts.md) for the bundled engine's behavior.

## Verification limits

Declaration-name presence does not establish semantic parity. Review native overloads, layout and lifetime, callback restrictions, unit conversion and renderer capability separately against the bridge and focused tests.
