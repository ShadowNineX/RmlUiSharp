# RmlUiSharp public parity checklist

Updated 2026-12-30 (UTC).

Pinned upstream [RmlUi 6.3 headers](https://github.com/mikke89/RmlUi/tree/6.3/Include/RmlUi).

**133 headers · 1,312 checklist items · 1,277 detected signature spellings.**
724 spellings have exact linked evidence. 553 have no exact link, including 8 classified internal.

| State | Items |
| --- | ---: |
| Exact evidence linked | 724 |
| Needs exact evidence | 545 |
| Gap | 0 |
| Manual review | 32 |
| Internal | 8 |
| Excluded dependency | 3 |

## How to use

Take a batch of unchecked items from one header. Exercise the real behavior and link each exact signature to its test in [header-test-evidence.json](header-test-evidence.json). Update the relevant inventory and regenerate [header coverage](header-coverage.md) and this checklist. Regeneration checks items with valid exact evidence. One linked test may cover only part of a signature's behavior.

```powershell
dotnet run --file tools/inventory.cs -- --write-header-coverage --write-declaration-manifest --write-parity-checklist
dotnet run --file tools/inventory.cs -- --check-parity-checklist
```

Inventory labels apply to function families. A documented gap takes precedence over evidence. Other public spellings stay open until the exact header and signature pair has evidence. Manual reviews and exclusions remain unchecked.

## Declarations

### `Core/BaseXMLParser.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/BaseXMLParser.h) · [extension-inventory.md](extension-inventory.md)

- [ ] **Needs exact evidence** · `int GetLineNumber() const` · line 43 · No exact evidence · Inventory [Available](extension-inventory.md?plain=1#L13)
- [ ] **Needs exact evidence** · `int GetLineNumberOpenTag() const` · line 45 · No exact evidence · Inventory [Available](extension-inventory.md?plain=1#L13)
- [ ] **Needs exact evidence** · `virtual void HandleData(const String& data, XMLDataType type)` · line 52 · No exact evidence · Inventory [Available](extension-inventory.md?plain=1#L13)
- [ ] **Needs exact evidence** · `virtual void HandleElementEnd(const String& name)` · line 50 · No exact evidence · Inventory [Available](extension-inventory.md?plain=1#L13)
- [ ] **Needs exact evidence** · `virtual void HandleElementStart(const String& name, const XMLAttributes& attributes)` · line 48 · No exact evidence · Inventory [Available](extension-inventory.md?plain=1#L13)
- [ ] **Needs exact evidence** · `bool IsCDATATag(const String& tag)` · line 27 · No exact evidence · Inventory [Available](extension-inventory.md?plain=1#L11)
- [ ] **Needs exact evidence** · `void Parse(Stream* stream)` · line 39 · No exact evidence · Inventory [Available](extension-inventory.md?plain=1#L12)
- [x] **Exact evidence linked** · `void RegisterCDATATag(const String& tag)` · line 23 · [`StreamFactoryAppliesCDataRulesOnlyToTheConfiguredAppend`](../tests/RmlUiSharp.Tests/FactoryTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L11)
- [ ] **Needs exact evidence** · `void RegisterInnerXMLAttribute(const String& attribute_name)` · line 35 · No exact evidence · Inventory [Available](extension-inventory.md?plain=1#L11)

### `Core/Box.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Box.h) · [style-inventory.md](style-inventory.md)

- [x] **Exact evidence linked** · `float GetCumulativeEdge(BoxArea area, BoxEdge edge) const` · line 58 · [`EdgeAndAcrossOperationsAreImmutableAndAllowNegativeValues`](../tests/RmlUiSharp.Tests/BoxTests.cs) · Inventory [Available](style-inventory.md?plain=1#L15)
- [x] **Exact evidence linked** · `float GetEdge(BoxArea area, BoxEdge edge) const` · line 52 · [`EdgeAndAcrossOperationsAreImmutableAndAllowNegativeValues`](../tests/RmlUiSharp.Tests/BoxTests.cs) · Inventory [Available](style-inventory.md?plain=1#L15)
- [x] **Exact evidence linked** · `Vector2f GetFrameSize(BoxArea area) const` · line 69 · [`SizesAndPositionsMatchRmlUiBoxAreas`](../tests/RmlUiSharp.Tests/BoxTests.cs) · Inventory [Available](style-inventory.md?plain=1#L15)
- [x] **Exact evidence linked** · `Vector2f GetPosition(BoxArea area = BoxArea::Content) const` · line 30 · [`SizesAndPositionsMatchRmlUiBoxAreas`](../tests/RmlUiSharp.Tests/BoxTests.cs) · Inventory [Available](style-inventory.md?plain=1#L15)
- [x] **Exact evidence linked** · `Vector2f GetSize() const` · line 33 · [`SizesAndPositionsMatchRmlUiBoxAreas`](../tests/RmlUiSharp.Tests/BoxTests.cs) · Inventory [Available](style-inventory.md?plain=1#L15)
- [x] **Exact evidence linked** · `Vector2f GetSize(BoxArea area) const` · line 37 · [`SizesAndPositionsMatchRmlUiBoxAreas`](../tests/RmlUiSharp.Tests/BoxTests.cs) · Inventory [Available](style-inventory.md?plain=1#L15)
- [x] **Exact evidence linked** · `float GetSizeAcross(BoxDirection direction, BoxArea area, BoxArea area_end = BoxArea::Content) const` · line 65 · [`EdgeAndAcrossOperationsAreImmutableAndAllowNegativeValues`](../tests/RmlUiSharp.Tests/BoxTests.cs) · Inventory [Available](style-inventory.md?plain=1#L15)
- [ ] **Needs exact evidence** · `void SetContent(Vector2f content)` · line 41 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L16)
- [x] **Exact evidence linked** · `void SetEdge(BoxArea area, BoxEdge edge, float size)` · line 46 · [`EdgeAndAcrossOperationsAreImmutableAndAllowNegativeValues`](../tests/RmlUiSharp.Tests/BoxTests.cs) · Inventory [Partial](style-inventory.md?plain=1#L16)

### `Core/CallbackTexture.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/CallbackTexture.h) · [graphics-inventory.md](graphics-inventory.md)

- [x] **Exact evidence linked** · `bool GenerateTexture(Span<const byte> source, Vector2i dimensions) const` · line 52 · [`CopiedPixelsUploadLazilyRetryAndReleaseOnce`](../tests/RmlUiSharp.Tests/CallbackTextureTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L73)
- [x] **Exact evidence linked** · `RenderManager& GetRenderManager() const` · line 63 · [`ContextFactoryReadsTheLiveViewportOnEachAttemptAndGuardsRmlUi`](../tests/RmlUiSharp.Tests/CallbackTextureTests.cs), [`SharedContextFactoryUsesEachGeneratingManagerAfterTheOriginCloses`](../tests/RmlUiSharp.Tests/CallbackTextureTests.cs), [`TransferredGlyphTextureRetriesAndRoutesEachHandleToItsRenderer`](../tests/RmlUiSharp.Tests/FontTests.cs), [`LuaCreatedFirstContextRoutesGlyphsAndTextureFactoriesToTheDefaultBackend`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`RejectedGlyphTextureIsReleasedOnItsRendererAndTheDrawCanRetry`](../tests/RmlUiSharp.Tests/FontTests.cs) · Inventory [Partial](graphics-inventory.md?plain=1#L75)
- [x] **Exact evidence linked** · `Texture GetTexture(RenderManager& render_manager) const` · line 89 · [`TransferredGlyphTextureRetriesAndRoutesEachHandleToItsRenderer`](../tests/RmlUiSharp.Tests/FontTests.cs), [`CapturedGlyphTextureSamplesItsLayerAndReleasesTheCapture`](../tests/RmlUiSharp.Tests/FontTests.cs), [`SourceSharesAnUploadAcrossSiblingContextsAndKeepsManagersIndependent`](../tests/RmlUiSharp.Tests/CallbackTextureTests.cs), [`SharedCallbackTextureReuploadsPixelsOnlyOnTheEvictedRenderer`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaCustomElementTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L76)
- [x] **Exact evidence linked** · `void Release()` · line 32 · [`CopiedPixelsUploadLazilyRetryAndReleaseOnce`](../tests/RmlUiSharp.Tests/CallbackTextureTests.cs), [`FactoryReceivesSelectedBackendAndRecoversFromCallbackFailure`](../tests/RmlUiSharp.Tests/CallbackTextureTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L72)
- [x] **Exact evidence linked** · `void SaveLayerAsTexture() const` · line 56 · [`CapturedGlyphTextureSamplesItsLayerAndReleasesTheCapture`](../tests/RmlUiSharp.Tests/FontTests.cs), [`CaptureUsesActiveScissorAndExpiresWithoutCapturingAnotherLayer`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L73)
- [x] **Exact evidence linked** · `void SetTextureHandle(TextureHandle handle, Vector2i dimensions) const` · line 61 · [`RendersContextTexturesClipsAndTransformsOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`TransferredGlyphTextureRetriesAndRoutesEachHandleToItsRenderer`](../tests/RmlUiSharp.Tests/FontTests.cs), [`LuaCreatedFirstContextRoutesGlyphsAndTextureFactoriesToTheDefaultBackend`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`FactoryReceivesSelectedBackendAndRecoversFromCallbackFailure`](../tests/RmlUiSharp.Tests/CallbackTextureTests.cs), [`RejectedGlyphTextureIsReleasedOnItsRendererAndTheDrawCanRetry`](../tests/RmlUiSharp.Tests/FontTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L74)

### `Core/Colour.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Colour.h) · [value-inventory.md](value-inventory.md)

- [x] **Exact evidence linked** · `inline Colour<ColourType, AlphaDefault, false> ToNonPremultiplied() const` · line 103 · [`ByteConversionsTruncateLikeRmlUi`](../tests/RmlUiSharp.Tests/ColorConversionTests.cs) · Inventory [Available](value-inventory.md?plain=1#L14)
- [x] **Exact evidence linked** · `inline Colour<ColourType, AlphaDefault, true> ToPremultiplied() const` · line 77 · [`ByteConversionsTruncateLikeRmlUi`](../tests/RmlUiSharp.Tests/ColorConversionTests.cs) · Inventory [Available](value-inventory.md?plain=1#L13)
- [x] **Exact evidence linked** · `inline Colour<ColourType, AlphaDefault, true> ToPremultiplied(float opacity) const` · line 89 · [`FractionalAlphaSurvivesUntilEachChannelIsConverted`](../tests/RmlUiSharp.Tests/ColorConversionTests.cs) · Inventory [Available](value-inventory.md?plain=1#L13)

### `Core/CompiledFilterShader.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/CompiledFilterShader.h) · [graphics-inventory.md](graphics-inventory.md)

- [x] **Exact evidence linked** · `void AddHandleTo(FilterHandleList& list)` · line 19 · [`CompiledFiltersAreAppliedInOrderOnTheirOwnerManager`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`MaskIsCapturedAfterContentAndAppendedAfterExistingFilters`](../tests/RmlUiSharp.Tests/MaskedLayerDrawingTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L86)
- [ ] **Needs exact evidence** · `void Release()` · lines 21, 37 · No exact evidence · Inventory [Available](graphics-inventory.md?plain=1#L87)

### `Core/ComputedValues.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ComputedValues.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Needs exact evidence** · `void CopyInherited(const ComputedValues& parent)` · line 394 · No exact evidence
- [ ] **Needs exact evidence** · `void CopyNonInherited(const ComputedValues& other)` · line 389 · No exact evidence
- [ ] **Needs exact evidence** · `AlignContent align_content() const` · line 268 · No exact evidence
- [ ] **Needs exact evidence** · `AlignItems align_items() const` · line 269 · No exact evidence
- [ ] **Needs exact evidence** · `AlignSelf align_self() const` · line 270 · No exact evidence
- [x] **Exact evidence linked** · `const AnimationList* animation() const` · line 257 · [`ComputedAnimationsAndTransitionsAreOwnedSnapshotsOfNativeDeclarations`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs)
- [ ] **Needs exact evidence** · `Colourb background_color() const` · line 221 · No exact evidence
- [ ] **Needs exact evidence** · `void background_color (Colourb value)` · line 327 · No exact evidence
- [ ] **Needs exact evidence** · `Colourb border_bottom_color() const` · line 224 · No exact evidence
- [ ] **Needs exact evidence** · `void border_bottom_color(Colourb value)` · line 330 · No exact evidence
- [ ] **Needs exact evidence** · `float border_bottom_left_radius() const` · line 280 · No exact evidence
- [ ] **Needs exact evidence** · `void border_bottom_left_radius (float value)` · line 373 · No exact evidence
- [ ] **Needs exact evidence** · `float border_bottom_right_radius() const` · line 279 · No exact evidence
- [ ] **Needs exact evidence** · `void border_bottom_right_radius(float value)` · line 372 · No exact evidence
- [ ] **Needs exact evidence** · `float border_bottom_width() const` · line 211 · No exact evidence
- [ ] **Needs exact evidence** · `void border_bottom_width(int16_t value)` · line 317 · No exact evidence
- [ ] **Needs exact evidence** · `Colourb border_left_color() const` · line 225 · No exact evidence
- [ ] **Needs exact evidence** · `void border_left_color (Colourb value)` · line 331 · No exact evidence
- [ ] **Needs exact evidence** · `float border_left_width() const` · line 212 · No exact evidence
- [ ] **Needs exact evidence** · `void border_left_width (int16_t value)` · line 318 · No exact evidence
- [ ] **Needs exact evidence** · `CornerSizes border_radius() const` · line 281 · No exact evidence
- [ ] **Needs exact evidence** · `Colourb border_right_color() const` · line 223 · No exact evidence
- [ ] **Needs exact evidence** · `void border_right_color (Colourb value)` · line 329 · No exact evidence
- [ ] **Needs exact evidence** · `float border_right_width() const` · line 210 · No exact evidence
- [ ] **Needs exact evidence** · `void border_right_width (int16_t value)` · line 316 · No exact evidence
- [ ] **Needs exact evidence** · `Colourb border_top_color() const` · line 222 · No exact evidence
- [ ] **Needs exact evidence** · `void border_top_color (Colourb value)` · line 328 · No exact evidence
- [ ] **Needs exact evidence** · `float border_top_left_radius() const` · line 277 · No exact evidence
- [ ] **Needs exact evidence** · `void border_top_left_radius (float value)` · line 370 · No exact evidence
- [ ] **Needs exact evidence** · `float border_top_right_radius() const` · line 278 · No exact evidence
- [ ] **Needs exact evidence** · `void border_top_right_radius (float value)` · line 371 · No exact evidence
- [ ] **Needs exact evidence** · `float border_top_width() const` · line 209 · No exact evidence
- [ ] **Needs exact evidence** · `void border_top_width (int16_t value)` · line 315 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentageAuto bottom() const` · line 206 · No exact evidence
- [ ] **Needs exact evidence** · `void bottom (LengthPercentageAuto value)` · line 312 · No exact evidence
- [ ] **Needs exact evidence** · `BoxSizing box_sizing() const` · line 213 · No exact evidence
- [ ] **Needs exact evidence** · `void box_sizing (BoxSizing value)` · line 319 · No exact evidence
- [ ] **Needs exact evidence** · `Clear clear() const` · line 217 · No exact evidence
- [ ] **Needs exact evidence** · `void clear (Clear value)` · line 323 · No exact evidence
- [ ] **Needs exact evidence** · `Clip clip() const` · line 285 · No exact evidence
- [ ] **Needs exact evidence** · `void clip (Clip value)` · line 375 · No exact evidence
- [ ] **Needs exact evidence** · `Colourb color() const` · line 245 · No exact evidence
- [ ] **Needs exact evidence** · `void color (Colourb value)` · line 348 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentage column_gap() const` · line 290 · No exact evidence
- [ ] **Needs exact evidence** · `void column_gap (LengthPercentage value)` · line 364 · No exact evidence
- [ ] **Needs exact evidence** · `String cursor() const` · line 230 · No exact evidence
- [ ] **Needs exact evidence** · `Direction direction() const` · line 249 · No exact evidence
- [ ] **Needs exact evidence** · `void direction (Direction value)` · line 352 · No exact evidence
- [ ] **Needs exact evidence** · `Display display() const` · line 214 · No exact evidence
- [ ] **Needs exact evidence** · `void display (Display value)` · line 320 · No exact evidence
- [ ] **Needs exact evidence** · `Drag drag() const` · line 286 · No exact evidence
- [ ] **Needs exact evidence** · `void drag (Drag value)` · line 376 · No exact evidence
- [ ] **Needs exact evidence** · `FlexBasis flex_basis() const` · line 276 · No exact evidence
- [ ] **Needs exact evidence** · `void flex_basis (FlexBasis value)` · line 365 · No exact evidence
- [ ] **Needs exact evidence** · `FlexDirection flex_direction() const` · line 271 · No exact evidence
- [ ] **Needs exact evidence** · `float flex_grow() const` · line 274 · No exact evidence
- [ ] **Needs exact evidence** · `float flex_shrink() const` · line 275 · No exact evidence
- [ ] **Needs exact evidence** · `FlexWrap flex_wrap() const` · line 272 · No exact evidence
- [ ] **Needs exact evidence** · `Float float_() const` · line 216 · No exact evidence
- [ ] **Needs exact evidence** · `void float_ (Float value)` · line 322 · No exact evidence
- [ ] **Needs exact evidence** · `Focus focus() const` · line 239 · No exact evidence
- [ ] **Needs exact evidence** · `void focus (Focus value)` · line 342 · No exact evidence
- [ ] **Needs exact evidence** · `FontFaceHandle font_face_handle() const` · line 231 · No exact evidence
- [ ] **Needs exact evidence** · `void font_face_handle (FontFaceHandle value)` · line 334 · No exact evidence
- [ ] **Needs exact evidence** · `String font_family() const` · line 229 · No exact evidence
- [ ] **Needs exact evidence** · `FontKerning font_kerning() const` · line 237 · No exact evidence
- [ ] **Needs exact evidence** · `void font_kerning (FontKerning value)` · line 340 · No exact evidence
- [ ] **Needs exact evidence** · `float font_size() const` · line 232 · No exact evidence
- [ ] **Needs exact evidence** · `void font_size (float value)` · line 335 · No exact evidence
- [ ] **Needs exact evidence** · `FontStyle font_style() const` · line 235 · No exact evidence
- [ ] **Needs exact evidence** · `void font_style (FontStyle value)` · line 338 · No exact evidence
- [ ] **Needs exact evidence** · `FontWeight font_weight() const` · line 236 · No exact evidence
- [ ] **Needs exact evidence** · `void font_weight (FontWeight value)` · line 339 · No exact evidence
- [ ] **Needs exact evidence** · `bool has_backdrop_filter() const` · line 295 · No exact evidence
- [ ] **Needs exact evidence** · `void has_backdrop_filter (bool value)` · line 383 · No exact evidence
- [ ] **Needs exact evidence** · `bool has_box_shadow() const` · line 296 · No exact evidence
- [ ] **Needs exact evidence** · `void has_box_shadow (bool value)` · line 384 · No exact evidence
- [ ] **Needs exact evidence** · `bool has_decorator() const` · line 226 · No exact evidence
- [ ] **Needs exact evidence** · `void has_decorator (bool value)` · line 332 · No exact evidence
- [ ] **Needs exact evidence** · `bool has_filter() const` · line 294 · No exact evidence
- [ ] **Needs exact evidence** · `void has_filter (bool value)` · line 382 · No exact evidence
- [ ] **Needs exact evidence** · `bool has_font_effect() const` · line 234 · No exact evidence
- [ ] **Needs exact evidence** · `void has_font_effect (bool value)` · line 337 · No exact evidence
- [ ] **Needs exact evidence** · `void has_letter_spacing(bool value)` · line 336 · No exact evidence
- [ ] **Needs exact evidence** · `bool has_local_perspective() const` · line 267 · No exact evidence
- [ ] **Needs exact evidence** · `void has_local_perspective (bool value)` · line 368 · No exact evidence
- [ ] **Needs exact evidence** · `bool has_local_transform() const` · line 266 · No exact evidence
- [ ] **Needs exact evidence** · `void has_local_transform (bool value)` · line 369 · No exact evidence
- [ ] **Needs exact evidence** · `bool has_mask_image() const` · line 293 · No exact evidence
- [ ] **Needs exact evidence** · `void has_mask_image (bool value)` · line 381 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentageAuto height() const` · line 195 · No exact evidence
- [ ] **Needs exact evidence** · `void height (LengthPercentageAuto value)` · line 301 · No exact evidence
- [ ] **Needs exact evidence** · `Colourb image_color() const` · line 288 · No exact evidence
- [ ] **Needs exact evidence** · `void image_color (Colourb value)` · line 378 · No exact evidence
- [ ] **Needs exact evidence** · `JustifyContent justify_content() const` · line 273 · No exact evidence
- [ ] **Needs exact evidence** · `const String& language() const` · line 248 · No exact evidence
- [ ] **Needs exact evidence** · `void language (const String& value)` · line 351 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentageAuto left() const` · line 207 · No exact evidence
- [ ] **Needs exact evidence** · `void left (LengthPercentageAuto value)` · line 313 · No exact evidence
- [ ] **Needs exact evidence** · `float letter_spacing() const` · line 233 · No exact evidence
- [x] **Exact evidence linked** · `LineHeight line_height() const` · line 247 · [`ComputedLineHeightRetainsTheNativeInheritanceUnit`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs)
- [ ] **Needs exact evidence** · `void line_height (LineHeight value)` · line 350 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentageAuto margin_bottom() const` · line 198 · No exact evidence
- [ ] **Needs exact evidence** · `void margin_bottom (LengthPercentageAuto value)` · line 304 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentageAuto margin_left() const` · line 199 · No exact evidence
- [ ] **Needs exact evidence** · `void margin_left (LengthPercentageAuto value)` · line 305 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentageAuto margin_right() const` · line 197 · No exact evidence
- [ ] **Needs exact evidence** · `void margin_right (LengthPercentageAuto value)` · line 303 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentageAuto margin_top() const` · line 196 · No exact evidence
- [ ] **Needs exact evidence** · `void margin_top (LengthPercentageAuto value)` · line 302 · No exact evidence
- [ ] **Needs exact evidence** · `MaxHeight max_height() const` · line 255 · No exact evidence
- [ ] **Needs exact evidence** · `void max_height (MaxHeight value)` · line 357 · No exact evidence
- [ ] **Needs exact evidence** · `MaxWidth max_width() const` · line 253 · No exact evidence
- [ ] **Needs exact evidence** · `void max_width (MaxWidth value)` · line 355 · No exact evidence
- [ ] **Needs exact evidence** · `MinHeight min_height() const` · line 254 · No exact evidence
- [ ] **Needs exact evidence** · `void min_height (MinHeight value)` · line 356 · No exact evidence
- [ ] **Needs exact evidence** · `MinWidth min_width() const` · line 252 · No exact evidence
- [ ] **Needs exact evidence** · `void min_width (MinWidth value)` · line 354 · No exact evidence
- [ ] **Needs exact evidence** · `float opacity() const` · line 246 · No exact evidence
- [ ] **Needs exact evidence** · `void opacity (float value)` · line 349 · No exact evidence
- [ ] **Needs exact evidence** · `Overflow overflow_x() const` · line 218 · No exact evidence
- [ ] **Needs exact evidence** · `void overflow_x (Overflow value)` · line 324 · No exact evidence
- [ ] **Needs exact evidence** · `Overflow overflow_y() const` · line 219 · No exact evidence
- [ ] **Needs exact evidence** · `void overflow_y (Overflow value)` · line 325 · No exact evidence
- [ ] **Needs exact evidence** · `OverscrollBehavior overscroll_behavior() const` · line 291 · No exact evidence
- [ ] **Needs exact evidence** · `void overscroll_behavior (OverscrollBehavior value)` · line 379 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentage padding_bottom() const` · line 202 · No exact evidence
- [ ] **Needs exact evidence** · `void padding_bottom (LengthPercentage value)` · line 308 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentage padding_left() const` · line 203 · No exact evidence
- [ ] **Needs exact evidence** · `void padding_left (LengthPercentage value)` · line 309 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentage padding_right() const` · line 201 · No exact evidence
- [ ] **Needs exact evidence** · `void padding_right (LengthPercentage value)` · line 307 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentage padding_top() const` · line 200 · No exact evidence
- [ ] **Needs exact evidence** · `void padding_top (LengthPercentage value)` · line 306 · No exact evidence
- [ ] **Needs exact evidence** · `float perspective() const` · line 259 · No exact evidence
- [ ] **Needs exact evidence** · `void perspective (float value)` · line 367 · No exact evidence
- [ ] **Needs exact evidence** · `PerspectiveOrigin perspective_origin_x() const` · line 260 · No exact evidence
- [ ] **Needs exact evidence** · `void perspective_origin_x (PerspectiveOrigin value)` · line 359 · No exact evidence
- [ ] **Needs exact evidence** · `PerspectiveOrigin perspective_origin_y() const` · line 261 · No exact evidence
- [ ] **Needs exact evidence** · `void perspective_origin_y (PerspectiveOrigin value)` · line 360 · No exact evidence
- [ ] **Needs exact evidence** · `PointerEvents pointer_events() const` · line 238 · No exact evidence
- [ ] **Needs exact evidence** · `void pointer_events (PointerEvents value)` · line 341 · No exact evidence
- [ ] **Needs exact evidence** · `Position position() const` · line 215 · No exact evidence
- [ ] **Needs exact evidence** · `void position (Position value)` · line 321 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentageAuto right() const` · line 205 · No exact evidence
- [ ] **Needs exact evidence** · `void right (LengthPercentageAuto value)` · line 311 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentage row_gap() const` · line 289 · No exact evidence
- [ ] **Needs exact evidence** · `void row_gap (LengthPercentage value)` · line 363 · No exact evidence
- [ ] **Needs exact evidence** · `float scrollbar_margin() const` · line 292 · No exact evidence
- [ ] **Needs exact evidence** · `void scrollbar_margin (float value)` · line 380 · No exact evidence
- [ ] **Needs exact evidence** · `TabIndex tab_index() const` · line 287 · No exact evidence
- [ ] **Needs exact evidence** · `void tab_index (TabIndex value)` · line 377 · No exact evidence
- [ ] **Needs exact evidence** · `TextAlign text_align() const` · line 240 · No exact evidence
- [ ] **Needs exact evidence** · `void text_align (TextAlign value)` · line 343 · No exact evidence
- [ ] **Needs exact evidence** · `TextDecoration text_decoration() const` · line 241 · No exact evidence
- [ ] **Needs exact evidence** · `void text_decoration (TextDecoration value)` · line 344 · No exact evidence
- [ ] **Needs exact evidence** · `TextOverflow text_overflow() const` · line 283 · No exact evidence
- [ ] **Needs exact evidence** · `void text_overflow (TextOverflow value)` · line 374 · No exact evidence
- [ ] **Needs exact evidence** · `String text_overflow_string() const` · line 284 · No exact evidence
- [ ] **Needs exact evidence** · `TextTransform text_transform() const` · line 242 · No exact evidence
- [ ] **Needs exact evidence** · `void text_transform (TextTransform value)` · line 345 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentageAuto top() const` · line 204 · No exact evidence
- [ ] **Needs exact evidence** · `void top (LengthPercentageAuto value)` · line 310 · No exact evidence
- [x] **Exact evidence linked** · `TransformPtr transform() const` · line 262 · [`ComputedAnimationsAndTransitionsAreOwnedSnapshotsOfNativeDeclarations`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs)
- [ ] **Needs exact evidence** · `TransformOrigin transform_origin_x() const` · line 263 · No exact evidence
- [ ] **Needs exact evidence** · `void transform_origin_x (TransformOrigin value)` · line 361 · No exact evidence
- [ ] **Needs exact evidence** · `TransformOrigin transform_origin_y() const` · line 264 · No exact evidence
- [ ] **Needs exact evidence** · `void transform_origin_y (TransformOrigin value)` · line 362 · No exact evidence
- [ ] **Needs exact evidence** · `float transform_origin_z() const` · line 265 · No exact evidence
- [ ] **Needs exact evidence** · `void transform_origin_z (float value)` · line 366 · No exact evidence
- [x] **Exact evidence linked** · `const TransitionList* transition() const` · line 258 · [`ComputedAnimationsAndTransitionsAreOwnedSnapshotsOfNativeDeclarations`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs)
- [ ] **Needs exact evidence** · `VerticalAlign vertical_align() const` · line 256 · No exact evidence
- [ ] **Needs exact evidence** · `void vertical_align (VerticalAlign value)` · line 358 · No exact evidence
- [ ] **Needs exact evidence** · `Visibility visibility() const` · line 220 · No exact evidence
- [ ] **Needs exact evidence** · `void visibility (Visibility value)` · line 326 · No exact evidence
- [ ] **Needs exact evidence** · `WhiteSpace white_space() const` · line 243 · No exact evidence
- [ ] **Needs exact evidence** · `void white_space (WhiteSpace value)` · line 346 · No exact evidence
- [ ] **Needs exact evidence** · `LengthPercentageAuto width() const` · line 194 · No exact evidence
- [ ] **Needs exact evidence** · `void width (LengthPercentageAuto value)` · line 300 · No exact evidence
- [ ] **Needs exact evidence** · `WordBreak word_break() const` · line 244 · No exact evidence
- [ ] **Needs exact evidence** · `void word_break (WordBreak value)` · line 347 · No exact evidence
- [ ] **Needs exact evidence** · `NumberAuto z_index() const` · line 208 · No exact evidence
- [ ] **Needs exact evidence** · `void z_index (NumberAuto value)` · line 314 · No exact evidence

### `Core/Context.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Context.h) · [api-inventory.md](api-inventory.md)

- [ ] **Needs exact evidence** · `void ActivateTheme(const String& theme_name, bool activate)` · line 96 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L35)
- [ ] **Needs exact evidence** · `void AddEventListener(const String& event, EventListener* listener, bool in_capture_phase = false)` · line 144 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L39)
- [x] **Exact evidence linked** · `DataModelConstructor CreateDataModel(const String& name, DataTypeRegister* data_type_register = nullptr, bool allow_missing_variables = false)` · line 261 · [`RegistryTracksAllModelsAndReturnsIndependentSnapshots`](../tests/RmlUiSharp.Tests/DataModelRegistryTests.cs), [`OptInReadsMissingVariablesSilentlyAndRefreshesAfterBindingAndDirtying`](../tests/RmlUiSharp.Tests/DataModelTests.cs), [`DefaultAndExplicitFalseWarnAndDoNotRefreshRejectedViews`](../tests/RmlUiSharp.Tests/DataModelTests.cs), [`OptInStillRequiresCreatingTheModelBeforeLoadingTheDocument`](../tests/RmlUiSharp.Tests/DataModelTests.cs), [`LuaContextWrappersAndSavedDocumentIteratorsRejectAClosedContext`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L45)
- [x] **Exact evidence linked** · `ElementDocument* CreateDocument(const String& instancer_name = "body")` · line 65 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L34)
- [ ] **Needs exact evidence** · `void EnableMouseCursor(bool enable)` · line 91 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L35)
- [x] **Exact evidence linked** · `DataModelConstructor GetDataModel(const String& name)` · line 266 · [`RegistryTracksAllModelsAndReturnsIndependentSnapshots`](../tests/RmlUiSharp.Tests/DataModelRegistryTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L45)
- [x] **Exact evidence linked** · `UnorderedMap<String, DataModelConstructor> GetDataModels() const` · line 269 · [`NativeNameSnapshotsAreSortedAndIndependentOfModelLifetime`](../tests/RmlUiSharp.Tests/DataModelRegistryTests.cs), [`NativeModelNameSnapshotsIncludeLuaModelsInTheirOwningContext`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`ContextSnapshotsNativeRootKindsForModelsOpenedFromLua`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`NativeModelNameSnapshotsRejectInvalidUtf8WithoutPoisoningTheContext`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaCloseUsesTheOwningContextWhenModelNamesMatch`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaTableMetamethodsCanCloseDirectAccessButNotAnActiveNativeEvaluation`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaContextWrappersAndSavedDocumentIteratorsRejectAClosedContext`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`ReadsCurrentLuaModelVariableByExactNameAcrossRemovalAndReplacement`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L45)
- [ ] **Needs exact evidence** · `float GetDensityIndependentPixelRatio() const` · line 54 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `Vector2i GetDimensions() const` · line 47 · [`LuaContextWrappersAndSavedDocumentIteratorsRejectAClosedContext`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Available](api-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `ElementDocument* GetDocument(const String& id)` · line 105 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `ElementDocument* GetDocument(int index)` · line 109 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs), [`TraversesDocumentsInNativeOrderAndTracksTheirLifetimes`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs), [`LuaContextWrappersAndSavedDocumentIteratorsRejectAClosedContext`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `const String& GetDocumentsBaseTag()` · line 282 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs) · Inventory [Available](api-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `Element* GetElementAtPoint(Vector2f point, const Element* ignore_element = nullptr, Element* element = nullptr) const` · line 128 · [`FocusHoverAndHitTestDistinguishTheRootFromNoTarget`](../tests/RmlUiSharp.Tests/ContextTargetTests.cs), [`DocumentTargetsAndSubtreeFiltersUseNativeHitTesting`](../tests/RmlUiSharp.Tests/ContextTargetTests.cs), [`NestedBodyTargetAndFiltersUseTheContainingLoadedDocument`](../tests/RmlUiSharp.Tests/ContextTargetTests.cs), [`CustomHitTestReceivesProjectedBorderCoordinatesAndUsesNativePointerRules`](../tests/RmlUiSharp.Tests/CustomElementTests.cs) · Inventory [Available](api-inventory.md?plain=1#L36)
- [x] **Exact evidence linked** · `Element* GetFocusElement()` · line 118 · [`FocusHoverAndHitTestDistinguishTheRootFromNoTarget`](../tests/RmlUiSharp.Tests/ContextTargetTests.cs), [`DocumentTargetsAndSubtreeFiltersUseNativeHitTesting`](../tests/RmlUiSharp.Tests/ContextTargetTests.cs), [`TreeOrderArrowsCrossScrollContainersAndStopAtDocumentEdges`](../tests/RmlUiSharp.Tests/DocumentTabNavigationTests.cs) · Inventory [Available](api-inventory.md?plain=1#L36)
- [x] **Exact evidence linked** · `Element* GetHoverElement()` · line 115 · [`FocusHoverAndHitTestDistinguishTheRootFromNoTarget`](../tests/RmlUiSharp.Tests/ContextTargetTests.cs), [`DocumentTargetsAndSubtreeFiltersUseNativeHitTesting`](../tests/RmlUiSharp.Tests/ContextTargetTests.cs), [`DetachingNestedDocumentClearsHoveredElementAndDispatchesMouseout`](../tests/RmlUiSharp.Tests/NestedHoverLifetimeTests.cs), [`LuaMouseoutCanDestroyHoveredNestedDescendantDuringDetach`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Available](api-inventory.md?plain=1#L36)
- [ ] **Needs exact evidence** · `const String& GetName() const` · line 40 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L33)
- [ ] **Needs exact evidence** · `double GetNextUpdateDelay() const` · line 294 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `int GetNumDocuments() const` · line 111 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs), [`LuaContextWrappersAndSavedDocumentIteratorsRejectAClosedContext`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `RenderManager& GetRenderManager()` · line 245 · [`ContextsWithTheSameRendererShareAFileCache`](../tests/RmlUiSharp.Tests/RenderManagerTests.cs) · Inventory [Available](api-inventory.md?plain=1#L43)
- [x] **Exact evidence linked** · `Element* GetRootElement()` · line 121 · [`DispatchesTypedParametersToTheContextRootWithoutDocuments`](../tests/RmlUiSharp.Tests/ContextRootDispatchTests.cs), [`ReadsNativeRootIdentityAndLiveViewportBounds`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs), [`SearchesNestedNativeDocumentElementsThroughTheirLoadedDocument`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs), [`FocusHoverAndHitTestDistinguishTheRootFromNoTarget`](../tests/RmlUiSharp.Tests/ContextTargetTests.cs), [`DocumentTargetsAndSubtreeFiltersUseNativeHitTesting`](../tests/RmlUiSharp.Tests/ContextTargetTests.cs), [`NestedBodyTargetAndFiltersUseTheContainingLoadedDocument`](../tests/RmlUiSharp.Tests/ContextTargetTests.cs) · Inventory [Available](api-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `TextInputHandler* GetTextInputHandler() const` · line 248 · [`ContextHandlerOverridesSessionAndNullFallsBack`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs), [`ReplacingAndClearingDefaultRetainExistingContextHandlers`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs), [`LuaCreatedContextsRetainTheTextInputDefaultFromCreation`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Available](api-inventory.md?plain=1#L42)
- [ ] **Needs exact evidence** · `bool IsMouseInteracting() const` · line 237 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L40)
- [ ] **Needs exact evidence** · `bool IsThemeActive(const String& theme_name) const` · line 100 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L35)
- [ ] **Needs exact evidence** · `ElementDocument* LoadDocument(Stream* document_stream)` · line 74 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `ElementDocument* LoadDocument(const String& document_path)` · line 70 · [`ClearingTemplateCacheReloadsVirtualBodyAndScriptWithoutChangingOpenDocuments`](../tests/RmlUiSharp.Tests/DocumentScriptTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `ElementDocument* LoadDocumentFromMemory(const String& document_rml, const String& source_url = "[document from memory]")` · line 79 · [`OptInStillRequiresCreatingTheModelBeforeLoadingTheDocument`](../tests/RmlUiSharp.Tests/DataModelTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `bool ProcessKeyDown(Input::KeyIdentifier key_identifier, int key_modifier_state)` · line 156 · [`CustomKeyAndButtonIndicesReachTheContext`](../tests/RmlUiSharp.Tests/InputParityTests.cs), [`KeyboardPointerAndTouchReachFocusedElementsAndEventsCanBeUnsubscribed`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs), [`TreeOrderArrowsCrossScrollContainersAndStopAtDocumentEdges`](../tests/RmlUiSharp.Tests/DocumentTabNavigationTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L40)
- [ ] **Needs exact evidence** · `bool ProcessKeyUp(Input::KeyIdentifier key_identifier, int key_modifier_state)` · line 162 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool ProcessMouseButtonDown(int button_index, int key_modifier_state)` · line 187 · [`CustomKeyAndButtonIndicesReachTheContext`](../tests/RmlUiSharp.Tests/InputParityTests.cs), [`KeyboardPointerAndTouchReachFocusedElementsAndEventsCanBeUnsubscribed`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs), [`NestedPrimaryPressStartsADistinctDragOnTheSameElement`](../tests/RmlUiSharp.Extensions.Tests/DragEventLuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool ProcessMouseButtonUp(int button_index, int key_modifier_state)` · line 193 · [`KeyboardPointerAndTouchReachFocusedElementsAndEventsCanBeUnsubscribed`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L40)
- [ ] **Needs exact evidence** · `bool ProcessMouseLeave()` · line 207 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool ProcessMouseMove(int x, int y, int key_modifier_state)` · line 181 · [`KeyboardPointerAndTouchReachFocusedElementsAndEventsCanBeUnsubscribed`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs), [`LuaMouseoutCanDestroyHoveredNestedDescendantDuringDetach`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`RemovingTheSourceDuringDragStartCancelsTheDragAndPreservesPointerInput`](../tests/RmlUiSharp.Extensions.Tests/DragEventLuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L40)
- [ ] **Needs exact evidence** · `bool ProcessMouseWheel(Vector2f wheel_delta, int key_modifier_state)` · line 202 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L40)
- [ ] **Needs exact evidence** · `bool ProcessMouseWheel(float wheel_delta, int key_modifier_state)` · line 196 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool ProcessTextInput(Character character)` · line 167 · [`TextInputDispatchesAsciiScalarsAndStringsWithoutSplittingSurrogatePairs`](../tests/RmlUiSharp.Tests/InputParityTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool ProcessTextInput(char character)` · line 169 · [`TextInputDispatchesAsciiScalarsAndStringsWithoutSplittingSurrogatePairs`](../tests/RmlUiSharp.Tests/InputParityTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool ProcessTextInput(const String& string)` · line 173 · [`TextInputDispatchesAsciiScalarsAndStringsWithoutSplittingSurrogatePairs`](../tests/RmlUiSharp.Tests/InputParityTests.cs), [`KeyboardPointerAndTouchReachFocusedElementsAndEventsCanBeUnsubscribed`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool ProcessTouchCancel(const TouchList& touches)` · line 230 · [`TouchBatchDispatchesOrderedPointerEventsAndReleasesBothIdentifiers`](../tests/RmlUiSharp.Tests/InputParityTests.cs), [`ContextRejectsInvalidSizesScalesUpdatesAndTouchCoordinates`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool ProcessTouchEnd(const TouchList& touches, int key_modifier_state)` · line 226 · [`TouchBatchDispatchesOrderedPointerEventsAndReleasesBothIdentifiers`](../tests/RmlUiSharp.Tests/InputParityTests.cs), [`ContextRejectsInvalidSizesScalesUpdatesAndTouchCoordinates`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool ProcessTouchMove(const TouchList& touches, int key_modifier_state)` · line 214 · [`ContextRejectsInvalidSizesScalesUpdatesAndTouchCoordinates`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool ProcessTouchStart(const TouchList& touches, int key_modifier_state)` · line 220 · [`TouchBatchDispatchesOrderedPointerEventsAndReleasesBothIdentifiers`](../tests/RmlUiSharp.Tests/InputParityTests.cs), [`ContextRejectsInvalidSizesScalesUpdatesAndTouchCoordinates`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `void PullDocumentToFront(ElementDocument* document)` · line 132 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L38)
- [x] **Exact evidence linked** · `void PushDocumentToBack(ElementDocument* document)` · line 135 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L38)
- [x] **Exact evidence linked** · `bool RemoveDataModel(const String& name)` · line 275 · [`NativeModelRemovalUsesExactUnicodeAndEmptyNames`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`NativeModelRemovalRetiresMixedAliasesAndPreservesASameNameReplacement`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`NativeModelRemovalCompletesBeforeReportingADestroyCallbackFailure`](../tests/RmlUiSharp.Tests/PluginTests.cs), [`RegistryTracksAllModelsAndReturnsIndependentSnapshots`](../tests/RmlUiSharp.Tests/DataModelRegistryTests.cs), [`ClosingAManagedModelFromLuaInvalidatesItsWrapperAndPreservesAReplacement`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`DisposingASharedModelInvalidatesLuaAliasesAndRetainedNestedProxies`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaCloseUsesTheOwningContextWhenModelNamesMatch`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaTableMetamethodsCanCloseDirectAccessButNotAnActiveNativeEvaluation`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`ThrowingNotificationUnsubscribeDoesNotSkipOtherScalarBindings`](../tests/RmlUiSharp.Tests/RegisteredScalarCollectionTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L45)
- [ ] **Needs exact evidence** · `void RemoveEventListener(const String& event, EventListener* listener, bool in_capture_phase = false)` · line 149 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L39)
- [x] **Exact evidence linked** · `bool Render()` · line 60 · [`ChangingValueAfterLayoutRefreshesNativeOverflowOnRender`](../tests/RmlUiSharp.Tests/TextAreaLayoutTests.cs) · Inventory [Available](api-inventory.md?plain=1#L33)
- [ ] **Needs exact evidence** · `void RequestNextUpdate(double delay)` · line 288 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L46)
- [ ] **Needs exact evidence** · `void SetDefaultScrollBehavior(ScrollBehavior scroll_behavior, float speed_factor)` · line 242 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L41)
- [ ] **Needs exact evidence** · `void SetDensityIndependentPixelRatio(float dp_ratio)` · line 51 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `void SetDimensions(Vector2i dimensions)` · line 44 · [`ReadsNativeRootIdentityAndLiveViewportBounds`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs) · Inventory [Available](api-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `void SetDocumentsBaseTag(const String& tag)` · line 279 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs) · Inventory [Available](api-inventory.md?plain=1#L46)
- [ ] **Needs exact evidence** · `void SetInstancer(ContextInstancer* instancer)` · line 252 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L44)
- [ ] **Needs exact evidence** · `void UnfocusDocument(ElementDocument* document)` · line 138 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L39)
- [x] **Exact evidence linked** · `void UnloadAllDocuments()` · line 86 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs), [`TraversesDocumentsInNativeOrderAndTracksTheirLifetimes`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs), [`TearsDownContextsWithAnActiveUnloadListener`](../tests/RmlUiSharp.Tests/EventElementTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `void UnloadDocument(ElementDocument* document)` · line 83 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `bool Update()` · line 58 · [`ChangingValueAfterLayoutRefreshesNativeOverflowOnRender`](../tests/RmlUiSharp.Tests/TextAreaLayoutTests.cs) · Inventory [Available](api-inventory.md?plain=1#L33)

### `Core/ContextInstancer.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ContextInstancer.h) · [factory-inventory.md](factory-inventory.md)

- [x] **Exact evidence linked** · `virtual ContextPtr InstanceContext(const String& name, RenderManager* render_manager, TextInputHandler* text_input_handler) = 0` · line 27 · [`ReplacingTheContextFactoryPreservesExistingReleaseActions`](../tests/RmlUiSharp.Tests/ObjectInstancerTests.cs), [`ContextFactoryObservesCreationAndReleaseWhileDeclineKeepsNativeContext`](../tests/RmlUiSharp.Tests/ObjectInstancerTests.cs) · Inventory [Partial](factory-inventory.md?plain=1#L13)
- [x] **Exact evidence linked** · `virtual void ReleaseContext(Context* context) = 0` · line 31 · [`ReplacingTheContextFactoryPreservesExistingReleaseActions`](../tests/RmlUiSharp.Tests/ObjectInstancerTests.cs), [`ContextFactoryObservesCreationAndReleaseWhileDeclineKeepsNativeContext`](../tests/RmlUiSharp.Tests/ObjectInstancerTests.cs) · Inventory [Partial](factory-inventory.md?plain=1#L13)

### `Core/ConvolutionFilter.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ConvolutionFilter.h) · [style-types-inventory.md](style-types-inventory.md)

- [x] **Exact evidence linked** · `bool Initialise(Vector2i kernel_radii, FilterOperation operation)` · line 32 · [`SumUsesTheOwnedAsymmetricKernelAndTransparentEdges`](../tests/RmlUiSharp.Tests/ConvolutionFilterTests.cs) · Inventory [Partial](style-types-inventory.md?plain=1#L32)
- [x] **Exact evidence linked** · `bool Initialise(int kernel_radius, FilterOperation operation)` · line 26 · [`DilationUsesTheSourceOffsetAndWritesOnlyStridedDestinationAlpha`](../tests/RmlUiSharp.Tests/ConvolutionFilterTests.cs) · Inventory [Partial](style-types-inventory.md?plain=1#L32)
- [x] **Exact evidence linked** · `void Run(byte* destination, Vector2i destination_dimensions, int destination_stride, ColorFormat destination_color_format, const byte* source, Vector2i source_dimensions, Vector2i source_offset, ColorFormat source_color_format) const` · line 51 · [`SumUsesTheOwnedAsymmetricKernelAndTransparentEdges`](../tests/RmlUiSharp.Tests/ConvolutionFilterTests.cs), [`DilationUsesTheSourceOffsetAndWritesOnlyStridedDestinationAlpha`](../tests/RmlUiSharp.Tests/ConvolutionFilterTests.cs), [`RgbaToAlphaUsesTheSignedNegativeSourceOffset`](../tests/RmlUiSharp.Tests/ConvolutionFilterTests.cs) · Inventory [Partial](style-types-inventory.md?plain=1#L32)

### `Core/Core.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Core.h) · [api-inventory.md](api-inventory.md)

- [x] **Exact evidence linked** · `RMLUICORE_API Context* CreateContext(const String& name, Vector2i dimensions, RenderInterface* render_interface = nullptr, TextInputHandler* text_input_handler = nullptr)` · line 82 · [`LuaContextWrappersAndSavedDocumentIteratorsRejectAClosedContext`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L21)
- [x] **Exact evidence linked** · `RMLUICORE_API Context* GetContext(const String& name)` · line 91 · [`LuaContextWrappersAndSavedDocumentIteratorsRejectAClosedContext`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L21)
- [ ] **Needs exact evidence** · `RMLUICORE_API Context* GetContext(int index)` · line 95 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L21)
- [ ] **Needs exact evidence** · `RMLUICORE_API FileInterface* GetFileInterface()` · line 55 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L19)
- [ ] **Needs exact evidence** · `RMLUICORE_API FontEngineInterface* GetFontEngineInterface()` · line 63 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L19)
- [ ] **Needs exact evidence** · `RMLUICORE_API int GetNumContexts()` · line 98 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L21)
- [ ] **Needs exact evidence** · `RMLUICORE_API RenderInterface* GetRenderInterface()` · line 47 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L19)
- [ ] **Needs exact evidence** · `RMLUICORE_API SystemInterface* GetSystemInterface()` · line 38 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L19)
- [x] **Exact evidence linked** · `RMLUICORE_API TextInputHandler* GetTextInputHandler()` · line 71 · [`ReplacingAndClearingDefaultRetainExistingContextHandlers`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs), [`DefaultHandlerCanBeEnabledAfterStartupAndClearedForNewNativeContexts`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) · Inventory [Available](api-inventory.md?plain=1#L20)
- [x] **Exact evidence linked** · `RMLUICORE_API StringList GetTextureSourceList()` · line 154 · [`ThrowingPathResolverLeavesTextureUnresolvedUntilRetry`](../tests/RmlUiSharp.Tests/RenderManagerTests.cs) · Inventory [Available](api-inventory.md?plain=1#L25)
- [ ] **Needs exact evidence** · `RMLUICORE_API String GetVersion()` · line 30 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L17)
- [ ] **Needs exact evidence** · `RMLUICORE_API bool Initialise()` · line 24 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L17)
- [ ] **Needs exact evidence** · `RMLUICORE_API bool LoadFontFace(Span<const byte> data, const String& family, Style::FontStyle style, Style::FontWeight weight = Style::FontWeight::Auto, bool fallback_face = false, int face_index = 0)` · line 135 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L22)
- [ ] **Needs exact evidence** · `RMLUICORE_API bool LoadFontFace(const String& file_path, bool fallback_face = false, Style::FontWeight weight = Style::FontWeight::Auto, int face_index = 0)` · line 108 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L22)
- [x] **Exact evidence linked** · `RMLUICORE_API bool LoadFontFace(const String& file_path, const String& family, Style::FontStyle style, Style::FontWeight weight = Style::FontWeight::Auto, bool fallback_face = false, int face_index = 0)` · line 122 · [`RcssFontFaceLoadsEachDeclaredPathFromADocumentRelativeStyleSheet`](../tests/RmlUiSharp.Tests/FontTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L22)
- [x] **Exact evidence linked** · `RMLUICORE_API EventId RegisterEventType(const String& type, bool interruptible, bool bubbles, DefaultActionPhase default_action_phase = DefaultActionPhase::None)` · line 150 · [`RejectsUnknownTypeUnattachedElementsAndCrossDocumentProjection`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L24)
- [ ] **Needs exact evidence** · `RMLUICORE_API void RegisterPlugin(Plugin* plugin)` · line 139 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L23)
- [x] **Exact evidence linked** · `RMLUICORE_API void ReleaseCompiledGeometry(RenderInterface* render_interface = nullptr)` · line 165 · [`ReleasingAllCompiledGeometryRebuildsBothManagersWithoutEvictingFileTextures`](../tests/RmlUiSharp.Tests/CompiledGeometryRendererTests.cs) · Inventory [Available](api-inventory.md?plain=1#L25)
- [x] **Exact evidence linked** · `RMLUICORE_API void ReleaseFontResources()` · line 168 · [`LateFallbackRefreshesExistingTextAndKeepsRendererAtlasesIndependent`](../tests/RmlUiSharp.Tests/ManualTextDrawingTests.cs), [`FreeTypeDistinguishesMissingFacesFromEmptyRunsAndRemeasuresAfterRelease`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs) · Inventory [Available](api-inventory.md?plain=1#L25)
- [x] **Exact evidence linked** · `RMLUICORE_API void ReleaseRenderManagers()` · line 172 · [`RetiredManagerNeverAliasesARecreatedContextOrSession`](../tests/RmlUiSharp.Tests/RenderManagerTests.cs), [`TemporaryShaderGeometryAndManagerRetirementReleaseEachResource`](../tests/RmlUiSharp.Tests/CompiledShaderDrawingTests.cs) · Inventory [Available](api-inventory.md?plain=1#L25)
- [x] **Exact evidence linked** · `RMLUICORE_API bool ReleaseTexture(const String& source, RenderInterface* render_interface = nullptr)` · line 162 · [`ContextsWithTheSameRendererShareAFileCache`](../tests/RmlUiSharp.Tests/RenderManagerTests.cs) · Inventory [Available](api-inventory.md?plain=1#L25)
- [x] **Exact evidence linked** · `RMLUICORE_API void ReleaseTextures(RenderInterface* render_interface = nullptr)` · line 157 · [`LateFallbackRefreshesExistingTextAndKeepsRendererAtlasesIndependent`](../tests/RmlUiSharp.Tests/ManualTextDrawingTests.cs), [`RetainedGeometryFollowsUploadsWithoutKeepingTheTextureAlive`](../tests/RmlUiSharp.Tests/CallbackTextureDrawingTests.cs) · Inventory [Available](api-inventory.md?plain=1#L25)
- [x] **Exact evidence linked** · `RMLUICORE_API bool RemoveContext(const String& name)` · line 87 · [`TearsDownContextsWithAnActiveUnloadListener`](../tests/RmlUiSharp.Tests/EventElementTests.cs), [`LuaContextWrappersAndSavedDocumentIteratorsRejectAClosedContext`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L21)
- [ ] **Needs exact evidence** · `RMLUICORE_API void SetFileInterface(FileInterface* file_interface)` · line 53 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L18)
- [ ] **Needs exact evidence** · `RMLUICORE_API void SetFontEngineInterface(FontEngineInterface* font_interface)` · line 61 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L18)
- [ ] **Needs exact evidence** · `RMLUICORE_API void SetRenderInterface(RenderInterface* render_interface)` · line 45 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L18)
- [ ] **Needs exact evidence** · `RMLUICORE_API void SetSystemInterface(SystemInterface* system_interface)` · line 36 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L18)
- [x] **Exact evidence linked** · `RMLUICORE_API void SetTextInputHandler(TextInputHandler* text_input_handler)` · line 69 · [`ReplacingAndClearingDefaultRetainExistingContextHandlers`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs), [`DefaultHandlerCanBeEnabledAfterStartupAndClearedForNewNativeContexts`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) · Inventory [Available](api-inventory.md?plain=1#L20)
- [x] **Exact evidence linked** · `RMLUICORE_API void Shutdown()` · line 26 · [`TearsDownContextsWithAnActiveUnloadListener`](../tests/RmlUiSharp.Tests/EventElementTests.cs), [`LuaContextEntryPointsRejectShutdownFinalizersBeforeAccessingNativeContexts`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Available](api-inventory.md?plain=1#L17)
- [ ] **Needs exact evidence** · `RMLUICORE_API void UnregisterPlugin(Plugin* plugin)` · line 142 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L23)

### `Core/DataModelHandle.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataModelHandle.h) · [api-inventory.md](api-inventory.md) · [data-inventory.md](data-inventory.md)

- [x] **Exact evidence linked** · `bool Bind(const String& name, T* ptr)` · line 42 · [`RegisteredScalarUsesNativeVariantsAndRejectsUnsafeConversions`](../tests/RmlUiSharp.Tests/RegisteredScalarTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L116), [Partial](data-inventory.md?plain=1#L15)
- [x] **Exact evidence linked** · `bool BindCustomDataVariable(const String& name, DataVariable data_variable)` · line 65 · [`RuntimeMapRowsReplaceShapesAndRefreshExistingDataForViews`](../tests/RmlUiSharp.Tests/DataMapRowsTests.cs), [`IntConstantsKeepTheirNativeTypeAndRejectWrites`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`ControlInputUpdatesBoundValueAndRemovalInvalidatesOwner`](../tests/RmlUiSharp.Tests/DataModelTests.cs), [`SchemaCannotBindIntoAReplacementSession`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`SelectDataValueSynchronizesTheModelAndSelectedOption`](../tests/RmlUiSharp.Tests/ControlTests.cs), [`ReplacingMapMembersRefreshesExistingRmlAndVariableAddresses`](../tests/RmlUiSharp.Tests/DataMapTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L117), [Partial](data-inventory.md?plain=1#L17)
- [x] **Exact evidence linked** · `bool BindEventCallback(const String& name, DataEventFunc event_func)` · line 52 · [`CommandsOnlyDirtyNativeModelAfterSuccessfulOptInCallback`](../tests/RmlUiSharp.Tests/DataFunctionTests.cs), [`NativeCommandArgumentsUseContextTransformsAndReadTheCurrentGeneratedRow`](../tests/RmlUiSharp.Tests/DataFunctionTests.cs), [`TransformsLiveForTheContextAndCommandsLiveForTheirModel`](../tests/RmlUiSharp.Tests/DataFunctionTests.cs), [`NativeBindingsUseTheMainInterpreterWhileTheOpeningCoroutineIsSuspended`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L118), [Partial](data-inventory.md?plain=1#L16)
- [ ] **Needs exact evidence** · `bool BindEventCallback(const String& name, DataEventMemberFunc<T> member_func, T* object_pointer)` · line 56 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L118), [Partial](data-inventory.md?plain=1#L16)
- [x] **Exact evidence linked** · `bool BindFunc(const String& name, DataGetFunc get_func, DataSetFunc set_func = {})` · line 49 · [`TypedFunctionBindingPreservesIdentifiersAndKeepsModelsIndependent`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`FunctionBindingsReadLiveValuesAndReceiveNativeAssignments`](../tests/RmlUiSharp.Tests/DataFunctionTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L116), [Partial](data-inventory.md?plain=1#L15)
- [x] **Exact evidence linked** · `void DirtyAllVariables()` · line 20 · [`CommandsOnlyDirtyNativeModelAfterSuccessfulOptInCallback`](../tests/RmlUiSharp.Tests/DataFunctionTests.cs), [`ScalarBindingsUpdateRmlAndEnforceTypes`](../tests/RmlUiSharp.Tests/DataModelTests.cs) · Inventory [Available](api-inventory.md?plain=1#L114), [Available](data-inventory.md?plain=1#L13)
- [x] **Exact evidence linked** · `void DirtyVariable(const String& variable_name)` · line 19 · [`NamedLuaRootRefreshRendersNewBackingRowsAndClearsTheDirtyBit`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs), [`NamedRootRefreshAlsoRefreshesManagedCollectionStorage`](../tests/RmlUiSharp.Tests/CollectionBindingTests.cs), [`ReadsNativeShapesAndUpdatesWritableVariables`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`OptInReadsMissingVariablesSilentlyAndRefreshesAfterBindingAndDirtying`](../tests/RmlUiSharp.Tests/DataModelTests.cs), [`NestedValueStructuresResolveNativeMembersAndReplaceTheLatestParentValues`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs) · Inventory [Available](api-inventory.md?plain=1#L114), [Available](data-inventory.md?plain=1#L13)
- [x] **Exact evidence linked** · `DataTypeRegister* GetDataTypeRegister() const` · line 103 · [`StandaloneTransformsShareExpressionRegistryAndPreserveVariantTypes`](../tests/RmlUiSharp.Tests/DataFunctionTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L120), [Partial](data-inventory.md?plain=1#L18)
- [ ] **Needs exact evidence** · `DataModelHandle GetModelHandle() const` · line 37 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L115), [Partial](data-inventory.md?plain=1#L14)
- [x] **Exact evidence linked** · `bool IsVariableDirty(const String& variable_name)` · line 18 · [`NamedLuaRootRefreshRendersNewBackingRowsAndClearsTheDirtyBit`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs), [`NamedRootRefreshAlsoRefreshesManagedCollectionStorage`](../tests/RmlUiSharp.Tests/CollectionBindingTests.cs), [`ScalarBindingsUpdateRmlAndEnforceTypes`](../tests/RmlUiSharp.Tests/DataModelTests.cs), [`NestedValueStructuresResolveNativeMembersAndReplaceTheLatestParentValues`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs) · Inventory [Available](api-inventory.md?plain=1#L114), [Available](data-inventory.md?plain=1#L13)
- [ ] **Needs exact evidence** · `bool RegisterArray()` · line 91 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L117), [Partial](data-inventory.md?plain=1#L17)
- [ ] **Needs exact evidence** · `bool RegisterCustomDataVariableDefinition(UniquePtr<VariableDefinition> definition)` · line 82 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L120), [Partial](data-inventory.md?plain=1#L18)
- [x] **Exact evidence linked** · `bool RegisterScalar(DataTypeGetFunc<T> get_func, DataTypeSetFunc<T> set_func = {})` · line 72 · [`RegisteredScalarUsesNativeVariantsAndRejectsUnsafeConversions`](../tests/RmlUiSharp.Tests/RegisteredScalarTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L120), [Partial](data-inventory.md?plain=1#L18)
- [ ] **Needs exact evidence** · `StructHandle<T> RegisterStruct()` · line 78 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L119), [Partial](data-inventory.md?plain=1#L17)
- [x] **Exact evidence linked** · `void RegisterTransformFunc(const String& name, DataTransformFunc transform_func)` · line 96 · [`TransformsLiveForTheContextAndCommandsLiveForTheirModel`](../tests/RmlUiSharp.Tests/DataFunctionTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L118), [Partial](data-inventory.md?plain=1#L16)

### `Core/DataStructHandle.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataStructHandle.h) · [data-inventory.md](data-inventory.md)

- [ ] **Needs exact evidence** · `bool RegisterMember(const String& name, MemberType Object::*member_object_ptr)` · line 29 · No exact evidence · Inventory [Partial](data-inventory.md?plain=1#L26)
- [ ] **Needs exact evidence** · `bool RegisterMember(const String& name, ReturnType (Object::*member_get_func_ptr)())` · line 45 · No exact evidence · Inventory [Partial](data-inventory.md?plain=1#L26)
- [x] **Exact evidence linked** · `bool RegisterMember(const String& name, ReturnType (Object::*member_get_func_ptr)(), void (Object::*member_set_func_ptr)(AssignType))` · line 61 · [`RegisteredSchemaReusesTypedMembersAcrossIndependentNativeModels`](../tests/RmlUiSharp.Tests/RegisteredStructureTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L26)

### `Core/DataTypeRegister.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataTypeRegister.h) · [data-inventory.md](data-inventory.md)

- [x] **Exact evidence linked** · `bool Call(const String& name, const VariantList& arguments, Variant& out_result) const` · line 18 · [`StandaloneTransformsShareExpressionRegistryAndPreserveVariantTypes`](../tests/RmlUiSharp.Tests/DataFunctionTests.cs) · Inventory [Available](data-inventory.md?plain=1#L35)
- [ ] **Needs exact evidence** · `VariableDefinition* GetDefinition()` · line 36 · No exact evidence · Inventory [Partial](data-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `inline TransformFuncRegister* GetTransformFuncRegister()` · line 109 · [`StandaloneTransformsShareExpressionRegistryAndPreserveVariantTypes`](../tests/RmlUiSharp.Tests/DataFunctionTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L38)
- [x] **Exact evidence linked** · `void Register(const String& name, DataTransformFunc transform_func)` · line 17 · [`NativeCommandArgumentsUseContextTransformsAndReadTheCurrentGeneratedRow`](../tests/RmlUiSharp.Tests/DataFunctionTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `inline bool RegisterDefinition(FamilyId id, UniquePtr<VariableDefinition> definition)` · line 29 · [`ContextDefinitionSurvivesItsRegistrarAndSharesShapeWithoutSharingSamples`](../tests/RmlUiSharp.Tests/DataListMapTests.cs), [`RegisteredScalarUsesNativeVariantsAndRejectsUnsafeConversions`](../tests/RmlUiSharp.Tests/RegisteredScalarTests.cs), [`RegistrationsAreIsolatedByContextAndReadOnlyDecodersAreExplicit`](../tests/RmlUiSharp.Tests/RegisteredScalarTests.cs), [`VectorsAndColorsRoundTripTheirExactVariants`](../tests/RmlUiSharp.Tests/RegisteredScalarVariantTests.cs), [`RegisteredMembersUseExactVariantsAndWriteTheCorrectNestedRow`](../tests/RmlUiSharp.Tests/RegisteredScalarMemberTests.cs), [`RegisteredMemberValidationAndCallbackFailuresLeaveTheBindingUsable`](../tests/RmlUiSharp.Tests/RegisteredScalarMemberTests.cs), [`RegisteredCollectionWithoutDecoderReadsButRejectsItemWrites`](../tests/RmlUiSharp.Tests/RegisteredScalarCollectionTests.cs), [`JaggedRegisteredCellsRequireAContextCodecAndHonorReadOnlyRegistration`](../tests/RmlUiSharp.Tests/JaggedRegisteredScalarTests.cs), [`ValueStructureWritesReplaceTheLatestRecordAndPreserveOtherMembers`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L36)

### `Core/DataVariable.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataVariable.h) · [data-inventory.md](data-inventory.md)

- [x] **Exact evidence linked** · `void AddMember(const String& name, UniquePtr<VariableDefinition> member)` · line 127 · [`RegisteredMembersUseExactVariantsAndWriteTheCorrectNestedRow`](../tests/RmlUiSharp.Tests/RegisteredScalarMemberTests.cs), [`ValueStructureWritesReplaceTheLatestRecordAndPreserveOtherMembers`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NestedValueStructuresResolveNativeMembersAndReplaceTheLatestParentValues`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L48)
- [x] **Exact evidence linked** · `DataVariable Child(const DataAddressEntry& address) const` · line 30 · [`NamedLuaScalarMaterializationKeepsRawValuesAndOnlyCreatesTheAddressedSlot`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs), [`RejectedBatchPreservesRowsAndReadOnlyPolicySurvivesReplacement`](../tests/RmlUiSharp.Tests/DataMapRowsTests.cs), [`NamedLuaWritesUpdateOnlyTheMaterializedLeafOfTheAddressedRoot`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs), [`NamedLuaLeafWritesFollowCachedAncestorReplacementAndPreserveDebugHooks`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs), [`ReadsNativeShapesAndUpdatesWritableVariables`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`ResolvesArrayPositionsAgainAfterCollectionChanges`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`RegisteredMembersUseExactVariantsAndWriteTheCorrectNestedRow`](../tests/RmlUiSharp.Tests/RegisteredScalarMemberTests.cs), [`RegisteredRootAndNestedCollectionsPreserveExactValuesAndObserveMembership`](../tests/RmlUiSharp.Tests/RegisteredScalarCollectionTests.cs), [`RegisteredCollectionWithoutDecoderReadsButRejectsItemWrites`](../tests/RmlUiSharp.Tests/RegisteredScalarCollectionTests.cs), [`JaggedListsExposeNativeSizesAndWriteOnlyMutableCells`](../tests/RmlUiSharp.Tests/JaggedScalarListTests.cs), [`JaggedListsRefreshBothObservableLevelsAndDetachRemovedRows`](../tests/RmlUiSharp.Tests/JaggedScalarListTests.cs), [`JaggedRegisteredCellsPreserveExactVariantsAndWriteTheSelectedRow`](../tests/RmlUiSharp.Tests/JaggedRegisteredScalarTests.cs), [`JaggedRegisteredCellsRequireAContextCodecAndHonorReadOnlyRegistration`](../tests/RmlUiSharp.Tests/JaggedRegisteredScalarTests.cs), [`ValueStructureWritesReplaceTheLatestRecordAndPreserveOtherMembers`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`ValueStructureRejectsMissingReplacementAndGuardsCallbackLifetime`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`ValueStructureCollectionResolvesCurrentRowsAndReplacesTheWholeItem`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NamedReadOnlyAddressResolvesManagedCollectionNotifications`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`PrivateModelsInRecordContainersBindAndReplaceNestedStructures`](../tests/RmlUiSharp.Tests/PrivateRecordBindingTests.cs), [`NestedValueStructuresResolveNativeMembersAndReplaceTheLatestParentValues`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NestedValueStructuresRequireCopyBackAlongTheFullPathForWrites`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NestedValueStructureWriteRejectsReplacementAfterAChangedArrayTarget`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NamedReadOnlyDefinitionSnapshotsSurviveModelReplacementWithoutEvaluatingGetters`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`NamedLuaProxyInspectionReadsExistingLeavesWithoutPopulatingTheCache`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `DataVariable Child(void* ptr, const DataAddressEntry& address) override` · lines 123, 176 · [`StructureGetterRebindsExistingAddressesAndRetiresOldNotifications`](../tests/RmlUiSharp.Tests/RegisteredStructureTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L46)
- [ ] **Needs exact evidence** · `virtual DataVariable Child(void* ptr, const DataAddressEntry& address)` · line 55 · No exact evidence · Inventory [Partial](data-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `bool Get(Variant& variant) const` · line 27 · [`RmlEventAssignmentsDistinguishEnginePointersFromEmptyVariants`](../tests/RmlUiSharp.Tests/VariantFunctionTests.cs), [`NamedLuaScalarMaterializationKeepsRawValuesAndOnlyCreatesTheAddressedSlot`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs), [`ReadsNativeShapesAndUpdatesWritableVariables`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`IntConstantsKeepTheirNativeTypeAndRejectWrites`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`ResolvesArrayPositionsAgainAfterCollectionChanges`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`RejectsNonFiniteNumbersWithoutDirtyingTheRoot`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`PreservesExactIntegerVariantsAndChecksSignedAndUnsignedBounds`](../tests/RmlUiSharp.Tests/RegisteredScalarVariantTests.cs), [`ConvertsFiniteFloatingInputsAndRejectsOverflowAndTrailingText`](../tests/RmlUiSharp.Tests/RegisteredScalarVariantTests.cs), [`VectorsAndColorsRoundTripTheirExactVariants`](../tests/RmlUiSharp.Tests/RegisteredScalarVariantTests.cs), [`RegisteredMembersUseExactVariantsAndWriteTheCorrectNestedRow`](../tests/RmlUiSharp.Tests/RegisteredScalarMemberTests.cs), [`RegisteredMemberValidationAndCallbackFailuresLeaveTheBindingUsable`](../tests/RmlUiSharp.Tests/RegisteredScalarMemberTests.cs), [`RegisteredRootAndNestedCollectionsPreserveExactValuesAndObserveMembership`](../tests/RmlUiSharp.Tests/RegisteredScalarCollectionTests.cs), [`RegisteredCollectionWithoutDecoderReadsButRejectsItemWrites`](../tests/RmlUiSharp.Tests/RegisteredScalarCollectionTests.cs), [`JaggedListsExposeNativeSizesAndWriteOnlyMutableCells`](../tests/RmlUiSharp.Tests/JaggedScalarListTests.cs), [`JaggedListsRefreshBothObservableLevelsAndDetachRemovedRows`](../tests/RmlUiSharp.Tests/JaggedScalarListTests.cs), [`JaggedRegisteredCellsPreserveExactVariantsAndWriteTheSelectedRow`](../tests/RmlUiSharp.Tests/JaggedRegisteredScalarTests.cs), [`JaggedRegisteredCellsRequireAContextCodecAndHonorReadOnlyRegistration`](../tests/RmlUiSharp.Tests/JaggedRegisteredScalarTests.cs), [`ValueStructureWritesReplaceTheLatestRecordAndPreserveOtherMembers`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`ValueStructureRejectsMissingReplacementAndGuardsCallbackLifetime`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NamedReadOnlyAddressResolvesManagedCollectionNotifications`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`PrivateModelsInRecordContainersBindAndReplaceNestedStructures`](../tests/RmlUiSharp.Tests/PrivateRecordBindingTests.cs), [`NestedValueStructuresResolveNativeMembersAndReplaceTheLatestParentValues`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NestedValueStructuresRequireCopyBackAlongTheFullPathForWrites`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NamedLuaProxyInspectionReadsExistingLeavesWithoutPopulatingTheCache`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L46)
- [ ] **Needs exact evidence** · `bool Get(void* ptr, Variant& variant) override` · lines 74, 86, 99, 173, 239 · No exact evidence · Inventory [Partial](data-inventory.md?plain=1#L46)
- [ ] **Needs exact evidence** · `virtual bool Get(void* ptr, Variant& variant)` · line 51 · No exact evidence · Inventory [Partial](data-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `RMLUICORE_API_INLINE static VariableDefinition* GetDefinition(const DataVariable& variable)` · line 283 · [`ReadsNativeShapesAndUpdatesWritableVariables`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`ResolvesArrayPositionsAgainAfterCollectionChanges`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`NamedReadOnlyAddressResolvesManagedCollectionNotifications`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`NamedReadOnlyDefinitionSnapshotsSurviveModelReplacementWithoutEvaluatingGetters`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`ReadsCurrentLuaModelVariableByExactNameAcrossRemovalAndReplacement`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L49)
- [x] **Exact evidence linked** · `StringList ReflectMemberNames() override` · lines 125, 178 · [`ValueStructureWritesReplaceTheLatestRecordAndPreserveOtherMembers`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NestedValueStructuresResolveNativeMembersAndReplaceTheLatestParentValues`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NamedReadOnlyDefinitionSnapshotsSurviveModelReplacementWithoutEvaluatingGetters`](../tests/RmlUiSharp.Tests/DataVariableTests.cs) · Inventory [Available](data-inventory.md?plain=1#L47)
- [x] **Exact evidence linked** · `virtual StringList ReflectMemberNames()` · line 57 · [`ReadsNativeShapesAndUpdatesWritableVariables`](../tests/RmlUiSharp.Tests/DataVariableTests.cs) · Inventory [Available](data-inventory.md?plain=1#L47)
- [x] **Exact evidence linked** · `bool Set(const Variant& variant)` · line 28 · [`RmlEventAssignmentsDistinguishEnginePointersFromEmptyVariants`](../tests/RmlUiSharp.Tests/VariantFunctionTests.cs), [`NamedLuaScalarMaterializationKeepsRawValuesAndOnlyCreatesTheAddressedSlot`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs), [`RejectedBatchPreservesRowsAndReadOnlyPolicySurvivesReplacement`](../tests/RmlUiSharp.Tests/DataMapRowsTests.cs), [`NamedLuaWritesUpdateOnlyTheMaterializedLeafOfTheAddressedRoot`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs), [`NamedLuaLeafWritesFollowCachedAncestorReplacementAndPreserveDebugHooks`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs), [`ReadsNativeShapesAndUpdatesWritableVariables`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`IntConstantsKeepTheirNativeTypeAndRejectWrites`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`RejectsNonFiniteNumbersWithoutDirtyingTheRoot`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`PreservesExactIntegerVariantsAndChecksSignedAndUnsignedBounds`](../tests/RmlUiSharp.Tests/RegisteredScalarVariantTests.cs), [`ConvertsFiniteFloatingInputsAndRejectsOverflowAndTrailingText`](../tests/RmlUiSharp.Tests/RegisteredScalarVariantTests.cs), [`VectorsAndColorsRoundTripTheirExactVariants`](../tests/RmlUiSharp.Tests/RegisteredScalarVariantTests.cs), [`RegisteredMembersUseExactVariantsAndWriteTheCorrectNestedRow`](../tests/RmlUiSharp.Tests/RegisteredScalarMemberTests.cs), [`RegisteredMemberValidationAndCallbackFailuresLeaveTheBindingUsable`](../tests/RmlUiSharp.Tests/RegisteredScalarMemberTests.cs), [`RegisteredRootAndNestedCollectionsPreserveExactValuesAndObserveMembership`](../tests/RmlUiSharp.Tests/RegisteredScalarCollectionTests.cs), [`RegisteredCollectionWithoutDecoderReadsButRejectsItemWrites`](../tests/RmlUiSharp.Tests/RegisteredScalarCollectionTests.cs), [`JaggedListsExposeNativeSizesAndWriteOnlyMutableCells`](../tests/RmlUiSharp.Tests/JaggedScalarListTests.cs), [`JaggedRegisteredCellsPreserveExactVariantsAndWriteTheSelectedRow`](../tests/RmlUiSharp.Tests/JaggedRegisteredScalarTests.cs), [`JaggedRegisteredCellsRequireAContextCodecAndHonorReadOnlyRegistration`](../tests/RmlUiSharp.Tests/JaggedRegisteredScalarTests.cs), [`ValueStructureWritesReplaceTheLatestRecordAndPreserveOtherMembers`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`ValueStructureRejectsMissingReplacementAndGuardsCallbackLifetime`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`FailedRegisteredMemberWriteDiscardsDeferredEventsFromThatDispatch`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`ValueStructureCollectionResolvesCurrentRowsAndReplacesTheWholeItem`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`PrivateModelsInRecordContainersBindAndReplaceNestedStructures`](../tests/RmlUiSharp.Tests/PrivateRecordBindingTests.cs), [`NestedValueStructuresResolveNativeMembersAndReplaceTheLatestParentValues`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NestedValueStructuresRequireCopyBackAlongTheFullPathForWrites`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NestedValueStructureWriteRejectsReplacementAfterAChangedArrayTarget`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NamedWritesReachLuaStorageAndDirtyNativeDataViews`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs), [`NamedLuaWritePreservesTheUserDebugHookWithoutInvokingIt`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs), [`MixedModelWritesDispatchByTheResolvedVariableDefinition`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L46)
- [ ] **Needs exact evidence** · `bool Set(void* ptr, const Variant& variant) override` · lines 79, 87, 106, 174, 254 · No exact evidence · Inventory [Partial](data-inventory.md?plain=1#L46)
- [ ] **Needs exact evidence** · `virtual bool Set(void* ptr, const Variant& variant)` · line 52 · No exact evidence · Inventory [Partial](data-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `int Size() const` · line 29 · [`RejectedBatchPreservesRowsAndReadOnlyPolicySurvivesReplacement`](../tests/RmlUiSharp.Tests/DataMapRowsTests.cs), [`ResolvesArrayPositionsAgainAfterCollectionChanges`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`RegisteredRootAndNestedCollectionsPreserveExactValuesAndObserveMembership`](../tests/RmlUiSharp.Tests/RegisteredScalarCollectionTests.cs), [`JaggedListsExposeNativeSizesAndWriteOnlyMutableCells`](../tests/RmlUiSharp.Tests/JaggedScalarListTests.cs), [`JaggedListsRefreshBothObservableLevelsAndDetachRemovedRows`](../tests/RmlUiSharp.Tests/JaggedScalarListTests.cs), [`JaggedRegisteredCellsPreserveExactVariantsAndWriteTheSelectedRow`](../tests/RmlUiSharp.Tests/JaggedRegisteredScalarTests.cs), [`ValueStructureCollectionResolvesCurrentRowsAndReplacesTheWholeItem`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NamedReadOnlyAddressResolvesManagedCollectionNotifications`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`NamedReadOnlyDefinitionSnapshotsSurviveModelReplacementWithoutEvaluatingGetters`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`ReadsCurrentLuaModelVariableByExactNameAcrossRemovalAndReplacement`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`NamedLuaProxyInspectionReadsExistingLeavesWithoutPopulatingTheCache`](../tests/RmlUiSharp.Extensions.Tests/LuaNamedVariableTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L46)
- [ ] **Needs exact evidence** · `int Size(void* ptr) override` · lines 140, 175 · No exact evidence · Inventory [Partial](data-inventory.md?plain=1#L46)
- [ ] **Needs exact evidence** · `virtual int Size(void* ptr)` · line 54 · No exact evidence · Inventory [Partial](data-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `DataVariableType Type() const` · lines 31, 49 · [`RootKindSnapshotsReadNativeShapesWithoutEvaluatingBindings`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`ContextSnapshotsNativeRootKindsForModelsOpenedFromLua`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`JaggedListsExposeNativeSizesAndWriteOnlyMutableCells`](../tests/RmlUiSharp.Tests/JaggedScalarListTests.cs), [`ValueStructureWritesReplaceTheLatestRecordAndPreserveOtherMembers`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NamedReadOnlyAddressResolvesManagedCollectionNotifications`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`NestedValueStructuresResolveNativeMembersAndReplaceTheLatestParentValues`](../tests/RmlUiSharp.Tests/ValueStructureTests.cs), [`NamedReadOnlyDefinitionSnapshotsSurviveModelReplacementWithoutEvaluatingGetters`](../tests/RmlUiSharp.Tests/DataVariableTests.cs), [`ReadsCurrentLuaModelVariableByExactNameAcrossRemovalAndReplacement`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L46)

### `Core/Debug.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Debug.h) · [foundation-inventory.md](foundation-inventory.md)

- [x] **Exact evidence linked** · `bool RMLUICORE_API Assert(const char* message, const char* file, int line)` · line 40 · [`ReportAssertionReturnsTheLoggerDecisionAndPreservesTheFullSite`](../tests/RmlUiSharp.Tests/LogTests.cs), [`AssertionCallbackFailurePropagatesWithoutPoisoningTheNextReport`](../tests/RmlUiSharp.Tests/LogTests.cs) · Inventory [Available](foundation-inventory.md?plain=1#L41)

### `Core/Decorator.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Decorator.h) · [effect-inventory.md](effect-inventory.md)

- [x] **Exact evidence linked** · `virtual DecoratorDataHandle GenerateElementData(Element* element, BoxArea paint_area) const = 0` · line 32 · [`FrameCallbackReusesCachedGeometryAndRestoresStateBeforeDefaultReplay`](../tests/RmlUiSharp.Tests/DecoratorFrameTests.cs), [`ElementDataFollowsNativePaintBoxesAcrossRenderManagersAndFailedRegeneration`](../tests/RmlUiSharp.Tests/DecoratorFrameTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L13)
- [x] **Exact evidence linked** · `RenderManager& GetRenderManager() const` · line 96 · [`FactoryManagerMatchesItsContextAndSharesTheNativeFileCache`](../tests/RmlUiSharp.Tests/DecoratorResourceTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L17)
- [ ] **Needs exact evidence** · `const Sprite* GetSprite(const String& name) const` · line 89 · No exact evidence · Inventory [Partial](effect-inventory.md?plain=1#L15)
- [x] **Exact evidence linked** · `Texture GetTexture(const String& filename) const` · line 93 · [`FactoryManagerMatchesItsContextAndSharesTheNativeFileCache`](../tests/RmlUiSharp.Tests/DecoratorResourceTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L16)
- [ ] **Needs exact evidence** · `virtual SharedPtr<Decorator> InstanceDecorator(const String& name, const PropertyDictionary& properties, const DecoratorInstancerInterface& instancer_interface) = 0` · line 78 · No exact evidence · Inventory [Available](effect-inventory.md?plain=1#L14)
- [x] **Exact evidence linked** · `virtual void ReleaseElementData(DecoratorDataHandle element_data) const = 0` · line 35 · [`FrameCallbackReusesCachedGeometryAndRestoresStateBeforeDefaultReplay`](../tests/RmlUiSharp.Tests/DecoratorFrameTests.cs), [`ElementDataFollowsNativePaintBoxesAcrossRenderManagersAndFailedRegeneration`](../tests/RmlUiSharp.Tests/DecoratorFrameTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L13)
- [x] **Exact evidence linked** · `virtual void RenderElement(Element* element, DecoratorDataHandle element_data) const = 0` · line 40 · [`FrameCallbackReusesCachedGeometryAndRestoresStateBeforeDefaultReplay`](../tests/RmlUiSharp.Tests/DecoratorFrameTests.cs), [`ElementDataFollowsNativePaintBoxesAcrossRenderManagersAndFailedRegeneration`](../tests/RmlUiSharp.Tests/DecoratorFrameTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L13)

### `Core/Dictionary.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Dictionary.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Needs exact evidence** · `inline T Get(const Dictionary& dictionary, const String& key, const T& default_value)` · line 23 · No exact evidence
- [ ] **Needs exact evidence** · `inline Variant* GetIf(Dictionary& dictionary, const String& key)` · line 8 · No exact evidence
- [ ] **Needs exact evidence** · `inline const Variant* GetIf(const Dictionary& dictionary, const String& key)` · line 15 · No exact evidence

### `Core/EffectSpecification.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/EffectSpecification.h) · [effect-inventory.md](effect-inventory.md)

- [x] **Exact evidence linked** · `const PropertySpecification& GetPropertySpecification() const` · line 19 · [`NativeEffectShorthandsUseTheirOwnLonghandIds`](../tests/RmlUiSharp.Tests/LocalShorthandTraversalTests.cs), [`BuiltInEffectDictionariesUseTheirOwnLocalSpecification`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L59)

### `Core/Element.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Element.h) · [api-inventory.md](api-inventory.md)

- [x] **Exact evidence linked** · `bool AddAnimationKey(PropertyId id, const Property& target_value, float duration, Tween tween = Tween{})` · line 251 · [`RetainedDictionaryValuesRemainValidAnimationEndpointsAfterDictionaryDisposal`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L83)
- [ ] **Needs exact evidence** · `bool AddAnimationKey(const String& property_name, const Property& target_value, float duration, Tween tween = Tween{})` · line 250 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L83)
- [ ] **Needs exact evidence** · `void AddBox(const Box& box, Vector2f offset)` · line 122 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L74)
- [x] **Exact evidence linked** · `void AddEventListener(EventId id, EventListener* listener, bool in_capture_phase = false)` · line 475 · [`ListensByRegisteredIdAndSharesExistingPropagationAndDisposal`](../tests/RmlUiSharp.Tests/EventIdDispatchTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L99)
- [ ] **Needs exact evidence** · `void AddEventListener(const String& event, EventListener* listener, bool in_capture_phase = false)` · line 471 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L99)
- [x] **Exact evidence linked** · `bool Animate(PropertyId id, const Property& target_value, float duration, Tween tween = Tween{}, int num_iterations = 1, bool alternate_direction = true, float delay = 0.0f, const Property* start_value = nullptr)` · line 244 · [`RetainedDictionaryValuesRemainValidAnimationEndpointsAfterDictionaryDisposal`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L83)
- [ ] **Needs exact evidence** · `bool Animate(const String& property_name, const Property& target_value, float duration, Tween tween = Tween{}, int num_iterations = 1, bool alternate_direction = true, float delay = 0.0f, const Property* start_value = nullptr)` · line 242 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L83)
- [x] **Exact evidence linked** · `Element* AppendChild(ElementPtr element, bool dom_element = true)` · line 509 · [`FreshDetachedLeavesBindOnlyWhenInsertedIntoTheDestination`](../tests/RmlUiSharp.Tests/CrossContextAdoptionTests.cs), [`AdoptionLeavesTheDestinationModelAloneUntilInsertion`](../tests/RmlUiSharp.Tests/CrossContextAdoptionTests.cs), [`HitTestingDoesNotTransferOwnershipOfScrollbarParts`](../tests/RmlUiSharp.Tests/ScrollingTests.cs), [`LuaEventListenersResolveTheCurrentDocumentAfterSubtreeDetachment`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`AdoptionKeepsExistingAliasesAndSubscriptionsAliveAfterSourceClose`](../tests/RmlUiSharp.Tests/DomAdoptionTests.cs), [`AdoptedEffectsResolveUnchangedInlineImageAgainstTheNewDocument`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaAdoptionEffectsTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L68)
- [x] **Exact evidence linked** · `bool ArePseudoClassesSet(const StringList& pseudo_classes) const` · line 274 · [`PseudoClassesAreSnapshotsAndAllNamesAreValidated`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](api-inventory.md?plain=1#L85)
- [ ] **Needs exact evidence** · `void Blur()` · line 461 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L98)
- [ ] **Needs exact evidence** · `void Click()` · line 463 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L98)
- [x] **Exact evidence linked** · `ElementPtr Clone() const` · line 57 · [`InsertReplaceCloneAndDetachedConvenienceMethodsPreserveOwnership`](../tests/RmlUiSharp.Tests/TreeTests.cs), [`ReplacementKeepsExistingElementsAndDirectClonesOnTheirOriginalFactory`](../tests/RmlUiSharp.Tests/CustomElementTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L68)
- [x] **Exact evidence linked** · `Element* Closest(const String& selectors) const` · line 415 · [`ClosestStartsAtTheParentWhileScopedQueriesVisitDescendantsInTreeOrder`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L95)
- [x] **Exact evidence linked** · `bool Contains(Element* element) const` · line 557 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L103)
- [x] **Exact evidence linked** · `bool DispatchEvent(EventId id, const Dictionary& parameters)` · line 491 · [`RootDispatchPreservesNativeCancellationAndSkipsDocumentChildren`](../tests/RmlUiSharp.Tests/ContextRootDispatchTests.cs), [`DispatchesTypedParametersByRegisteredIdAndRejectsUnregisteredIds`](../tests/RmlUiSharp.Tests/EventIdDispatchTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L99)
- [x] **Exact evidence linked** · `bool DispatchEvent(const String& type, const Dictionary& parameters)` · line 487 · [`DispatchesTypedParametersToTheContextRootWithoutDocuments`](../tests/RmlUiSharp.Tests/ContextRootDispatchTests.cs), [`TargetDestructionEndsDispatchAndPreservesEarlierSnapshots`](../tests/RmlUiSharp.Extensions.Tests/LuaEventLifetimeTests.cs), [`LuaEventListenersResolveTheCurrentDocumentAfterSubtreeDetachment`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`PropagationOverridesApplyToOneDispatchWhileCaptureStillRuns`](../tests/RmlUiSharp.Tests/EventDispatchOverrideTests.cs), [`OverriddenClickKeepsTheNativeCheckboxDefaultAction`](../tests/RmlUiSharp.Tests/EventDispatchOverrideTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L99)
- [x] **Exact evidence linked** · `bool DispatchEvent(const String& type, const Dictionary& parameters, bool interruptible, bool bubbles = true)` · line 489 · [`RootDispatchPreservesNativeCancellationAndSkipsDocumentChildren`](../tests/RmlUiSharp.Tests/ContextRootDispatchTests.cs), [`PropagationOverridesApplyToOneDispatchWhileCaptureStillRuns`](../tests/RmlUiSharp.Tests/EventDispatchOverrideTests.cs), [`OverriddenClickKeepsTheNativeCheckboxDefaultAction`](../tests/RmlUiSharp.Tests/EventDispatchOverrideTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L99)
- [ ] **Needs exact evidence** · `bool Focus(bool focus_visible = false)` · line 459 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L98)
- [x] **Exact evidence linked** · `float GetAbsoluteLeft()` · line 345 · [`ReadsNativeRootIdentityAndLiveViewportBounds`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L91)
- [ ] **Needs exact evidence** · `Vector2f GetAbsoluteOffset(BoxArea area = BoxArea::Content)` · line 102 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L72)
- [x] **Exact evidence linked** · `float GetAbsoluteTop()` · line 348 · [`ReadsNativeRootIdentityAndLiveViewportBounds`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L91)
- [x] **Exact evidence linked** · `StringList GetActivePseudoClasses() const` · line 277 · [`PseudoClassesAreSnapshotsAndAllNamesAreValidated`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](api-inventory.md?plain=1#L85)
- [x] **Exact evidence linked** · `String GetAddress(bool include_pseudo_classes = false, bool include_parents = true) const` · line 86 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L70)
- [x] **Exact evidence linked** · `T GetAttribute(const String& name, const T& default_value) const` · line 298 · [`TypedAndBulkValuesRoundTripAsIndependentSnapshots`](../tests/RmlUiSharp.Tests/ElementAttributeTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L86)
- [ ] **Needs exact evidence** · `Variant* GetAttribute(const String& name)` · line 291 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L86)
- [x] **Exact evidence linked** · `const Variant* GetAttribute(const String& name) const` · line 293 · [`ReadsLiveEndpointClassesAndCopiesStoredAttributesDuringDispatch`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L86)
- [x] **Exact evidence linked** · `const ElementAttributes& GetAttributes() const` · line 311 · [`TypedAndBulkValuesRoundTripAsIndependentSnapshots`](../tests/RmlUiSharp.Tests/ElementAttributeTests.cs), [`ImportRetainsExactDomDataAcrossContextAndSourceDisposal`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`LuaElementProxiesReadLiveSnapshotValuesAndExpireWithTheDocument`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L88)
- [x] **Exact evidence linked** · `virtual float GetBaseline() const` · line 142 · [`CustomBaselineAlignsInlineSiblingsFromTheBottomMarginEdge`](../tests/RmlUiSharp.Tests/CustomElementTests.cs), [`CustomBaselineFallsBackToNativeLayoutAndRecoversAfterCallbackErrors`](../tests/RmlUiSharp.Tests/CustomElementTests.cs) · Inventory [Available](api-inventory.md?plain=1#L76)
- [ ] **Needs exact evidence** · `const Box& GetBox()` · line 125 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L74)
- [ ] **Needs exact evidence** · `const Box& GetBox(int index, Vector2f& offset)` · line 130 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L74)
- [x] **Exact evidence linked** · `Element* GetChild(int index) const` · line 433 · [`InsertReplaceCloneAndDetachedConvenienceMethodsPreserveOwnership`](../tests/RmlUiSharp.Tests/TreeTests.cs), [`SnapshotsDomAndRetainedChildrenInNativeOrderWithoutBorrowingThem`](../tests/RmlUiSharp.Tests/ElementChildSnapshotTests.cs), [`ImportRetainsExactDomDataAcrossContextAndSourceDisposal`](../tests/RmlUiSharp.Tests/DomImportTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L95)
- [x] **Exact evidence linked** · `String GetClassNames() const` · line 75 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L70)
- [ ] **Needs exact evidence** · `float GetClientHeight()` · line 363 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L92)
- [ ] **Needs exact evidence** · `float GetClientLeft()` · line 353 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L92)
- [ ] **Needs exact evidence** · `float GetClientTop()` · line 357 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L92)
- [ ] **Needs exact evidence** · `float GetClientWidth()` · line 360 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L92)
- [ ] **Needs exact evidence** · `BoxArea GetClipArea() const` · line 109 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L73)
- [ ] **Needs exact evidence** · `Element* GetClosestScrollableContainer()` · line 574 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L103)
- [x] **Exact evidence linked** · `const ComputedValues& GetComputedValues() const` · line 591 · [`InheritedVariableUpdatesRecomputeFontMetricsBeforeRelativeDependents`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs), [`RemovingAndRestoringAnInheritedFontShorthandUpdatesRelativeLengths`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L106)
- [ ] **Needs exact evidence** · `Vector2f GetContainingBlock()` · line 223 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L76)
- [x] **Exact evidence linked** · `Context* GetContext() const` · line 323 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L87)
- [ ] **Internal** · `DataModel* GetDataModel() const` · line 578 · No exact evidence · Inventory [Internal](api-inventory.md?plain=1#L105) · Internal. The pinned header groups these under Internal Functions. RmlUi owns the returned objects and can update or release them during dispatch, layout, rendering and document teardown. Managed subscriptions, scrolling, projection, and data binding expose the related behavior.
- [ ] **Needs exact evidence** · `Style::Display GetDisplay()` · line 229 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L82)
- [ ] **Internal** · `ElementBackgroundBorder* GetElementBackgroundBorder() const` · line 570 · No exact evidence · Inventory [Internal](api-inventory.md?plain=1#L105) · Internal. The pinned header groups these under Internal Functions. RmlUi owns the returned objects and can update or release them during dispatch, layout, rendering and document teardown. Managed subscriptions, scrolling, projection, and data binding expose the related behavior.
- [x] **Exact evidence linked** · `Element* GetElementById(const String& id)` · line 531 · [`LiteralIdsAndDensityUseNativeSubtreeAndContextRules`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](api-inventory.md?plain=1#L101)
- [ ] **Internal** · `ElementScroll* GetElementScroll() const` · line 572 · No exact evidence · Inventory [Internal](api-inventory.md?plain=1#L105) · Internal. The pinned header groups these under Internal Functions. RmlUi owns the returned objects and can update or release them during dispatch, layout, rendering and document teardown. Managed subscriptions, scrolling, projection, and data binding expose the related behavior.
- [x] **Exact evidence linked** · `void GetElementsByClassName(ElementList& elements, const String& class_name)` · line 539 · [`DirectQueriesUseExactNamesAndBreadthFirstDescendants`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](api-inventory.md?plain=1#L102)
- [x] **Exact evidence linked** · `void GetElementsByTagName(ElementList& elements, const String& tag)` · line 535 · [`DirectQueriesUseExactNamesAndBreadthFirstDescendants`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](api-inventory.md?plain=1#L102)
- [ ] **Internal** · `EventDispatcher* GetEventDispatcher() const` · line 566 · No exact evidence · Inventory [Internal](api-inventory.md?plain=1#L105) · Internal. The pinned header groups these under Internal Functions. RmlUi owns the returned objects and can update or release them during dispatch, layout, rendering and document teardown. Managed subscriptions, scrolling, projection, and data binding expose the related behavior.
- [ ] **Needs exact evidence** · `String GetEventDispatcherSummary() const` · line 568 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L103)
- [x] **Exact evidence linked** · `Element* GetFirstChild() const` · line 426 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L96)
- [ ] **Needs exact evidence** · `Style::Float GetFloat()` · line 227 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L82)
- [x] **Exact evidence linked** · `Element* GetFocusLeafNode()` · line 319 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L87)
- [ ] **Needs exact evidence** · `FontFaceHandle GetFontFaceHandle() const` · line 168 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L75)
- [x] **Exact evidence linked** · `const String& GetId() const` · line 338 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs), [`ReadsNativeRootIdentityAndLiveViewportBounds`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs), [`SnapshotsDomAndRetainedChildrenInNativeOrderWithoutBorrowingThem`](../tests/RmlUiSharp.Tests/ElementChildSnapshotTests.cs) · Inventory [Available](api-inventory.md?plain=1#L90)
- [ ] **Needs exact evidence** · `String GetInnerRML() const` · line 445 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L97)
- [ ] **Needs exact evidence** · `virtual void GetInnerRML(String& content) const` · line 442 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L97)
- [ ] **Needs exact evidence** · `virtual bool GetIntrinsicDimensions(Vector2f& dimensions, float& ratio)` · line 148 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L77)
- [x] **Exact evidence linked** · `Element* GetLastChild() const` · line 429 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L96)
- [ ] **Needs exact evidence** · `float GetLineHeight()` · line 231 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L76)
- [x] **Exact evidence linked** · `const Property* GetLocalProperty(PropertyId id)` · line 205 · [`RetainedStylePropertiesPreserveTheNativeValueAndSourceAfterDocumentDisposal`](../tests/RmlUiSharp.Tests/ElementStyleViewTests.cs), [`InlineStyleIdsSupportNativeLonghandsShorthandsAndCustomProperties`](../tests/RmlUiSharp.Tests/StyleSpecificationTests.cs), [`AppliesNativeDeclarationsAndRetainsConcreteValuesWithoutReparsing`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`EscapedSelectorsMatchLiteralPunctuationInRulesAndDomQueries`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `const Property* GetLocalProperty(const String& name)` · line 204 · [`LuaElementProxiesReadLiveSnapshotValuesAndExpireWithTheDocument`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L80)
- [ ] **Needs exact evidence** · `const PropertyMap& GetLocalStyleProperties()` · line 208 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L81)
- [ ] **Needs exact evidence** · `Element* GetNextSibling() const` · line 419 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L95)
- [x] **Exact evidence linked** · `int GetNumAttributes() const` · line 314 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L87)
- [ ] **Needs exact evidence** · `int GetNumBoxes()` · line 138 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L74)
- [x] **Exact evidence linked** · `int GetNumChildren(bool include_non_dom_elements = false) const` · line 438 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs), [`ReadsNativeRootIdentityAndLiveViewportBounds`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs), [`TraversesDocumentsInNativeOrderAndTracksTheirLifetimes`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs), [`SnapshotsDomAndRetainedChildrenInNativeOrderWithoutBorrowingThem`](../tests/RmlUiSharp.Tests/ElementChildSnapshotTests.cs), [`ImportRetainsExactDomDataAcrossContextAndSourceDisposal`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`ImportChecksAncestorEdgesAboveNestedDocuments`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`LuaElementProxiesReadLiveSnapshotValuesAndExpireWithTheDocument`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L95)
- [x] **Exact evidence linked** · `float GetOffsetHeight()` · line 379 · [`ReadsNativeRootIdentityAndLiveViewportBounds`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L91)
- [ ] **Needs exact evidence** · `float GetOffsetLeft()` · line 370 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L92)
- [ ] **Needs exact evidence** · `Element* GetOffsetParent()` · line 367 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L92)
- [ ] **Needs exact evidence** · `float GetOffsetTop()` · line 373 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L92)
- [x] **Exact evidence linked** · `float GetOffsetWidth()` · line 376 · [`ReadsNativeRootIdentityAndLiveViewportBounds`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L91)
- [x] **Exact evidence linked** · `ElementDocument* GetOwnerDocument() const` · line 406 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs), [`LuaEventListenersResolveTheCurrentDocumentAfterSubtreeDetachment`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`AdoptionKeepsExistingAliasesAndSubscriptionsAliveAfterSourceClose`](../tests/RmlUiSharp.Tests/DomAdoptionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L87)
- [x] **Exact evidence linked** · `Element* GetParentNode() const` · line 410 · [`ImportChecksAncestorEdgesAboveNestedDocuments`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`ReadsLiveAncestryThroughUntrackedElementsToTheContextRoot`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`DetachedSubtreeAncestorsStopAtTheirOwnTopmostElement`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L95)
- [ ] **Needs exact evidence** · `Style::Position GetPosition()` · line 225 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L82)
- [ ] **Needs exact evidence** · `Element* GetPreviousSibling() const` · line 422 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L95)
- [ ] **Needs exact evidence** · `T GetProperty(const String& name)` · line 199 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L79)
- [x] **Exact evidence linked** · `const Property* GetProperty(PropertyId id)` · line 194 · [`RetainedStylePropertiesPreserveTheNativeValueAndSourceAfterDocumentDisposal`](../tests/RmlUiSharp.Tests/ElementStyleViewTests.cs), [`AppliesNativeDeclarationsAndRetainsConcreteValuesWithoutReparsing`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L79)
- [ ] **Needs exact evidence** · `const Property* GetProperty(const String& name)` · line 193 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L79)
- [ ] **Needs exact evidence** · `Vector2f GetRelativeOffset(BoxArea area = BoxArea::Content)` · line 97 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L72)
- [ ] **Needs exact evidence** · `RenderBox GetRenderBox(BoxArea fill_area = BoxArea::Padding, int index = 0)` · line 135 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L74)
- [x] **Exact evidence linked** · `RenderManager* GetRenderManager() const` · line 326 · [`ElementManagerFollowsNativeAttachment`](../tests/RmlUiSharp.Tests/RenderManagerTests.cs) · Inventory [Available](api-inventory.md?plain=1#L89)
- [ ] **Needs exact evidence** · `float GetScrollHeight()` · line 398 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L92)
- [x] **Exact evidence linked** · `float GetScrollLeft()` · line 383 · [`IndependentScrollAxesClampAndDispatchOnlyWhenChanged`](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · Inventory [Available](api-inventory.md?plain=1#L94)
- [x] **Exact evidence linked** · `float GetScrollTop()` · line 389 · [`IndependentScrollAxesClampAndDispatchOnlyWhenChanged`](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · Inventory [Available](api-inventory.md?plain=1#L94)
- [ ] **Needs exact evidence** · `float GetScrollWidth()` · line 395 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L92)
- [x] **Exact evidence linked** · `ElementStyle* GetStyle() const` · line 402 · [`SpecifiedAndResolvedDeclarationsAreDistinctAndInlineCopiesAreIndependent`](../tests/RmlUiSharp.Tests/ElementStyleViewTests.cs), [`RelativeLengthsUseNativeLayoutAndDirtyStateFollowsUpdates`](../tests/RmlUiSharp.Tests/ElementStyleViewTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L93)
- [ ] **Needs exact evidence** · `virtual const StyleSheet* GetStyleSheet() const` · line 80 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L71)
- [x] **Exact evidence linked** · `const String& GetTagName() const` · line 334 · [`ReadsNativeRootIdentityAndLiveViewportBounds`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs), [`SnapshotsDomAndRetainedChildrenInNativeOrderWithoutBorrowingThem`](../tests/RmlUiSharp.Tests/ElementChildSnapshotTests.cs), [`EndpointTagAndFocusPseudoClassReflectEachDispatch`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs) · Inventory [Available](api-inventory.md?plain=1#L90)
- [ ] **Internal** · `const TransformState* GetTransformState() const noexcept` · line 576 · No exact evidence · Inventory [Internal](api-inventory.md?plain=1#L105) · Internal. The pinned header groups these under Internal Functions. RmlUi owns the returned objects and can update or release them during dispatch, layout, rendering and document teardown. Managed subscriptions, scrolling, projection, and data binding expose the related behavior.
- [ ] **Needs exact evidence** · `float GetZIndex() const` · line 164 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L76)
- [x] **Exact evidence linked** · `bool HasAttribute(const String& name) const` · line 302 · [`BulkValidationIsAtomicAndIdAndClassUpdateNormally`](../tests/RmlUiSharp.Tests/ElementAttributeTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L86)
- [x] **Exact evidence linked** · `bool HasChildNodes() const` · line 526 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L96)
- [x] **Exact evidence linked** · `Element* InsertBefore(ElementPtr element, Element* adjacent_element)` · line 514 · [`InsertReplaceCloneAndDetachedConvenienceMethodsPreserveOwnership`](../tests/RmlUiSharp.Tests/TreeTests.cs), [`DataForRepairsMissingIndicesAndLeavesDetachedAndReparentedRowsAlone`](../tests/RmlUiSharp.Tests/StructuralDataViewTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L68)
- [x] **Exact evidence linked** · `bool IsClassSet(const String& class_name) const` · line 69 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs), [`ReadsLiveEndpointClassesAndCopiesStoredAttributesDuringDispatch`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs) · Inventory [Available](api-inventory.md?plain=1#L69)
- [x] **Exact evidence linked** · `virtual bool IsPointWithinElement(Vector2f point)` · line 156 · [`CustomHitTestReceivesProjectedBorderCoordinatesAndUsesNativePointerRules`](../tests/RmlUiSharp.Tests/CustomElementTests.cs), [`CustomHitTestCanDeferToNativeBoundsAndRecoversAfterCallbackErrors`](../tests/RmlUiSharp.Tests/CustomElementTests.cs), [`FailingHitTestCannotQueueHoverOrClickForTheRejectedShape`](../tests/RmlUiSharp.Tests/CustomElementTests.cs) · Inventory [Available](api-inventory.md?plain=1#L77)
- [x] **Exact evidence linked** · `bool IsPseudoClassSet(const String& pseudo_class) const` · line 270 · [`EndpointTagAndFocusPseudoClassReflectEachDispatch`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`TextInputsStylePlaceholdersWithoutChangingTheControlValue`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs), [`ReadsLiveEndpointClassesAndCopiesStoredAttributesDuringDispatch`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs) · Inventory [Available](api-inventory.md?plain=1#L84)
- [ ] **Needs exact evidence** · `bool IsReplaced()` · line 151 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L77)
- [ ] **Needs exact evidence** · `bool IsVisible(bool include_ancestors = false) const` · line 161 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L78)
- [ ] **Needs exact evidence** · `PropertiesIteratorView IterateLocalProperties(Element* filter_inherited_by) const` · line 257 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L81)
- [x] **Exact evidence linked** · `bool Matches(const String& selector)` · line 553 · [`TextInputsStylePlaceholdersWithoutChangingTheControlValue`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs), [`EscapedSelectorsMatchLiteralPunctuationInRulesAndDomQueries`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs), [`ClosestStartsAtTheParentWhileScopedQueriesVisitDescendantsInTreeOrder`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](api-inventory.md?plain=1#L101)
- [x] **Exact evidence linked** · `virtual void ProcessDefaultAction(Event& event)` · line 588 · [`FocusPolicyIsPerInstanceAndKeepsListenersAndPostObserver`](../tests/RmlUiSharp.Tests/CustomElementDefaultActionTests.cs), [`OverriddenClickKeepsTheNativeCheckboxDefaultAction`](../tests/RmlUiSharp.Tests/EventDispatchOverrideTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L104)
- [x] **Exact evidence linked** · `bool Project(Vector2f& point) const noexcept` · line 236 · [`SyntheticProjectionUsesCurrentTransformAndRetainsScreenCoordinates`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L77)
- [x] **Exact evidence linked** · `Element* QuerySelector(const String& selector)` · line 544 · [`TraversesDocumentsInNativeOrderAndTracksTheirLifetimes`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs), [`EscapedSelectorsMatchLiteralPunctuationInRulesAndDomQueries`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs), [`ClosestStartsAtTheParentWhileScopedQueriesVisitDescendantsInTreeOrder`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](api-inventory.md?plain=1#L101)
- [x] **Exact evidence linked** · `void QuerySelectorAll(ElementList& elements, const String& selector)` · line 549 · [`TraversesDocumentsInNativeOrderAndTracksTheirLifetimes`](../tests/RmlUiSharp.Tests/ContextRootElementTests.cs), [`EscapedSelectorsMatchLiteralPunctuationInRulesAndDomQueries`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs), [`ClosestStartsAtTheParentWhileScopedQueriesVisitDescendantsInTreeOrder`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](api-inventory.md?plain=1#L101)
- [x] **Exact evidence linked** · `void RemoveAttribute(const String& name)` · line 305 · [`RemovingTextAttributesReflowsAndRendersWithInheritedShaping`](../tests/RmlUiSharp.Tests/FontTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L86)
- [x] **Exact evidence linked** · `ElementPtr RemoveChild(Element* element)` · line 523 · [`HitTestingDoesNotTransferOwnershipOfScrollbarParts`](../tests/RmlUiSharp.Tests/ScrollingTests.cs), [`DetachingNestedDocumentClearsHoveredElementAndDispatchesMouseout`](../tests/RmlUiSharp.Tests/NestedHoverLifetimeTests.cs), [`LuaEventListenersResolveTheCurrentDocumentAfterSubtreeDetachment`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`DataForRepairsMissingIndicesAndLeavesDetachedAndReparentedRowsAlone`](../tests/RmlUiSharp.Tests/StructuralDataViewTests.cs), [`AdoptionKeepsExistingAliasesAndSubscriptionsAliveAfterSourceClose`](../tests/RmlUiSharp.Tests/DomAdoptionTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L68)
- [x] **Exact evidence linked** · `void RemoveEventListener(EventId id, EventListener* listener, bool in_capture_phase = false)` · line 482 · [`ListensByRegisteredIdAndSharesExistingPropagationAndDisposal`](../tests/RmlUiSharp.Tests/EventIdDispatchTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L99)
- [ ] **Needs exact evidence** · `void RemoveEventListener(const String& event, EventListener* listener, bool in_capture_phase = false)` · line 480 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L99)
- [x] **Exact evidence linked** · `void RemoveProperty(PropertyId id)` · line 186 · [`AppliesNativeDeclarationsAndRetainsConcreteValuesWithoutReparsing`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L79)
- [ ] **Needs exact evidence** · `void RemoveProperty(const String& name)` · line 185 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L79)
- [x] **Exact evidence linked** · `ElementPtr ReplaceChild(ElementPtr inserted_element, Element* replaced_element)` · line 519 · [`HitTestingDoesNotTransferOwnershipOfScrollbarParts`](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L68)
- [ ] **Needs exact evidence** · `float ResolveLength(NumericValue value)` · line 214 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L82)
- [x] **Exact evidence linked** · `float ResolveNumericValue(NumericValue value, float base_value)` · line 220 · [`FilterCallbacksResolveTypedRelativeValuesAgainstElementDimensions`](../tests/RmlUiSharp.Tests/CustomFilterTests.cs) · Inventory [Available](api-inventory.md?plain=1#L82)
- [ ] **Needs exact evidence** · `void ScrollIntoView(ScrollIntoViewOptions options)` · line 495 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L100)
- [ ] **Needs exact evidence** · `void ScrollIntoView(bool align_with_top = true)` · line 499 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L100)
- [ ] **Needs exact evidence** · `void ScrollTo(Vector2f offset, ScrollBehavior behavior = ScrollBehavior::Instant)` · line 504 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L100)
- [x] **Exact evidence linked** · `void SetAttribute(const String& name, const T& value)` · line 287 · [`TypedAndBulkValuesRoundTripAsIndependentSnapshots`](../tests/RmlUiSharp.Tests/ElementAttributeTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L86)
- [x] **Exact evidence linked** · `void SetAttributes(const ElementAttributes& attributes)` · line 308 · [`TypedAndBulkValuesRoundTripAsIndependentSnapshots`](../tests/RmlUiSharp.Tests/ElementAttributeTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L88)
- [ ] **Needs exact evidence** · `void SetBox(const Box& box)` · line 118 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L74)
- [x] **Exact evidence linked** · `void SetClass(const String& class_name, bool activate)` · line 65 · [`DirectQueriesUseExactNamesAndBreadthFirstDescendants`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](api-inventory.md?plain=1#L69)
- [x] **Exact evidence linked** · `void SetClassNames(const String& class_names)` · line 72 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L70)
- [ ] **Needs exact evidence** · `void SetClipArea(BoxArea clip_area)` · line 106 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L73)
- [x] **Exact evidence linked** · `void SetId(const String& id)` · line 341 · [`InspectsAndChangesRealElementTree`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs) · Inventory [Available](api-inventory.md?plain=1#L90)
- [x] **Exact evidence linked** · `virtual void SetInnerRML(const String& rml)` · line 448 · [`TargetDestructionEndsDispatchAndPreservesEarlierSnapshots`](../tests/RmlUiSharp.Extensions.Tests/LuaEventLifetimeTests.cs) · Inventory [Available](api-inventory.md?plain=1#L97)
- [ ] **Needs exact evidence** · `void SetInstancer(ElementInstancer* instancer)` · line 583 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L104)
- [ ] **Needs exact evidence** · `void SetOffset(Vector2f offset, Element* offset_parent, bool offset_fixed = false)` · line 92 · No exact evidence · Inventory [Partial](api-inventory.md?plain=1#L72)
- [x] **Exact evidence linked** · `bool SetProperty(PropertyId id, const Property& property)` · line 182 · [`RetainedStylePropertiesPreserveTheNativeValueAndSourceAfterDocumentDisposal`](../tests/RmlUiSharp.Tests/ElementStyleViewTests.cs), [`ConstructedTransitionsUseNormalStyleApplicationAndNativeFormatting`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs), [`ConstructedAnimationsUseNormalStyleApplicationAndRetainPlaybackSettings`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs), [`AppliesNativeDeclarationsAndRetainsConcreteValuesWithoutReparsing`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`BatchApplyRejectsAnOrphanedShorthandPlaceholderWithoutChangingLiveStyle`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`BatchApplyResolvesPendingShorthandsAndInvalidatesInheritedVariableUsers`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L79)
- [x] **Exact evidence linked** · `bool SetProperty(const String& name, const String& value)` · line 177 · [`InlineStyleIdsSupportNativeLonghandsShorthandsAndCustomProperties`](../tests/RmlUiSharp.Tests/StyleSpecificationTests.cs), [`BatchApplyResolvesPendingShorthandsAndInvalidatesInheritedVariableUsers`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`InheritedVariableUpdatesRecomputeFontMetricsBeforeRelativeDependents`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs), [`RemovingAndRestoringAnInheritedFontShorthandUpdatesRelativeLengths`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs) · Inventory [Partial](api-inventory.md?plain=1#L79)
- [x] **Exact evidence linked** · `void SetPseudoClass(const String& pseudo_class, bool activate)` · line 266 · [`PseudoClassesAreSnapshotsAndAllNamesAreValidated`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](api-inventory.md?plain=1#L84)
- [x] **Exact evidence linked** · `void SetScrollLeft(float scroll_left)` · line 386 · [`IndependentScrollAxesClampAndDispatchOnlyWhenChanged`](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · Inventory [Available](api-inventory.md?plain=1#L94)
- [x] **Exact evidence linked** · `void SetScrollTop(float scroll_top)` · line 392 · [`IndependentScrollAxesClampAndDispatchOnlyWhenChanged`](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · Inventory [Available](api-inventory.md?plain=1#L94)
- [ ] **Needs exact evidence** · `void SetScrollableOverflowRectangle(Vector2f scrollable_overflow_rectangle, bool clamp_scroll_offset)` · line 115 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L73)

### `Core/ElementDocument.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementDocument.h) · [api-inventory.md](api-inventory.md)

- [ ] **Needs exact evidence** · `void Close()` · line 86 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `ElementPtr CreateElement(const String& name)` · line 90 · [`DetachedSubtreeCanBeBuiltAttachedRemovedAndReleased`](../tests/RmlUiSharp.Tests/TreeTests.cs) · Inventory [Available](api-inventory.md?plain=1#L58)
- [x] **Exact evidence linked** · `ElementPtr CreateTextNode(const String& text)` · line 93 · [`DetachedSubtreeCanBeBuiltAttachedRemovedAndReleased`](../tests/RmlUiSharp.Tests/TreeTests.cs) · Inventory [Available](api-inventory.md?plain=1#L58)
- [x] **Exact evidence linked** · `Element* FindNextTabElement(Element* current_element, bool forward, bool wrap_around = true)` · line 104 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs), [`FindsTabStopsFromTheDocumentRootWithoutMovingFocus`](../tests/RmlUiSharp.Tests/DocumentTabNavigationTests.cs), [`TreeOrderArrowsCrossScrollContainersAndStopAtDocumentEdges`](../tests/RmlUiSharp.Tests/DocumentTabNavigationTests.cs) · Inventory [Available](api-inventory.md?plain=1#L59)
- [ ] **Needs exact evidence** · `Context* GetContext()` · line 49 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L54)
- [x] **Exact evidence linked** · `const String& GetSourceURL() const` · line 57 · [`ClearingTemplateCacheReloadsVirtualBodyAndScriptWithoutChangingOpenDocuments`](../tests/RmlUiSharp.Tests/DocumentScriptTests.cs) · Inventory [Available](api-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `const StyleSheet* GetStyleSheet() const override` · line 61 · [`ClearingADocumentStylesheetInvalidatesItsDescendantsAndKeepsOwnedCopiesReusable`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs) · Inventory [Available](api-inventory.md?plain=1#L56)
- [x] **Exact evidence linked** · `const StyleSheetContainer* GetStyleSheetContainer() const` · line 68 · [`ClearingADocumentStylesheetInvalidatesItsDescendantsAndKeepsOwnedCopiesReusable`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs) · Inventory [Available](api-inventory.md?plain=1#L56)
- [x] **Exact evidence linked** · `const String& GetTitle() const` · line 54 · [`ReloadReopensDocumentAndStylesWithoutReplacingTheLiveDom`](../tests/RmlUiSharp.Tests/StyleReloadTests.cs) · Inventory [Available](api-inventory.md?plain=1#L57)
- [ ] **Needs exact evidence** · `void Hide()` · line 83 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `bool IsModal() const` · line 97 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs) · Inventory [Available](api-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `virtual void LoadExternalScript(const String& source_path)` · line 113 · [`ReceivesNativeTemplateAndDocumentScriptsInLoadOrder`](../tests/RmlUiSharp.Tests/DocumentScriptTests.cs), [`ReplaysParsedAndAuthoredHeadersAndReceivesExplicitScriptLoads`](../tests/RmlUiSharp.Tests/DocumentScriptTests.cs), [`ManagedDocumentScriptLoaderCanHandleRequestsAndDeferOthersToLua`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs)
- [x] **Exact evidence linked** · `virtual void LoadInlineScript(const String& content, const String& source_path, int source_line)` · line 110 · [`ReceivesNativeTemplateAndDocumentScriptsInLoadOrder`](../tests/RmlUiSharp.Tests/DocumentScriptTests.cs), [`ReplaysParsedAndAuthoredHeadersAndReceivesExplicitScriptLoads`](../tests/RmlUiSharp.Tests/DocumentScriptTests.cs), [`ManagedDocumentScriptLoaderCanHandleRequestsAndDeferOthersToLua`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs)
- [x] **Exact evidence linked** · `void ProcessHeader(const DocumentHeader* header)` · line 46 · [`ProcessHeaderResolvesOrderedResourcesAndUpdatesDocumentLifecycle`](../tests/RmlUiSharp.Tests/DocumentHeaderTests.cs), [`ReplaysParsedHeaderWithItsResolvedLinksAfterTheSourceCloses`](../tests/RmlUiSharp.Tests/ParsedDocumentHeaderTests.cs), [`ReceivesNativeTemplateAndDocumentScriptsInLoadOrder`](../tests/RmlUiSharp.Tests/DocumentScriptTests.cs), [`ReplaysParsedAndAuthoredHeadersAndReceivesExplicitScriptLoads`](../tests/RmlUiSharp.Tests/DocumentScriptTests.cs) · Inventory [Available](api-inventory.md?plain=1#L55)
- [x] **Exact evidence linked** · `void PullToFront()` · line 73 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs) · Inventory [Available](api-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `void PushToBack()` · line 75 · [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs) · Inventory [Available](api-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `void ReloadStyleSheet()` · line 65 · [`ReloadReopensDocumentAndStylesWithoutReplacingTheLiveDom`](../tests/RmlUiSharp.Tests/StyleReloadTests.cs) · Inventory [Available](api-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `void SetStyleSheetContainer(SharedPtr<StyleSheetContainer> style_sheet)` · line 70 · [`ClearingADocumentStylesheetInvalidatesItsDescendantsAndKeepsOwnedCopiesReusable`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs), [`ReloadReplacesRulesAndLiveViewsFollowTheNewCompilation`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs) · Inventory [Available](api-inventory.md?plain=1#L56)
- [ ] **Needs exact evidence** · `void SetTitle(const String& title)` · line 52 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `void Show(ModalFlag modal_flag = ModalFlag::None, FocusFlag focus_flag = FocusFlag::Auto, ScrollFlag scroll_flag = ScrollFlag::Auto)` · line 81 · [`ShowFlagsControlModalStateAndFocusWhileTheViewStaysBound`](../tests/RmlUiSharp.Tests/ViewTests.cs), [`DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity`](../tests/RmlUiSharp.Tests/DocumentLoadingTests.cs) · Inventory [Available](api-inventory.md?plain=1#L57)
- [ ] **Needs exact evidence** · `void UpdateDocument()` · line 118 · No exact evidence · Inventory [Available](api-inventory.md?plain=1#L57)

### `Core/ElementInstancer.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementInstancer.h) · [factory-inventory.md](factory-inventory.md)

- [ ] **Internal** · `void InitializeElementInstancerPools()` · line 90 · No exact evidence · Inventory [Internal](factory-inventory.md?plain=1#L22) · Internal helpers in the native `Detail` namespace. RmlUi manages these pools during session startup and shutdown.
- [ ] **Needs exact evidence** · `ElementPtr InstanceElement(Element* , const String& tag, const XMLAttributes& ) override` · line 76 · No exact evidence · Inventory [Partial](factory-inventory.md?plain=1#L21)
- [ ] **Needs exact evidence** · `ElementPtr InstanceElement(Element* parent, const String& tag, const XMLAttributes& attributes) override` · lines 49, 62 · No exact evidence · Inventory [Partial](factory-inventory.md?plain=1#L21)
- [ ] **Needs exact evidence** · `virtual ElementPtr InstanceElement(Element* parent, const String& tag, const XMLAttributes& attributes) = 0` · line 35 · No exact evidence · Inventory [Partial](factory-inventory.md?plain=1#L21)
- [ ] **Needs exact evidence** · `virtual void ReleaseElement(Element* element) = 0` · line 38 · No exact evidence · Inventory [Partial](factory-inventory.md?plain=1#L21)
- [ ] **Needs exact evidence** · `void ReleaseElement(Element* element) override` · lines 50, 63, 82 · No exact evidence · Inventory [Partial](factory-inventory.md?plain=1#L21)
- [ ] **Internal** · `void ShutdownElementInstancerPools()` · line 91 · No exact evidence · Inventory [Internal](factory-inventory.md?plain=1#L22) · Internal helpers in the native `Detail` namespace. RmlUi manages these pools during session startup and shutdown.

### `Core/ElementScroll.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementScroll.h) · [factory-inventory.md](factory-inventory.md)

- [x] **Exact evidence linked** · `void DisableScrollbar(Orientation orientation)` · line 31 · [`ScrollbarWidgetsCanBeSizedHiddenAndReusedWithoutExposingNativeChildren`](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L62)
- [x] **Exact evidence linked** · `void EnableScrollbar(Orientation orientation, float element_width)` · line 28 · [`ScrollbarWidgetsCanBeSizedHiddenAndReusedWithoutExposingNativeChildren`](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L62)
- [x] **Exact evidence linked** · `void FormatScrollbars()` · line 47 · [`ScrollbarWidgetsCanBeSizedHiddenAndReusedWithoutExposingNativeChildren`](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L62)
- [x] **Exact evidence linked** · `Element* GetScrollbar(Orientation orientation)` · line 40 · [`ScrollbarWidgetsCanBeSizedHiddenAndReusedWithoutExposingNativeChildren`](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · Inventory [Partial](factory-inventory.md?plain=1#L63)
- [x] **Exact evidence linked** · `float GetScrollbarSize(Orientation orientation)` · line 44 · [`ScrollbarWidgetsCanBeSizedHiddenAndReusedWithoutExposingNativeChildren`](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L62)
- [x] **Exact evidence linked** · `void Update()` · line 23 · [`HeldScrollbarArrowRepeatsOnTheHostClockUntilRelease`](../tests/RmlUiSharp.Tests/ScrollingTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L62)
- [ ] **Needs exact evidence** · `void UpdateProperties()` · line 50 · No exact evidence · Inventory [Available](factory-inventory.md?plain=1#L62)
- [ ] **Needs exact evidence** · `void UpdateScrollbar(Orientation orientation)` · line 35 · No exact evidence · Inventory [Available](factory-inventory.md?plain=1#L62)

### `Core/ElementText.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementText.h) · [factory-inventory.md](factory-inventory.md)

- [x] **Exact evidence linked** · `void AddLine(Vector2f line_position, String line)` · line 43 · [`ManualLinesSurviveTextChangesAndRenderAtTheirStoredBaselines`](../tests/RmlUiSharp.Tests/TextLineTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L52)
- [x] **Exact evidence linked** · `void ClearLines()` · line 39 · [`ManualLinesSurviveTextChangesAndRenderAtTheirStoredBaselines`](../tests/RmlUiSharp.Tests/TextLineTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L52)
- [x] **Exact evidence linked** · `bool GenerateLine(String& line, int& line_length, float& line_width, int line_begin, float maximum_line_width, float right_spacing_width, bool trim_whitespace_prefix, bool decode_escape_characters, bool allow_empty)` · line 35 · [`GenerationUsesUtf8OffsetsAndNativeFontWidths`](../tests/RmlUiSharp.Tests/TextLineTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L51)
- [x] **Exact evidence linked** · `const LineList& GetLines() const` · line 59 · [`ManualLinesSurviveTextChangesAndRenderAtTheirStoredBaselines`](../tests/RmlUiSharp.Tests/TextLineTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L52)
- [x] **Exact evidence linked** · `const String& GetText() const` · line 19 · [`RawTextUsesOnlyTheNativeNodeAndPreservesItsChildren`](../tests/RmlUiSharp.Tests/TextLineTests.cs), [`ChangedRawTextInvalidatesLayoutAndIdenticalTextKeepsStoredLines`](../tests/RmlUiSharp.Tests/TextLineTests.cs), [`InvalidReceiversOffsetsAndWidthsFailWithoutChangingLayout`](../tests/RmlUiSharp.Tests/TextLineTests.cs), [`ImportRetainsExactDomDataAcrossContextAndSourceDisposal`](../tests/RmlUiSharp.Tests/DomImportTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L50)
- [x] **Exact evidence linked** · `void SetText(const String& text)` · line 17 · [`RawTextUsesOnlyTheNativeNodeAndPreservesItsChildren`](../tests/RmlUiSharp.Tests/TextLineTests.cs), [`ChangedRawTextInvalidatesLayoutAndIdenticalTextKeepsStoredLines`](../tests/RmlUiSharp.Tests/TextLineTests.cs), [`InvalidReceiversOffsetsAndWidthsFailWithoutChangingLayout`](../tests/RmlUiSharp.Tests/TextLineTests.cs), [`ImportRetainsExactDomDataAcrossContextAndSourceDisposal`](../tests/RmlUiSharp.Tests/DomImportTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L50)
- [x] **Exact evidence linked** · `void SuppressAutoLayout()` · line 46 · [`ManualLinesSurviveTextChangesAndRenderAtTheirStoredBaselines`](../tests/RmlUiSharp.Tests/TextLineTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L52)

### `Core/ElementUtilities.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ElementUtilities.h) · [factory-inventory.md](factory-inventory.md)

- [x] **Exact evidence linked** · `static bool ApplyDataViewsControllers(Element* element)` · line 109 · [`AddsNativeViewAndControllerWithoutDuplicatingTheController`](../tests/RmlUiSharp.Tests/DataBindingApplicationTests.cs), [`RetriesADeclinedControllerWithoutRecreatingTheMatchingView`](../tests/RmlUiSharp.Tests/DataBindingApplicationTests.cs), [`DetachingRetiresTheOldBindingAndReattachesTheEditedExpression`](../tests/RmlUiSharp.Tests/DataBindingApplicationTests.cs), [`LateBindingsDoNotInterruptAnAttachedStructuralView`](../tests/RmlUiSharp.Tests/DataBindingApplicationTests.cs) · Inventory [Partial](factory-inventory.md?plain=1#L82)
- [x] **Exact evidence linked** · `static bool ApplyTransform(Element& element)` · line 104 · [`NativeTransformCanApplyCurrentAndAncestorCssMatrices`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs), [`UsesAnEarlierSiblingsRoundedClipAndTransformWithinAnOffscreenClear`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaElementRenderTargetTests.cs) · Inventory [Partial](factory-inventory.md?plain=1#L81)
- [x] **Exact evidence linked** · `static void BuildBox(Box& box, Vector2f containing_block, Element* element, bool inline_element = false)` · line 92 · [`ManualLayoutUsesTheSuppliedBlockAndPositionsInsideTheParentContent`](../tests/RmlUiSharp.Tests/ElementUtilitiesTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `static void FormatElement(Element* element, Vector2f containing_block)` · line 85 · [`ManualLayoutUsesTheSuppliedBlockAndPositionsInsideTheParentContent`](../tests/RmlUiSharp.Tests/ElementUtilitiesTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L80)
- [ ] **Needs exact evidence** · `static bool GetBoundingBox(Rectanglef& out_rectangle, Element* element, BoxArea area)` · line 79 · No exact evidence · Inventory [Available](factory-inventory.md?plain=1#L77)
- [x] **Exact evidence linked** · `static bool GetClippingRegion(Element* element, Rectanglei& clip_region, ClipMaskGeometryList* clip_mask_list = nullptr, bool force_clip_self = false)` · line 66 · [`QueryingATransformedClipCopiesMaskWithoutChangingDrawingState`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L78)
- [x] **Exact evidence linked** · `static float GetDensityIndependentPixelRatio(Element* element)` · line 52 · [`LiteralIdsAndDensityUseNativeSubtreeAndContextRules`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L75)
- [x] **Exact evidence linked** · `static Element* GetElementById(Element* root_element, const String& id)` · line 36 · [`LiteralIdsAndDensityUseNativeSubtreeAndContextRules`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L73)
- [x] **Exact evidence linked** · `static void GetElementsByClassName(ElementList& elements, Element* root_element, const String& class_name)` · line 47 · [`DirectQueriesUseExactNamesAndBreadthFirstDescendants`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L74)
- [x] **Exact evidence linked** · `static void GetElementsByTagName(ElementList& elements, Element* root_element, const String& tag, const String& stop_tag = "")` · line 42 · [`DirectQueriesUseExactNamesAndBreadthFirstDescendants`](../tests/RmlUiSharp.Tests/ElementQueryTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L74)
- [ ] **Needs exact evidence** · `static int GetStringWidth(Element* element, StringView string, Character prior_character = Character::Null)` · line 58 · No exact evidence · Inventory [Available](factory-inventory.md?plain=1#L76)
- [x] **Exact evidence linked** · `static bool PositionElement(Element* element, Vector2f offset, PositionAnchor anchor)` · line 99 · [`ManualLayoutUsesTheSuppliedBlockAndPositionsInsideTheParentContent`](../tests/RmlUiSharp.Tests/ElementUtilitiesTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `static bool SetClippingRegion(Element* element, bool force_clip_self = false)` · line 72 · [`NativeOwnAndAncestorClippingRestoresActualMasks`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs), [`UsesAnEarlierSiblingsRoundedClipAndTransformWithinAnOffscreenClear`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaElementRenderTargetTests.cs) · Inventory [Partial](factory-inventory.md?plain=1#L79)

### `Core/Elements/ElementForm.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementForm.h) · [control-inventory.md](control-inventory.md)

- [x] **Exact evidence linked** · `void Submit(const String& name = "", const String& submit_value = "")` · line 24 · [`PreviewsTheNativeSubmissionFieldsWithoutDispatchingAndOwnsTheSnapshot`](../tests/RmlUiSharp.Tests/FormSubmissionTests.cs), [`ImportRecreatesNativeFormSubmissionFromDestinationControls`](../tests/RmlUiSharp.Tests/DomImportTests.cs) · Inventory [Available](control-inventory.md?plain=1#L15)

### `Core/Elements/ElementFormControl.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementFormControl.h) · [control-inventory.md](control-inventory.md)

- [x] **Exact evidence linked** · `String GetName() const` · line 25 · [`PreviewsTheNativeSubmissionFieldsWithoutDispatchingAndOwnsTheSnapshot`](../tests/RmlUiSharp.Tests/FormSubmissionTests.cs) · Inventory [Available](control-inventory.md?plain=1#L23)
- [x] **Exact evidence linked** · `virtual String GetValue() const = 0` · line 32 · [`PreviewsTheNativeSubmissionFieldsWithoutDispatchingAndOwnsTheSnapshot`](../tests/RmlUiSharp.Tests/FormSubmissionTests.cs) · Inventory [Available](control-inventory.md?plain=1#L24)
- [x] **Exact evidence linked** · `bool IsDisabled() const` · line 42 · [`PreviewsTheNativeSubmissionFieldsWithoutDispatchingAndOwnsTheSnapshot`](../tests/RmlUiSharp.Tests/FormSubmissionTests.cs), [`ImportRecreatesCheckboxStateAndLeavesFocusWithTheSource`](../tests/RmlUiSharp.Tests/DomImportTests.cs) · Inventory [Available](control-inventory.md?plain=1#L25)
- [x] **Exact evidence linked** · `virtual bool IsSubmitted()` · line 38 · [`TypedCheckedStateDrivesNativeChangesAndFormSubmission`](../tests/RmlUiSharp.Tests/FormSubmissionTests.cs), [`PreviewsTheNativeSubmissionFieldsWithoutDispatchingAndOwnsTheSnapshot`](../tests/RmlUiSharp.Tests/FormSubmissionTests.cs) · Inventory [Available](control-inventory.md?plain=1#L25)
- [ ] **Needs exact evidence** · `void SetDisabled(bool disable)` · line 45 · No exact evidence · Inventory [Available](control-inventory.md?plain=1#L25)
- [ ] **Needs exact evidence** · `void SetName(const String& name)` · line 28 · No exact evidence · Inventory [Available](control-inventory.md?plain=1#L23)
- [ ] **Needs exact evidence** · `virtual void SetValue(const String& value) = 0` · line 35 · No exact evidence · Inventory [Available](control-inventory.md?plain=1#L24)

### `Core/Elements/ElementFormControlInput.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementFormControlInput.h) · [control-inventory.md](control-inventory.md)

- [ ] **Needs exact evidence** · `void GetSelection(int* selection_start, int* selection_end, String* selected_text) const` · line 47 · No exact evidence · Inventory [Partial](control-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `String GetValue() const override` · line 26 · [`ImportRestoresLiveRangeValueAndCreatesAnIndependentDestinationSlider`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`ImportRejectsRangeStateThatTheFactoryCannotRestore`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`TextInputsStylePlaceholdersWithoutChangingTheControlValue`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs), [`ImportRecreatesCheckboxStateAndLeavesFocusWithTheSource`](../tests/RmlUiSharp.Tests/DomImportTests.cs) · Inventory [Available](control-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `bool IsSubmitted() override` · line 32 · [`ImportRecreatesCheckboxStateAndLeavesFocusWithTheSource`](../tests/RmlUiSharp.Tests/DomImportTests.cs) · Inventory [Available](control-inventory.md?plain=1#L33)
- [ ] **Needs exact evidence** · `void Select()` · line 36 · No exact evidence · Inventory [Partial](control-inventory.md?plain=1#L34)
- [ ] **Needs exact evidence** · `void SetCompositionRange(int range_start, int range_end)` · line 53 · No exact evidence · Inventory [Partial](control-inventory.md?plain=1#L34)
- [ ] **Needs exact evidence** · `void SetSelectionRange(int selection_start, int selection_end)` · line 41 · No exact evidence · Inventory [Partial](control-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `void SetValue(const String& value) override` · line 29 · [`ImportRestoresLiveRangeValueAndCreatesAnIndependentDestinationSlider`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`ImportRejectsRangeStateThatTheFactoryCannotRestore`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`TextInputsStylePlaceholdersWithoutChangingTheControlValue`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs) · Inventory [Available](control-inventory.md?plain=1#L33)

### `Core/Elements/ElementFormControlSelect.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementFormControlSelect.h) · [control-inventory.md](control-inventory.md)

- [x] **Exact evidence linked** · `int Add(ElementPtr element, int before = -1)` · line 58 · [`ImportSelectPreservesLiveDuplicateValueSelectionAndRecreatesItsOptions`](../tests/RmlUiSharp.Tests/DomImportTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L44)
- [ ] **Needs exact evidence** · `int Add(const String& rml, const String& value, int before = -1, bool selectable = true)` · line 53 · No exact evidence · Inventory [Partial](control-inventory.md?plain=1#L44)
- [x] **Exact evidence linked** · `void CancelSelectBox()` · line 71 · [`CancelingSelectBoxRestoresItsOpeningValueThroughOptionLookup`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `int GetNumOptions()` · line 44 · [`ImportSelectPreservesLiveDuplicateValueSelectionAndRecreatesItsOptions`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`LuaElementProxiesReadLiveSnapshotValuesAndExpireWithTheDocument`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L43)
- [x] **Exact evidence linked** · `Element* GetOption(int index)` · line 41 · [`ImportSelectPreservesLiveDuplicateValueSelectionAndRecreatesItsOptions`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`LuaElementProxiesReadLiveSnapshotValuesAndExpireWithTheDocument`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`CancelingSelectBoxRestoresItsOpeningValueThroughOptionLookup`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L43)
- [x] **Exact evidence linked** · `int GetSelection() const` · line 36 · [`ImportSelectPreservesLiveDuplicateValueSelectionAndRecreatesItsOptions`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`ImportRejectsLiveSelectStateThatCannotBeRecreated`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`CancelingSelectBoxRestoresItsOpeningValueThroughOptionLookup`](../tests/RmlUiSharp.Tests/ControlTests.cs), [`SelectDataValueSynchronizesTheModelAndSelectedOption`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L43)
- [x] **Exact evidence linked** · `String GetValue() const override` · line 26 · [`ImportSelectPreservesLiveDuplicateValueSelectionAndRecreatesItsOptions`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`ImportRejectsLiveSelectStateThatCannotBeRecreated`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`CancelingSelectBoxRestoresItsOpeningValueThroughOptionLookup`](../tests/RmlUiSharp.Tests/ControlTests.cs), [`SelectDataValueSynchronizesTheModelAndSelectedOption`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Available](control-inventory.md?plain=1#L42)
- [x] **Exact evidence linked** · `void HideSelectBox()` · line 69 · [`CancelingSelectBoxRestoresItsOpeningValueThroughOptionLookup`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `bool IsSelectBoxVisible()` · line 73 · [`ImportRejectsLiveSelectStateThatCannotBeRecreated`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`CancelingSelectBoxRestoresItsOpeningValueThroughOptionLookup`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L46)
- [ ] **Needs exact evidence** · `void Remove(int index)` · line 61 · No exact evidence · Inventory [Available](control-inventory.md?plain=1#L45)
- [ ] **Needs exact evidence** · `void RemoveAll()` · line 64 · No exact evidence · Inventory [Available](control-inventory.md?plain=1#L45)
- [x] **Exact evidence linked** · `void SetSelection(int selection)` · line 33 · [`CancelingSelectBoxRestoresItsOpeningValueThroughOptionLookup`](../tests/RmlUiSharp.Tests/ControlTests.cs), [`SelectDataValueSynchronizesTheModelAndSelectedOption`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L43)
- [ ] **Needs exact evidence** · `void SetValue(const String& value) override` · line 29 · No exact evidence · Inventory [Available](control-inventory.md?plain=1#L42)
- [x] **Exact evidence linked** · `void ShowSelectBox()` · line 67 · [`CancelingSelectBoxRestoresItsOpeningValueThroughOptionLookup`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L46)

### `Core/Elements/ElementFormControlTextArea.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementFormControlTextArea.h) · [control-inventory.md](control-inventory.md)

- [x] **Exact evidence linked** · `bool GetIntrinsicDimensions(Vector2f& dimensions, float& ratio) override` · line 81 · [`TextAreaIntrinsicSizeUsesGlyphWidthAndRoundedLineHeight`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L60)
- [x] **Exact evidence linked** · `int GetMaxLength() const` · line 53 · [`TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Available](control-inventory.md?plain=1#L58)
- [x] **Exact evidence linked** · `int GetNumColumns() const` · line 38 · [`TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Available](control-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `int GetNumRows() const` · line 45 · [`TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Available](control-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `void GetSelection(int* selection_start, int* selection_end, String* selected_text) const` · line 72 · [`TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L59)
- [x] **Exact evidence linked** · `String GetValue() const override` · line 27 · [`TextInputsStylePlaceholdersWithoutChangingTheControlValue`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs), [`TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Available](control-inventory.md?plain=1#L56)
- [x] **Exact evidence linked** · `bool GetWordWrap()` · line 60 · [`TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Available](control-inventory.md?plain=1#L58)
- [x] **Exact evidence linked** · `void Select()` · line 63 · [`TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L59)
- [ ] **Needs exact evidence** · `void SetCompositionRange(int range_start, int range_end)` · line 77 · No exact evidence · Inventory [Partial](control-inventory.md?plain=1#L59)
- [x] **Exact evidence linked** · `void SetMaxLength(int max_length)` · line 50 · [`TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Available](control-inventory.md?plain=1#L58)
- [x] **Exact evidence linked** · `void SetNumColumns(int num_columns)` · line 35 · [`TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Available](control-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `void SetNumRows(int num_rows)` · line 42 · [`TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Available](control-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `void SetSelectionRange(int selection_start, int selection_end)` · line 67 · [`TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L59)
- [x] **Exact evidence linked** · `void SetValue(const String& value) override` · line 30 · [`TextInputsStylePlaceholdersWithoutChangingTheControlValue`](../tests/RmlUiSharp.Tests/InputAndDomTests.cs), [`TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Available](control-inventory.md?plain=1#L56)
- [x] **Exact evidence linked** · `void SetWordWrap(bool word_wrap)` · line 57 · [`TextAreaWordWrapSwitchesTheNativeOverflowAxisWhileFocused`](../tests/RmlUiSharp.Tests/ControlTests.cs) · Inventory [Available](control-inventory.md?plain=1#L58)

### `Core/Elements/ElementProgress.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementProgress.h) · [control-inventory.md](control-inventory.md)

- [ ] **Needs exact evidence** · `bool GetIntrinsicDimensions(Vector2f& dimensions, float& ratio) override` · line 51 · No exact evidence · Inventory [Partial](control-inventory.md?plain=1#L69)
- [x] **Exact evidence linked** · `float GetMax() const` · line 46 · [`ImportRecreatesProgressFillAndPreservesRawWidgetState`](../tests/RmlUiSharp.Tests/DomImportTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L68)
- [x] **Exact evidence linked** · `float GetValue() const` · line 41 · [`ImportRecreatesProgressFillAndPreservesRawWidgetState`](../tests/RmlUiSharp.Tests/DomImportTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L68)
- [x] **Exact evidence linked** · `void SetMax(float max_value)` · line 48 · [`ImportRecreatesProgressFillAndPreservesRawWidgetState`](../tests/RmlUiSharp.Tests/DomImportTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L68)
- [x] **Exact evidence linked** · `void SetValue(float value)` · line 43 · [`ImportRecreatesProgressFillAndPreservesRawWidgetState`](../tests/RmlUiSharp.Tests/DomImportTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L68)

### `Core/Elements/ElementTabSet.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementTabSet.h) · [control-inventory.md](control-inventory.md)

- [ ] **Needs exact evidence** · `int GetActiveTab() const` · line 51 · No exact evidence · Inventory [Available](control-inventory.md?plain=1#L78)
- [ ] **Needs exact evidence** · `int GetNumTabs()` · line 43 · No exact evidence · Inventory [Available](control-inventory.md?plain=1#L78)
- [x] **Exact evidence linked** · `void ProcessDefaultAction(Event& event) override` · line 54 · [`DirectTabClickInvokesSelectionAndTabChangeWithoutDispatchingClick`](../tests/RmlUiSharp.Tests/TabDefaultActionTests.cs) · Inventory [Partial](control-inventory.md?plain=1#L79)
- [ ] **Needs exact evidence** · `void RemoveTab(int tab_index)` · line 39 · No exact evidence · Inventory [Available](control-inventory.md?plain=1#L78)
- [ ] **Needs exact evidence** · `void SetActiveTab(int tab_index)` · line 47 · No exact evidence · Inventory [Available](control-inventory.md?plain=1#L78)
- [ ] **Needs exact evidence** · `void SetPanel(int tab_index, ElementPtr element)` · line 35 · No exact evidence · Inventory [Partial](control-inventory.md?plain=1#L77)
- [ ] **Needs exact evidence** · `void SetPanel(int tab_index, const String& rml)` · line 26 · No exact evidence · Inventory [Partial](control-inventory.md?plain=1#L77)
- [ ] **Needs exact evidence** · `void SetTab(int tab_index, ElementPtr element)` · line 31 · No exact evidence · Inventory [Partial](control-inventory.md?plain=1#L77)
- [ ] **Needs exact evidence** · `void SetTab(int tab_index, const String& rml)` · line 22 · No exact evidence · Inventory [Partial](control-inventory.md?plain=1#L77)

### `Core/Event.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Event.h) · [interface-inventory.md](interface-inventory.md)

- [x] **Exact evidence linked** · `Element* GetCurrentElement() const` · line 45 · [`SyntheticProjectionUsesCurrentTransformAndRetainsScreenCoordinates`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs), [`SyntheticEventsUseTheRegisteredSpecAndCustomInstancerLifetime`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs), [`ResolvesAnonymousTargetsAndCurrentElementsInTheCorrectDocument`](../tests/RmlUiSharp.Tests/EventElementTests.cs), [`ResolvesNestedDocumentElementsThroughTheirLoadedDocument`](../tests/RmlUiSharp.Tests/EventElementTests.cs), [`ReportsUnavailableTargetsWhenEarlierDeferredHandlersRemoveThem`](../tests/RmlUiSharp.Tests/EventElementTests.cs), [`ResolvesAnEndpointAttachedByAnEarlierDeferredHandler`](../tests/RmlUiSharp.Tests/EventElementTests.cs), [`LuaBorrowedEventAndParameterViewsExpireAfterNativeDispatch`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaDataCallbacksExpireTheirEventAndParameterIterator`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LiveLuaEventReportsAnEndpointDestroyedByTheCurrentListenerAsNil`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`AnonymousEndpointIdentityControlsSynchronousPropagation`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`DetachedTargetsStillHaveIdentityDuringTheirOwnCallback`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`ReportsUnavailableEndpointHandlesDuringSessionShutdown`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`EndpointTagAndFocusPseudoClassReflectEachDispatch`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`ReadsLiveEndpointClassesAndCopiesStoredAttributesDuringDispatch`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`ReadsLiveAncestryThroughUntrackedElementsToTheContextRoot`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`QueuedEndpointsKeepTheirDispatchRootAndFollowMovedElements`](../tests/RmlUiSharp.Tests/CrossContextAdoptionTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L56)
- [x] **Exact evidence linked** · `EventId GetId() const` · line 52 · [`SyntheticEventsUseTheRegisteredSpecAndCustomInstancerLifetime`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs), [`PropagationOverridesApplyToOneDispatchWhileCaptureStillRuns`](../tests/RmlUiSharp.Tests/EventDispatchOverrideTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L55)
- [x] **Exact evidence linked** · `T GetParameter(const String& key, const T& default_value) const` · line 78 · [`EventVariantEnumsConvertThroughACheckedSignedIntegralValue`](../tests/RmlUiSharp.Tests/OwnedVariantConversionTests.cs), [`BooleanLookupMatchesNativeFocusDefaultActionAndSurvivesDisposal`](../tests/RmlUiSharp.Tests/EventBooleanParameterTests.cs), [`NumericLookupMatchesNativeDoubleConversionsAndSurvivesDisposal`](../tests/RmlUiSharp.Tests/EventNumericParameterTests.cs), [`TypedLookupMatchesNativeValueConversionsDuringDeliveryAndAfterDisposal`](../tests/RmlUiSharp.Tests/EventTypedParameterTests.cs), [`MouseDragReportsTheSameOwnedSourceAcrossNativeDragEvents`](../tests/RmlUiSharp.Tests/DragEventTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L59)
- [x] **Exact evidence linked** · `const Dictionary& GetParameters() const` · line 84 · [`SyntheticProjectionUsesCurrentTransformAndRetainsScreenCoordinates`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs), [`SyntheticEventsUseTheRegisteredSpecAndCustomInstancerLifetime`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs), [`PropagationOverridesApplyToOneDispatchWhileCaptureStillRuns`](../tests/RmlUiSharp.Tests/EventDispatchOverrideTests.cs), [`LuaBorrowedEventAndParameterViewsExpireAfterNativeDispatch`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaDataCallbacksExpireTheirEventAndParameterIterator`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L59)
- [x] **Exact evidence linked** · `EventPhase GetPhase() const` · line 38 · [`SyntheticProjectionUsesCurrentTransformAndRetainsScreenCoordinates`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs), [`SyntheticEventsUseTheRegisteredSpecAndCustomInstancerLifetime`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs), [`ResolvesAnonymousTargetsAndCurrentElementsInTheCorrectDocument`](../tests/RmlUiSharp.Tests/EventElementTests.cs), [`PropagationOverridesApplyToOneDispatchWhileCaptureStillRuns`](../tests/RmlUiSharp.Tests/EventDispatchOverrideTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L55)
- [x] **Exact evidence linked** · `Element* GetTargetElement() const` · line 47 · [`SyntheticProjectionUsesCurrentTransformAndRetainsScreenCoordinates`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs), [`ResolvesAnonymousTargetsAndCurrentElementsInTheCorrectDocument`](../tests/RmlUiSharp.Tests/EventElementTests.cs), [`ResolvesNestedDocumentElementsThroughTheirLoadedDocument`](../tests/RmlUiSharp.Tests/EventElementTests.cs), [`ReportsUnavailableTargetsWhenEarlierDeferredHandlersRemoveThem`](../tests/RmlUiSharp.Tests/EventElementTests.cs), [`ResolvesAnEndpointAttachedByAnEarlierDeferredHandler`](../tests/RmlUiSharp.Tests/EventElementTests.cs), [`TargetDestructionEndsDispatchAndPreservesEarlierSnapshots`](../tests/RmlUiSharp.Extensions.Tests/LuaEventLifetimeTests.cs), [`LuaBorrowedEventAndParameterViewsExpireAfterNativeDispatch`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LiveLuaEventReportsAnEndpointDestroyedByTheCurrentListenerAsNil`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`AnonymousEndpointIdentityControlsSynchronousPropagation`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`DetachedTargetsStillHaveIdentityDuringTheirOwnCallback`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`ReportsUnavailableEndpointHandlesDuringSessionShutdown`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`EndpointTagAndFocusPseudoClassReflectEachDispatch`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`ReadsLiveEndpointClassesAndCopiesStoredAttributesDuringDispatch`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`ReadsLiveAncestryThroughUntrackedElementsToTheContextRoot`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs), [`QueuedEndpointsKeepTheirDispatchRootAndFollowMovedElements`](../tests/RmlUiSharp.Tests/CrossContextAdoptionTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L56)
- [x] **Exact evidence linked** · `const String& GetType() const` · line 50 · [`SyntheticProjectionUsesCurrentTransformAndRetainsScreenCoordinates`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs), [`LuaBorrowedEventAndParameterViewsExpireAfterNativeDispatch`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaDataCallbacksExpireTheirEventAndParameterIterator`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L55)
- [x] **Exact evidence linked** · `Vector2f GetUnprojectedMouseScreenPos() const` · line 88 · [`SyntheticProjectionUsesCurrentTransformAndRetainsScreenCoordinates`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs), [`RejectsMalformedMouseParametersAndRecoversWithAFinitePair`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L55)
- [x] **Exact evidence linked** · `bool IsImmediatePropagating() const` · line 64 · [`SyntheticProjectionUsesCurrentTransformAndRetainsScreenCoordinates`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L55)
- [x] **Exact evidence linked** · `bool IsInterruptible() const` · line 60 · [`SyntheticEventsUseTheRegisteredSpecAndCustomInstancerLifetime`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs), [`PropagationOverridesApplyToOneDispatchWhileCaptureStillRuns`](../tests/RmlUiSharp.Tests/EventDispatchOverrideTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L55)
- [x] **Exact evidence linked** · `bool IsPropagating() const` · line 62 · [`SyntheticProjectionUsesCurrentTransformAndRetainsScreenCoordinates`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L55)
- [x] **Exact evidence linked** · `void SetCurrentElement(Element* element)` · line 43 · [`SyntheticProjectionUsesCurrentTransformAndRetainsScreenCoordinates`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `void SetPhase(EventPhase phase)` · line 40 · [`SyntheticProjectionUsesCurrentTransformAndRetainsScreenCoordinates`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L57)
- [x] **Exact evidence linked** · `void StopImmediatePropagation()` · line 57 · [`PropagationOverridesApplyToOneDispatchWhileCaptureStillRuns`](../tests/RmlUiSharp.Tests/EventDispatchOverrideTests.cs), [`AnonymousEndpointIdentityControlsSynchronousPropagation`](../tests/RmlUiSharp.Tests/EventEndpointTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L58)
- [x] **Exact evidence linked** · `void StopPropagation()` · line 55 · [`LuaBorrowedEventAndParameterViewsExpireAfterNativeDispatch`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L58)

### `Core/EventInstancer.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/EventInstancer.h) · [factory-inventory.md](factory-inventory.md)

- [x] **Exact evidence linked** · `virtual EventPtr InstanceEvent(Element* target, EventId id, const String& type, const Dictionary& parameters, bool interruptible) = 0` · line 26 · [`ReplacingTheEventFactoryChangesFuturePlansAndReleaseActions`](../tests/RmlUiSharp.Tests/ObjectInstancerTests.cs), [`CustomEventFactoryOverridesTypedParametersAndReleasesEvenWhenCanceled`](../tests/RmlUiSharp.Tests/ObjectInstancerTests.cs), [`SyntheticEventsUseTheRegisteredSpecAndCustomInstancerLifetime`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs) · Inventory [Partial](factory-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `virtual void ReleaseEvent(Event* event) = 0` · line 30 · [`ReplacingTheEventFactoryChangesFuturePlansAndReleaseActions`](../tests/RmlUiSharp.Tests/ObjectInstancerTests.cs), [`CustomEventFactoryOverridesTypedParametersAndReleasesEvenWhenCanceled`](../tests/RmlUiSharp.Tests/ObjectInstancerTests.cs), [`SyntheticEventsUseTheRegisteredSpecAndCustomInstancerLifetime`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs) · Inventory [Partial](factory-inventory.md?plain=1#L34)

### `Core/EventListener.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/EventListener.h) · [interface-inventory.md](interface-inventory.md)

- [ ] **Needs exact evidence** · `virtual void OnAttach(Element* )` · line 24 · No exact evidence · Inventory [Available](interface-inventory.md?plain=1#L68)
- [ ] **Needs exact evidence** · `virtual void OnDetach(Element* )` · line 27 · No exact evidence · Inventory [Available](interface-inventory.md?plain=1#L68)
- [ ] **Needs exact evidence** · `virtual void ProcessEvent(Event& event) = 0` · line 21 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L67)

### `Core/EventListenerInstancer.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/EventListenerInstancer.h) · [factory-inventory.md](factory-inventory.md)

- [ ] **Needs exact evidence** · `virtual EventListener* InstanceEventListener(const String& value, Element* element) = 0` · line 28 · No exact evidence · Inventory [Available](factory-inventory.md?plain=1#L42)

### `Core/Factory.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Factory.h) · [stylesheet-inventory.md](stylesheet-inventory.md)

- [ ] **Needs exact evidence** · `static void ClearStyleSheetCache()` · line 133 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L41)
- [x] **Exact evidence linked** · `static void ClearTemplateCache()` · line 135 · [`ClearingTemplateCacheReloadsVirtualBodyAndScriptWithoutChangingOpenDocuments`](../tests/RmlUiSharp.Tests/DocumentScriptTests.cs) · Inventory [Available](stylesheet-inventory.md?plain=1#L42)
- [ ] **Needs exact evidence** · `static DecoratorInstancer* GetDecoratorInstancer(const String& name)` · line 98 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L39)
- [ ] **Needs exact evidence** · `static ElementInstancer* GetElementInstancer(const String& tag)` · line 63 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L36)
- [ ] **Needs exact evidence** · `static FilterInstancer* GetFilterInstancer(const String& name)` · line 108 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L39)
- [ ] **Needs exact evidence** · `static FontEffectInstancer* GetFontEffectInstancer(const String& name)` · line 118 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L39)
- [x] **Exact evidence linked** · `static const SmallUnorderedSet<String>& GetStructuralDataViewAttributeNames()` · line 184 · [`CapturesOriginalMarkupAndRebindsRenderedChildren`](../tests/RmlUiSharp.Tests/StructuralDataViewTests.cs) · Inventory [Available](stylesheet-inventory.md?plain=1#L46)
- [ ] **Needs exact evidence** · `static void Initialise()` · line 40 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L34)
- [ ] **Needs exact evidence** · `static ContextPtr InstanceContext(const String& name, RenderManager* render_manager, TextInputHandler* text_input_handler)` · line 53 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L37)
- [ ] **Needs exact evidence** · `static DataControllerPtr InstanceDataController(const String& type_name, Element* element)` · line 178 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L45)
- [x] **Exact evidence linked** · `static DataViewPtr InstanceDataView(const String& type_name, Element* element)` · line 175 · [`CapturesOriginalMarkupAndRebindsRenderedChildren`](../tests/RmlUiSharp.Tests/StructuralDataViewTests.cs), [`ReattachedStructuralViewReceivesTheSameOriginalTemplate`](../tests/RmlUiSharp.Tests/StructuralDataViewTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L45)
- [x] **Exact evidence linked** · `static ElementPtr InstanceDocumentStream(Context* context, Stream* stream, const String& document_base_tag)` · line 88 · [`FailingManagedLoaderDiscardsLuaInitiatedDocumentsAndSkipsLaterScripts`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `static ElementPtr InstanceElement(Element* parent, const String& instancer, const String& tag, const XMLAttributes& attributes)` · line 70 · [`ProgrammaticDataForParsesTheRawTemplateAfterAttachingToTheModel`](../tests/RmlUiSharp.Tests/StructuralDataViewTests.cs), [`ImportUsesOriginalManagedFactoryAndReleasesARejectedPartialClone`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`ImportRecreatesProgressFillAndPreservesRawWidgetState`](../tests/RmlUiSharp.Tests/DomImportTests.cs), [`ProgrammaticDataForRetriesRejectedRowsWithoutReplacingEarlierRows`](../tests/RmlUiSharp.Tests/StructuralDataViewTests.cs) · Inventory [Available](stylesheet-inventory.md?plain=1#L38)
- [x] **Exact evidence linked** · `static bool InstanceElementStream(Element* parent, Stream* stream)` · line 82 · [`StreamFactoryAppliesCDataRulesOnlyToTheConfiguredAppend`](../tests/RmlUiSharp.Tests/FactoryTests.cs) · Inventory [Available](stylesheet-inventory.md?plain=1#L38)
- [ ] **Needs exact evidence** · `static bool InstanceElementText(Element* parent, const String& text)` · line 77 · No exact evidence · Inventory [Available](stylesheet-inventory.md?plain=1#L38)
- [x] **Exact evidence linked** · `static EventPtr InstanceEvent(Element* target, EventId id, const String& type, const Dictionary& parameters, bool interruptible)` · line 148 · [`SyntheticEventsUseTheRegisteredSpecAndCustomInstancerLifetime`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L43)
- [x] **Exact evidence linked** · `static EventListener* InstanceEventListener(const String& value, Element* element)` · line 157 · [`ReplacingTheFactoryPreservesAttachedListenersAndChangesFutureInstancing`](../tests/RmlUiSharp.Tests/InlineEventInstancerTests.cs) · Inventory [Available](stylesheet-inventory.md?plain=1#L44)
- [ ] **Needs exact evidence** · `static SharedPtr<StyleSheetContainer> InstanceStyleSheetFile(const String& file_name)` · line 127 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L41)
- [ ] **Needs exact evidence** · `static SharedPtr<StyleSheetContainer> InstanceStyleSheetStream(Stream* stream)` · line 131 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L41)
- [ ] **Needs exact evidence** · `static SharedPtr<StyleSheetContainer> InstanceStyleSheetString(const String& string)` · line 123 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L41)
- [x] **Exact evidence linked** · `static bool IsStructuralDataView(const String& type_name)` · line 181 · [`ProgrammaticDataForParsesTheRawTemplateAfterAttachingToTheModel`](../tests/RmlUiSharp.Tests/StructuralDataViewTests.cs), [`CapturesOriginalMarkupAndRebindsRenderedChildren`](../tests/RmlUiSharp.Tests/StructuralDataViewTests.cs) · Inventory [Available](stylesheet-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `static void RegisterContextInstancer(ContextInstancer* instancer)` · line 47 · [`ReplacingTheContextFactoryPreservesExistingReleaseActions`](../tests/RmlUiSharp.Tests/ObjectInstancerTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L35)
- [ ] **Needs exact evidence** · `static void RegisterDataControllerInstancer(DataControllerInstancer* instancer, const String& type_name)` · line 172 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L45)
- [x] **Exact evidence linked** · `static void RegisterDataViewInstancer(DataViewInstancer* instancer, const String& type_name, bool is_structural_view = false)` · line 166 · [`CapturesOriginalMarkupAndRebindsRenderedChildren`](../tests/RmlUiSharp.Tests/StructuralDataViewTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L45)
- [x] **Exact evidence linked** · `static void RegisterDecoratorInstancer(const String& name, DecoratorInstancer* instancer)` · line 94 · [`ReplacingFactoryKeepsExistingPaintDataAndChangesNewStylesheetInstances`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaDecoratorReplacementTests.cs) · Inventory [Available](stylesheet-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `static void RegisterElementInstancer(const String& name, ElementInstancer* instancer)` · line 59 · [`LuaTagInstancersStayRootedThroughCollectionReplacementAndExternalVmShutdown`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`ReplacementKeepsExistingElementsAndDirectClonesOnTheirOriginalFactory`](../tests/RmlUiSharp.Tests/CustomElementTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L36)
- [x] **Exact evidence linked** · `static void RegisterEventInstancer(EventInstancer* instancer)` · line 140 · [`ReplacingTheEventFactoryChangesFuturePlansAndReleaseActions`](../tests/RmlUiSharp.Tests/ObjectInstancerTests.cs), [`SyntheticEventsUseTheRegisteredSpecAndCustomInstancerLifetime`](../tests/RmlUiSharp.Tests/EventProjectionTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L43)
- [x] **Exact evidence linked** · `static void RegisterEventListenerInstancer(EventListenerInstancer* instancer)` · line 152 · [`ReplacingTheFactoryPreservesAttachedListenersAndChangesFutureInstancing`](../tests/RmlUiSharp.Tests/InlineEventInstancerTests.cs) · Inventory [Available](stylesheet-inventory.md?plain=1#L44)
- [x] **Exact evidence linked** · `static void RegisterFilterInstancer(const String& name, FilterInstancer* instancer)` · line 104 · [`ReplacingFactoryPreservesActiveCompiledFiltersAndReusesParsedDeclarations`](../tests/RmlUiSharp.Tests/CustomFilterTests.cs) · Inventory [Available](stylesheet-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `static void RegisterFontEffectInstancer(const String& name, FontEffectInstancer* instancer)` · line 114 · [`ReplacingFactorySeparatesFreeTypeAtlasesAcrossGenerationsAndKeepsParsedEffects`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs) · Inventory [Available](stylesheet-inventory.md?plain=1#L40)
- [ ] **Needs exact evidence** · `static void Shutdown()` · line 42 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L34)

### `Core/FileInterface.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FileInterface.h) · [interface-inventory.md](interface-inventory.md)

- [x] **Exact evidence linked** · `virtual void Close(FileHandle file) = 0` · line 28 · [`ForwardOnlyStreamIsDisposedOnceAndItsFirstErrorPreserved`](../tests/RmlUiSharp.Tests/FileStreamOwnershipTests.cs), [`DocumentUsesAnOwnedStreamAndBothExtensionsUseWholeFileBytes`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `virtual size_t Length(FileHandle file)` · line 52 · [`VirtualFileLengthAndTellAreRelativeToTheProvidersInitialPosition`](../tests/RmlUiSharp.Tests/FileStreamOwnershipTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `virtual bool LoadFile(const String& path, String& out_data)` · line 58 · [`LottieExternalImagesCanUseTheManagedFileProvider`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs), [`DocumentUsesAnOwnedStreamAndBothExtensionsUseWholeFileBytes`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs), [`MissingAndEmptyFilesHaveDistinctOutcomesAndNeverFallBackToOpen`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs), [`FailingWholeFileCallbackPreservesOriginalErrorAndAllowsAnotherLoad`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L47)
- [x] **Exact evidence linked** · `virtual FileHandle Open(const String& path) = 0` · line 25 · [`ForwardOnlyStreamIsDisposedOnceAndItsFirstErrorPreserved`](../tests/RmlUiSharp.Tests/FileStreamOwnershipTests.cs), [`DocumentUsesAnOwnedStreamAndBothExtensionsUseWholeFileBytes`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `virtual size_t Read(void* buffer, size_t size, FileHandle file) = 0` · line 35 · [`DocumentUsesAnOwnedStreamAndBothExtensionsUseWholeFileBytes`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L46)
- [ ] **Needs exact evidence** · `virtual bool Seek(FileHandle file, long offset, int origin) = 0` · line 42 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L46)
- [x] **Exact evidence linked** · `virtual size_t Tell(FileHandle file) = 0` · line 46 · [`VirtualFileLengthAndTellAreRelativeToTheProvidersInitialPosition`](../tests/RmlUiSharp.Tests/FileStreamOwnershipTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L46)

### `Core/Filter.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Filter.h) · [effect-inventory.md](effect-inventory.md)

- [x] **Exact evidence linked** · `virtual CompiledFilter CompileFilter(Element* element) const = 0` · line 24 · [`FilterCallbacksResolveTypedRelativeValuesAgainstElementDimensions`](../tests/RmlUiSharp.Tests/CustomFilterTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L27)
- [x] **Exact evidence linked** · `virtual void ExtendInkOverflow(Element* element, Rectanglef& overflow) const` · line 31 · [`FilterCallbacksResolveTypedRelativeValuesAgainstElementDimensions`](../tests/RmlUiSharp.Tests/CustomFilterTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L28)
- [ ] **Needs exact evidence** · `virtual SharedPtr<Filter> InstanceFilter(const String& name, const PropertyDictionary& properties) = 0` · line 46 · No exact evidence · Inventory [Available](effect-inventory.md?plain=1#L28)

### `Core/FontEffect.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FontEffect.h) · [effect-inventory.md](effect-inventory.md)

- [x] **Exact evidence linked** · `virtual void GenerateGlyphTexture(byte* destination_data, Vector2i destination_dimensions, int destination_stride, const FontGlyph& glyph) const` · line 34 · [`ReplacingFactorySeparatesFreeTypeAtlasesAcrossGenerationsAndKeepsParsedEffects`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs), [`NativeShadowAndOutlineUseDistinctListsEvenWithOneManagedHandle`](../tests/RmlUiSharp.Tests/ReplacementFontEffectTests.cs), [`RegisteredGlyphEffectRollsBackAfterNestedCallbackFailureAndRetries`](../tests/RmlUiSharp.Tests/ReplacementFontEffectTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L36)
- [x] **Exact evidence linked** · `Colourb GetColour() const` · line 39 · [`NativeFreeTypeDrawsCustomFontEffectInItsLayerWithPremultipliedColor`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `size_t GetFingerprint() const` · line 46 · [`ReplacingFactorySeparatesFreeTypeAtlasesAcrossGenerationsAndKeepsParsedEffects`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `virtual bool GetGlyphMetrics(Vector2i& origin, Vector2i& dimensions, const FontGlyph& glyph) const` · line 26 · [`NativeShadowAndOutlineUseDistinctListsEvenWithOneManagedHandle`](../tests/RmlUiSharp.Tests/ReplacementFontEffectTests.cs), [`RegisteredGlyphEffectRollsBackAfterNestedCallbackFailureAndRetries`](../tests/RmlUiSharp.Tests/ReplacementFontEffectTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L36)
- [x] **Exact evidence linked** · `Layer GetLayer() const` · line 41 · [`NativeFreeTypeDrawsCustomFontEffectInItsLayerWithPremultipliedColor`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `virtual bool HasUniqueTexture() const` · line 18 · [`NativeShadowAndOutlineUseDistinctListsEvenWithOneManagedHandle`](../tests/RmlUiSharp.Tests/ReplacementFontEffectTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L36)
- [x] **Exact evidence linked** · `void SetColour(Colourb colour)` · line 37 · [`NativeFreeTypeDrawsCustomFontEffectInItsLayerWithPremultipliedColor`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L38)
- [x] **Exact evidence linked** · `void SetFingerprint(size_t fingerprint)` · line 47 · [`ReplacingFactorySeparatesFreeTypeAtlasesAcrossGenerationsAndKeepsParsedEffects`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L38)
- [x] **Exact evidence linked** · `void SetLayer(Layer layer)` · line 42 · [`NativeFreeTypeDrawsCustomFontEffectInItsLayerWithPremultipliedColor`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L38)

### `Core/FontEffectInstancer.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FontEffectInstancer.h) · [effect-inventory.md](effect-inventory.md)

- [ ] **Needs exact evidence** · `const PropertySpecification& GetPropertySpecification() const` · line 32 · No exact evidence · Inventory [Partial](effect-inventory.md?plain=1#L49)
- [x] **Exact evidence linked** · `virtual SharedPtr<FontEffect> InstanceFontEffect(const String& name, const PropertyDictionary& properties) = 0` · line 29 · [`ThrowingEffectReleaseLeavesDictionaryDisposed`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs), [`ReloadPreservesOldContentsOnParseCallbackFailureAndDefersTheirRelease`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L48)

### `Core/FontEngineInterface.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FontEngineInterface.h) · [interface-inventory.md](interface-inventory.md)

- [x] **Exact evidence linked** · `virtual int GenerateString(RenderManager& render_manager, FontFaceHandle face_handle, FontEffectsHandle font_effects_handle, StringView string, Vector2f position, ColourbPremultiplied colour, float opacity, const TextShapingContext& text_shaping_context, TexturedMeshList& mesh_list)` · line 102 · [`CustomFontReceivesShapingInputsAndPremultipliedVisualStyle`](../tests/RmlUiSharp.Tests/FontTests.cs), [`GeneratedGlyphAtlasReusesUploadsAndReleasesEachRenderersTexture`](../tests/RmlUiSharp.Tests/FontTests.cs), [`LuaCreatedFirstContextRoutesGlyphsAndTextureFactoriesToTheDefaultBackend`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`CustomFontOverflowRemeasuresWholeScalarsAndDrawsOnlyTheAbbreviatedRun`](../tests/RmlUiSharp.Tests/FontTests.cs), [`CustomFontVersionRefreshesFallbackTextureOnTheSameFace`](../tests/RmlUiSharp.Tests/FontTests.cs), [`FailedPreparationRetriesOnlyThatTextAndAcceptsAnIntentionalZero`](../tests/RmlUiSharp.Tests/ReplacementFontEffectTests.cs), [`FreeTypeDrawsFallbackAndOutlineOnFirstUseAndAfterFontRelease`](../tests/RmlUiSharp.Tests/ManualTextDrawingTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L25)
- [x] **Exact evidence linked** · `virtual FontFaceHandle GetFontFaceHandle(const String& family, Style::FontStyle style, Style::FontWeight weight, int size)` · line 68 · [`CustomFontReceivesShapingInputsAndPremultipliedVisualStyle`](../tests/RmlUiSharp.Tests/FontTests.cs), [`FreeTypeDistinguishesMissingFacesFromEmptyRunsAndRemeasuresAfterRelease`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`CustomEngineReceivesFaceAndShapingInputsAndReturnsCopiedMetrics`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`CallbackFailuresPropagateAndLeaveTheNextMeasurementUsable`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`FreeTypeFallbackSuppliesOnlyMissingGlyphsAndSurvivesResourceRelease`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`RcssFontFaceLoadsEachDeclaredPathFromADocumentRelativeStyleSheet`](../tests/RmlUiSharp.Tests/FontTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L24)
- [x] **Exact evidence linked** · `virtual const FontMetrics& GetFontMetrics(FontFaceHandle handle)` · line 79 · [`CustomFontReceivesShapingInputsAndPremultipliedVisualStyle`](../tests/RmlUiSharp.Tests/FontTests.cs), [`FreeTypeDistinguishesMissingFacesFromEmptyRunsAndRemeasuresAfterRelease`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`CustomEngineReceivesFaceAndShapingInputsAndReturnsCopiedMetrics`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`CallbackFailuresPropagateAndLeaveTheNextMeasurementUsable`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`FreeTypeFallbackSuppliesOnlyMissingGlyphsAndSurvivesResourceRelease`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`CustomFontOverflowRemeasuresWholeScalarsAndDrawsOnlyTheAbbreviatedRun`](../tests/RmlUiSharp.Tests/FontTests.cs), [`NonFiniteCustomMetricsFailAndLeaveTheNextMeasurementUsable`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L24)
- [x] **Exact evidence linked** · `virtual int GetStringWidth(FontFaceHandle handle, StringView string, const TextShapingContext& text_shaping_context, Character prior_character = Character::Null)` · line 88 · [`CustomFontReceivesShapingInputsAndPremultipliedVisualStyle`](../tests/RmlUiSharp.Tests/FontTests.cs), [`FreeTypeDistinguishesMissingFacesFromEmptyRunsAndRemeasuresAfterRelease`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`FreeTypeBoundsExtremeAdvancesAfterAddingGlyphWidths`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`CustomEngineReceivesFaceAndShapingInputsAndReturnsCopiedMetrics`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`CallbackFailuresPropagateAndLeaveTheNextMeasurementUsable`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`FreeTypeFallbackSuppliesOnlyMissingGlyphsAndSurvivesResourceRelease`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`CustomFontOverflowRemeasuresWholeScalarsAndDrawsOnlyTheAbbreviatedRun`](../tests/RmlUiSharp.Tests/FontTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L25)
- [x] **Exact evidence linked** · `virtual int GetVersion(FontFaceHandle handle)` · line 109 · [`CustomFontVersionAndResourceReleaseRegenerateCachedGlyphGeometry`](../tests/RmlUiSharp.Tests/FontTests.cs), [`CustomFontVersionRefreshesFallbackTextureOnTheSameFace`](../tests/RmlUiSharp.Tests/FontTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L24)
- [x] **Exact evidence linked** · `virtual void Initialize()` · line 25 · [`CustomFontEngineReceivesFileMemoryLayoutAndGeometryRequests`](../tests/RmlUiSharp.Tests/FontTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L22)
- [x] **Exact evidence linked** · `virtual bool LoadFontFace(Span<const byte> data, int face_index, const String& family, Style::FontStyle style, Style::FontWeight weight, bool fallback_face)` · line 58 · [`CustomFontEngineReceivesFileMemoryLayoutAndGeometryRequests`](../tests/RmlUiSharp.Tests/FontTests.cs), [`FreeTypeFallbackSuppliesOnlyMissingGlyphsAndSurvivesResourceRelease`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs), [`CustomFontVersionRefreshesFallbackTextureOnTheSameFace`](../tests/RmlUiSharp.Tests/FontTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L23)
- [x] **Exact evidence linked** · `virtual bool LoadFontFace(const String& file_name, int face_index, bool fallback_face, Style::FontWeight weight)` · line 36 · [`CustomFontEngineReceivesFileMemoryLayoutAndGeometryRequests`](../tests/RmlUiSharp.Tests/FontTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L23)
- [x] **Exact evidence linked** · `virtual bool LoadFontFace(const String& file_name, int face_index, const String& family, Style::FontStyle style, Style::FontWeight weight, bool fallback_face)` · line 46 · [`CustomFontEngineReceivesFileMemoryLayoutAndGeometryRequests`](../tests/RmlUiSharp.Tests/FontTests.cs), [`RcssFontFaceLoadsEachDeclaredPathFromADocumentRelativeStyleSheet`](../tests/RmlUiSharp.Tests/FontTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L23)
- [x] **Exact evidence linked** · `virtual FontEffectsHandle PrepareFontEffects(FontFaceHandle handle, const FontEffectList& font_effects)` · line 74 · [`CustomFontReceivesKerningAndEffectFingerprintFromRml`](../tests/RmlUiSharp.Tests/FontTests.cs), [`FailedPreparationRetriesOnlyThatTextAndAcceptsAnIntentionalZero`](../tests/RmlUiSharp.Tests/ReplacementFontEffectTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L24)
- [x] **Exact evidence linked** · `virtual void ReleaseFontResources()` · line 113 · [`CustomFontVersionAndResourceReleaseRegenerateCachedGlyphGeometry`](../tests/RmlUiSharp.Tests/FontTests.cs), [`FreeTypeFallbackSuppliesOnlyMissingGlyphsAndSurvivesResourceRelease`](../tests/RmlUiSharp.Tests/FontMeasurementTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L22)
- [x] **Exact evidence linked** · `virtual void Shutdown()` · line 28 · [`CustomFontEngineReceivesFileMemoryLayoutAndGeometryRequests`](../tests/RmlUiSharp.Tests/FontTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L22)

### `Core/FontGlyph.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FontGlyph.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Needs exact evidence** · `FontGlyph WeakCopy() const` · line 28 · No exact evidence

### `Core/Geometry.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Geometry.h) · [graphics-inventory.md](graphics-inventory.md)

- [x] **Exact evidence linked** · `const Mesh& GetMesh() const` · line 28 · [`ActiveClipMaskSnapshotCopiesInheritedAndCustomMasksWithoutRendererCalls`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs) · Inventory [Partial](graphics-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `Mesh Release(ReleaseMode mode = ReleaseMode::ReturnMesh)` · line 26 · [`ReleaseCallbackFailureReportsTheErrorAfterPublishingTheReplacement`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs) · Inventory [Partial](graphics-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `void Render(Vector2f translation, Texture texture = {}, const CompiledShader& shader = {}) const` · line 24 · [`ShaderDrawSharesRetainedGeometryAndKeepsTheNativeParametersAndTexture`](../tests/RmlUiSharp.Tests/CompiledShaderDrawingTests.cs), [`RetainedGeometryFollowsUploadsWithoutKeepingTheTextureAlive`](../tests/RmlUiSharp.Tests/CallbackTextureDrawingTests.cs), [`DrawValidatesManagerBeforeUploadAndSupportsTextureAndShaderOverrides`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs), [`ReusesOneRetainedMeshAtRoundedOffsetsWithTextureAndShaderOverrides`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs), [`ReleaseCallbackFailureReportsTheErrorAfterPublishingTheReplacement`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs), [`BorrowedFileTextureUsesItsDeclaringSourceAndReloadsOnTheSameManager`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs), [`RetainedDecoratorMeshBorrowsAFileTextureWithoutChangingItsDefaultReplay`](../tests/RmlUiSharp.Tests/DecoratorFrameTests.cs) · Inventory [Partial](graphics-inventory.md?plain=1#L32)

### `Core/Log.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Log.h) · [foundation-inventory.md](foundation-inventory.md)

- [x] **Exact evidence linked** · `static void Message(Type type, const char* format, ...) RMLUI_ATTRIBUTE_FORMAT_PRINTF(2, 3)` · line 27 · [`MessageDeliversEachSeverityAndTreatsPercentSequencesAsText`](../tests/RmlUiSharp.Tests/LogTests.cs), [`NativeCapacityIncludesParsePrefixAndMaySplitUtf8`](../tests/RmlUiSharp.Tests/LogTests.cs), [`SourceLinesStayAtTheNativeLimitAcrossMemoryAndStreamLoads`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs)
- [x] **Exact evidence linked** · `static void ParseError(const String& filename, int line_number, const char* format, ...) RMLUI_ATTRIBUTE_FORMAT_PRINTF(3, 4)` · line 33 · [`ParseErrorDeliversNativeFileAndLinePrefix`](../tests/RmlUiSharp.Tests/LogTests.cs), [`NativeCapacityIncludesParsePrefixAndMaySplitUtf8`](../tests/RmlUiSharp.Tests/LogTests.cs)

### `Core/Math.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Math.h) · [value-inventory.md](value-inventory.md)

- [x] **Exact evidence linked** · `RMLUICORE_API float ACos(float value)` · line 94 · [`TrigonometricHelpersUseRadiansAndNormalizeNegativeAngles`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L32)
- [x] **Exact evidence linked** · `RMLUICORE_API float ASin(float value)` · line 102 · [`TrigonometricHelpersUseRadiansAndNormalizeNegativeAngles`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L32)
- [x] **Exact evidence linked** · `RMLUICORE_API float ATan2(float y, float x)` · line 111 · [`TrigonometricHelpersUseRadiansAndNormalizeNegativeAngles`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L32)
- [x] **Exact evidence linked** · `RMLUICORE_API Vector2f Absolute(Vector2f value)` · line 85 · [`ScalarHelpersPreserveThresholdsAndSignedFractionalParts`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L31)
- [ ] **Needs exact evidence** · `RMLUICORE_API float Absolute(float value)` · line 77 · No exact evidence · Inventory [Available](value-inventory.md?plain=1#L31)
- [x] **Exact evidence linked** · `RMLUICORE_API int Absolute(int value)` · line 81 · [`CheckedConversionsRejectUnrepresentableValues`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L31)
- [x] **Exact evidence linked** · `Type Clamp(Type value, Type min, Type max)` · line 38 · [`OrderedComparisonsApplyToScalarAndVectorComponents`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L29)
- [x] **Exact evidence linked** · `RMLUICORE_API float Cos(float angle)` · line 90 · [`TrigonometricHelpersUseRadiansAndNormalizeNegativeAngles`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L32)
- [x] **Exact evidence linked** · `RMLUICORE_API float DecomposeFractionalIntegral(float value, float* integral)` · line 172 · [`ScalarHelpersPreserveThresholdsAndSignedFractionalParts`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `RMLUICORE_API float DegreesToRadians(float angle)` · line 128 · [`TrigonometricHelpersUseRadiansAndNormalizeNegativeAngles`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `RMLUICORE_API float Exp(float value)` · line 115 · [`TrigonometricHelpersUseRadiansAndNormalizeNegativeAngles`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L32)
- [x] **Exact evidence linked** · `RMLUICORE_API void ExpandToPixelGrid(Rectanglef& rectangle)` · line 191 · [`PixelOperationsRoundTheEdgesInsteadOfTheDimensions`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L35)
- [x] **Exact evidence linked** · `RMLUICORE_API void ExpandToPixelGrid(Vector2f& position, Vector2f& size)` · line 188 · [`PixelOperationsRoundTheEdgesInsteadOfTheDimensions`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L35)
- [x] **Exact evidence linked** · `RMLUICORE_API int HexToDecimal(char hex_digit)` · line 201 · [`ScalarHelpersPreserveThresholdsAndSignedFractionalParts`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L36)
- [x] **Exact evidence linked** · `RMLUICORE_API bool IsCloseToZero(float value)` · line 72 · [`ScalarHelpersPreserveThresholdsAndSignedFractionalParts`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L31)
- [x] **Exact evidence linked** · `Type Lerp(float t, Type v0, Type v1)` · line 44 · [`InterpolationUsesNativeWeightedSumAndPerChannelColorRounding`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Partial](value-inventory.md?plain=1#L30)
- [x] **Exact evidence linked** · `RMLUICORE_API int Log2(int value)` · line 119 · [`ScalarHelpersPreserveThresholdsAndSignedFractionalParts`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `Type Max(Type a, Type b)` · line 26 · [`OrderedComparisonsApplyToScalarAndVectorComponents`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L29)
- [x] **Exact evidence linked** · `Type Min(Type a, Type b)` · line 32 · [`OrderedComparisonsApplyToScalarAndVectorComponents`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L29)
- [x] **Exact evidence linked** · `RMLUICORE_API float NormaliseAngle(float angle)` · line 132 · [`TrigonometricHelpersUseRadiansAndNormalizeNegativeAngles`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `RMLUICORE_API float RadiansToDegrees(float angle)` · line 124 · [`TrigonometricHelpersUseRadiansAndNormalizeNegativeAngles`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L33)
- [ ] **Needs exact evidence** · `RMLUICORE_API bool RandomBool()` · line 213 · No exact evidence · Inventory [Available](value-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `RMLUICORE_API int RandomInteger(int max_value)` · line 210 · [`NativeRandomHelpersHonorBoundsWithoutASession`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `RMLUICORE_API float RandomReal(float max_value)` · line 206 · [`NativeRandomHelpersHonorBoundsWithoutASession`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `RMLUICORE_API double Round(double value)` · line 146 · [`FloatingAndIntegerRoundingUseDifferentNegativeTieRules`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `RMLUICORE_API float Round(float value)` · line 142 · [`FloatingAndIntegerRoundingUseDifferentNegativeTieRules`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `RMLUICORE_API float RoundDown(float value)` · line 154 · [`FloatingAndIntegerRoundingUseDifferentNegativeTieRules`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `RMLUICORE_API int RoundDownToInteger(float value)` · line 166 · [`FloatingAndIntegerRoundingUseDifferentNegativeTieRules`](../tests/RmlUiSharp.Tests/MathTests.cs), [`CheckedConversionsRejectUnrepresentableValues`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `RMLUICORE_API int RoundToInteger(float value)` · line 158 · [`FloatingAndIntegerRoundingUseDifferentNegativeTieRules`](../tests/RmlUiSharp.Tests/MathTests.cs), [`CheckedConversionsRejectUnrepresentableValues`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `RMLUICORE_API float RoundUp(float value)` · line 150 · [`FloatingAndIntegerRoundingUseDifferentNegativeTieRules`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `RMLUICORE_API int RoundUpToInteger(float value)` · line 162 · [`FloatingAndIntegerRoundingUseDifferentNegativeTieRules`](../tests/RmlUiSharp.Tests/MathTests.cs), [`CheckedConversionsRejectUnrepresentableValues`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `RMLUICORE_API ColourbPremultiplied RoundedLerp(float t, ColourbPremultiplied c0, ColourbPremultiplied c1)` · line 67 · [`InterpolationUsesNativeWeightedSumAndPerChannelColorRounding`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Partial](value-inventory.md?plain=1#L30)
- [x] **Exact evidence linked** · `RMLUICORE_API float Sin(float angle)` · line 98 · [`TrigonometricHelpersUseRadiansAndNormalizeNegativeAngles`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L32)
- [x] **Exact evidence linked** · `RMLUICORE_API void SnapToPixelGrid(Rectanglef& rectangle)` · line 184 · [`PixelOperationsRoundTheEdgesInsteadOfTheDimensions`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L35)
- [x] **Exact evidence linked** · `RMLUICORE_API void SnapToPixelGrid(Vector2f& position, Vector2f& size)` · line 181 · [`PixelOperationsRoundTheEdgesInsteadOfTheDimensions`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L35)
- [x] **Exact evidence linked** · `RMLUICORE_API void SnapToPixelGrid(float& x, float& width)` · line 177 · [`PixelOperationsRoundTheEdgesInsteadOfTheDimensions`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L35)
- [x] **Exact evidence linked** · `RMLUICORE_API float SquareRoot(float value)` · line 137 · [`TrigonometricHelpersUseRadiansAndNormalizeNegativeAngles`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L32)
- [x] **Exact evidence linked** · `RMLUICORE_API float Tan(float angle)` · line 106 · [`TrigonometricHelpersUseRadiansAndNormalizeNegativeAngles`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L32)
- [x] **Exact evidence linked** · `RMLUICORE_API int ToPowerOfTwo(int value)` · line 196 · [`CheckedConversionsRejectUnrepresentableValues`](../tests/RmlUiSharp.Tests/MathTests.cs) · Inventory [Available](value-inventory.md?plain=1#L36)

### `Core/Matrix4.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Matrix4.h) · [value-inventory.md](value-inventory.md)

- [x] **Exact evidence linked** · `static ThisType Compose(const Vector3<Component>& translation, const Vector3<Component>& scale, const Vector3<Component>& skew, const Vector4<Component>& perspective, const Vector4<Component>& quaternion) noexcept` · line 455 · [`CompositionUsesRawSkewAndAppliesPerspectiveAfterTranslation`](../tests/RmlUiSharp.Tests/MatrixTests.cs), [`CompositionAccumulatesTranslationFromTheOriginalPerspectiveW`](../tests/RmlUiSharp.Tests/MatrixTests.cs), [`CompositionUsesQuaternionComponentsWithoutNormalizing`](../tests/RmlUiSharp.Tests/MatrixTests.cs), [`CompositionReusesTheYzShearWhenTheXzShearIsZero`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L53)
- [ ] **Needs exact evidence** · `inline ConstPackedAccess(const VectorsType& vectors) noexcept : vectors(vectors)` · line 100 · No exact evidence
- [ ] **Needs exact evidence** · `inline ConstStrideAccess(const VectorsType& vectors) noexcept : vectors(vectors)` · line 55 · No exact evidence
- [ ] **Needs exact evidence** · `inline ConstStrideVector(const VectorsType& vectors, int idx) noexcept : vectors(vectors), idx(idx)` · line 47 · No exact evidence
- [ ] **Needs exact evidence** · `float Determinant() const noexcept` · line 283 · No exact evidence · Inventory [Partial](value-inventory.md?plain=1#L54)
- [x] **Exact evidence linked** · `static ThisType Diag(Component a, Component b, Component c, Component d = 1) noexcept` · line 403 · [`DiagonalTranslationAndScaleFollowTheHomogeneousAxes`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L47)
- [x] **Exact evidence linked** · `static const ThisType FromColumnMajor(const ComponentType* components) noexcept` · line 225 · [`MatrixLayoutFactoriesAndCopiesPreserveNativeRowsAndColumns`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L55)
- [x] **Exact evidence linked** · `static const ThisType FromColumns(const VectorType& vec0, const VectorType& vec1, const VectorType& vec2, const VectorType& vec3) noexcept` · line 221 · [`MatrixLayoutFactoriesAndCopiesPreserveNativeRowsAndColumns`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L55)
- [x] **Exact evidence linked** · `static const ThisType FromRowMajor(const ComponentType* components) noexcept` · line 224 · [`MatrixLayoutFactoriesAndCopiesPreserveNativeRowsAndColumns`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L55)
- [x] **Exact evidence linked** · `static const ThisType FromRows(const VectorType& vec0, const VectorType& vec1, const VectorType& vec2, const VectorType& vec3) noexcept` · line 218 · [`MatrixLayoutFactoriesAndCopiesPreserveNativeRowsAndColumns`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L55)
- [ ] **Needs exact evidence** · `inline Column GetColumn(int i) noexcept` · line 253 · No exact evidence · Inventory [Available](value-inventory.md?plain=1#L56)
- [x] **Exact evidence linked** · `inline ConstColumn GetColumn(int i) const noexcept` · line 259 · [`MatrixRowAndColumnReplacementsPreserveTheOriginalValue`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L56)
- [x] **Exact evidence linked** · `inline ConstRow GetRow(int i) const noexcept` · line 238 · [`MatrixRowAndColumnReplacementsPreserveTheOriginalValue`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L56)
- [ ] **Needs exact evidence** · `inline Row GetRow(int i) noexcept` · line 232 · No exact evidence · Inventory [Available](value-inventory.md?plain=1#L56)
- [ ] **Needs exact evidence** · `inline static const ThisType& Identity() noexcept` · line 400 · No exact evidence · Inventory [Partial](value-inventory.md?plain=1#L54)
- [ ] **Needs exact evidence** · `bool Invert() noexcept` · line 279 · No exact evidence · Inventory [Partial](value-inventory.md?plain=1#L54)
- [ ] **Needs exact evidence** · `inline PackedAccess(VectorsType& vectors) noexcept : vectors(vectors)` · line 92 · No exact evidence
- [ ] **Needs exact evidence** · `inline PackedVector(VectorType& vector) noexcept : vector(vector)` · line 63 · No exact evidence
- [x] **Exact evidence linked** · `static ThisType Perspective(Component d) noexcept` · line 425 · [`NativeProjectionDepthAndCssPerspectiveMatchThePinnedMatrices`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L48)
- [x] **Exact evidence linked** · `static ThisType ProjectOrtho(Component l, Component r, Component b, Component t, Component n, Component f) noexcept` · line 413 · [`NativeProjectionDepthAndCssPerspectiveMatchThePinnedMatrices`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L48)
- [x] **Exact evidence linked** · `static ThisType ProjectPerspective(Component l, Component r, Component b, Component t, Component n, Component f) noexcept` · line 422 · [`NativeProjectionDepthAndCssPerspectiveMatchThePinnedMatrices`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L48)
- [x] **Exact evidence linked** · `static ThisType Rotate(const Vector3<Component>& v, Component angle) noexcept` · line 444 · [`RotationNormalizesAxesAndSkewUsesTheOriginalCoordinates`](../tests/RmlUiSharp.Tests/MatrixTests.cs), [`RotationUsesThePinnedFormulaForDegenerateAxes`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L51)
- [x] **Exact evidence linked** · `static ThisType RotateX(Component angle) noexcept` · line 445 · [`RotationNormalizesAxesAndSkewUsesTheOriginalCoordinates`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L51)
- [x] **Exact evidence linked** · `static ThisType RotateY(Component angle) noexcept` · line 446 · [`RotationNormalizesAxesAndSkewUsesTheOriginalCoordinates`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L51)
- [x] **Exact evidence linked** · `static ThisType RotateZ(Component angle) noexcept` · line 447 · [`RotationNormalizesAxesAndSkewUsesTheOriginalCoordinates`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L51)
- [x] **Exact evidence linked** · `static ThisType Scale(Component x, Component y, Component z) noexcept` · line 437 · [`DiagonalTranslationAndScaleFollowTheHomogeneousAxes`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L50)
- [x] **Exact evidence linked** · `static ThisType ScaleX(Component x) noexcept` · line 438 · [`DiagonalTranslationAndScaleFollowTheHomogeneousAxes`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L50)
- [x] **Exact evidence linked** · `static ThisType ScaleY(Component y) noexcept` · line 439 · [`DiagonalTranslationAndScaleFollowTheHomogeneousAxes`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L50)
- [x] **Exact evidence linked** · `static ThisType ScaleZ(Component z) noexcept` · line 440 · [`DiagonalTranslationAndScaleFollowTheHomogeneousAxes`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L50)
- [x] **Exact evidence linked** · `inline void SetColumn(int i, const VectorType& vec) noexcept` · line 265 · [`MatrixRowAndColumnReplacementsPreserveTheOriginalValue`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L56)
- [ ] **Needs exact evidence** · `void SetColumns(const VectorType& vec0, const VectorType& vec1, const VectorType& vec2, const VectorType& vec3) noexcept` · line 271 · No exact evidence · Inventory [Available](value-inventory.md?plain=1#L56)
- [x] **Exact evidence linked** · `inline void SetRow(int i, const VectorType& vec) noexcept` · line 244 · [`MatrixRowAndColumnReplacementsPreserveTheOriginalValue`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L56)
- [ ] **Needs exact evidence** · `void SetRows(const VectorType& vec0, const VectorType& vec1, const VectorType& vec2, const VectorType& vec3) noexcept` · line 250 · No exact evidence · Inventory [Available](value-inventory.md?plain=1#L56)
- [x] **Exact evidence linked** · `static ThisType Skew(Component angle_x, Component angle_y) noexcept` · line 451 · [`RotationNormalizesAxesAndSkewUsesTheOriginalCoordinates`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L52)
- [x] **Exact evidence linked** · `static ThisType SkewX(Component angle) noexcept` · line 452 · [`RotationNormalizesAxesAndSkewUsesTheOriginalCoordinates`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L52)
- [x] **Exact evidence linked** · `static ThisType SkewY(Component angle) noexcept` · line 453 · [`RotationNormalizesAxesAndSkewUsesTheOriginalCoordinates`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L52)
- [ ] **Needs exact evidence** · `inline StrideAccess(VectorsType& vectors) noexcept : vectors(vectors)` · line 39 · No exact evidence
- [ ] **Needs exact evidence** · `inline StrideVector(VectorsType& vectors, int idx) noexcept : vectors(vectors), idx(idx)` · line 23 · No exact evidence
- [x] **Exact evidence linked** · `static ThisType Translate(Component x, Component y, Component z) noexcept` · line 430 · [`DiagonalTranslationAndScaleFollowTheHomogeneousAxes`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L49)
- [x] **Exact evidence linked** · `static ThisType Translate(const Vector3<Component>& v) noexcept` · line 429 · [`DiagonalTranslationAndScaleFollowTheHomogeneousAxes`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L49)
- [x] **Exact evidence linked** · `static ThisType TranslateX(Component x) noexcept` · line 431 · [`DiagonalTranslationAndScaleFollowTheHomogeneousAxes`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L49)
- [x] **Exact evidence linked** · `static ThisType TranslateY(Component y) noexcept` · line 432 · [`DiagonalTranslationAndScaleFollowTheHomogeneousAxes`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L49)
- [x] **Exact evidence linked** · `static ThisType TranslateZ(Component z) noexcept` · line 433 · [`DiagonalTranslationAndScaleFollowTheHomogeneousAxes`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Available](value-inventory.md?plain=1#L49)
- [ ] **Needs exact evidence** · `inline const TransposeType& Transpose() const noexcept` · line 275 · No exact evidence · Inventory [Partial](value-inventory.md?plain=1#L54)
- [ ] **Needs exact evidence** · `inline Component* data() noexcept` · line 228 · No exact evidence · Inventory [Partial](value-inventory.md?plain=1#L57)
- [ ] **Needs exact evidence** · `inline const Component* data() const noexcept` · line 229 · No exact evidence · Inventory [Partial](value-inventory.md?plain=1#L57)

### `Core/MeshUtilities.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/MeshUtilities.h) · [graphics-inventory.md](graphics-inventory.md)

- [ ] **Needs exact evidence** · `static void GenerateBackground(Mesh& mesh, const RenderBox& render_box, ColourbPremultiplied color)` · line 54 · No exact evidence · Inventory [Available](graphics-inventory.md?plain=1#L49)
- [ ] **Needs exact evidence** · `static void GenerateBackgroundBorder(Mesh& mesh, const RenderBox& render_box, ColourbPremultiplied background_color, const ColourbPremultiplied border_colors[4])` · line 46 · No exact evidence · Inventory [Available](graphics-inventory.md?plain=1#L49)
- [ ] **Needs exact evidence** · `static void GenerateLine(Mesh& mesh, Vector2f position, Vector2f size, ColourbPremultiplied color)` · line 38 · No exact evidence · Inventory [Available](graphics-inventory.md?plain=1#L48)
- [ ] **Needs exact evidence** · `static void GenerateQuad(Mesh& mesh, Vector2f origin, Vector2f dimensions, ColourbPremultiplied color)` · line 22 · No exact evidence · Inventory [Available](graphics-inventory.md?plain=1#L47)
- [ ] **Needs exact evidence** · `static void GenerateQuad(Mesh& mesh, Vector2f origin, Vector2f dimensions, ColourbPremultiplied color, Vector2f top_left_texcoord, Vector2f bottom_right_texcoord)` · line 30 · No exact evidence · Inventory [Available](graphics-inventory.md?plain=1#L47)

### `Core/ObserverPtr.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ObserverPtr.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Needs exact evidence** · `ObserverPtr<T> GetObserverPtr()` · line 115 · No exact evidence
- [ ] **Needs exact evidence** · `T* get() const noexcept` · line 84 · No exact evidence
- [ ] **Needs exact evidence** · `void reset() noexcept` · line 90 · No exact evidence

### `Core/Plugin.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Plugin.h) · [interface-inventory.md](interface-inventory.md)

- [x] **Exact evidence linked** · `virtual int GetEventClasses()` · line 29 · [`LegacyAndPassivePluginsObserveElementsWithoutTrackingUnseenSiblings`](../tests/RmlUiSharp.Tests/PluginElementIdentityTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L93)
- [ ] **Needs exact evidence** · `virtual void OnContextCreate(Context* context)` · line 38 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L95)
- [ ] **Needs exact evidence** · `virtual void OnContextDestroy(Context* context)` · line 40 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L95)
- [ ] **Needs exact evidence** · `virtual void OnDataModelCreate(Context* context, const String& name)` · line 57 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L99)
- [x] **Exact evidence linked** · `virtual void OnDataModelDestroy(Context* context, const String& name)` · line 61 · [`ClosingAManagedModelFromLuaInvalidatesItsWrapperAndPreservesAReplacement`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`DisposingASharedModelInvalidatesLuaAliasesAndRetainedNestedProxies`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L99)
- [x] **Exact evidence linked** · `virtual void OnDocumentLoad(ElementDocument* document)` · line 46 · [`DocumentIdentityDistinguishesIdenticalSnapshotsAndFollowsNativeEventOrder`](../tests/RmlUiSharp.Tests/PluginDocumentIdentityTests.cs), [`LatePluginMatchesAClosingDocumentAndIdentityIsScopedToItsSession`](../tests/RmlUiSharp.Tests/PluginDocumentIdentityTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L97)
- [ ] **Needs exact evidence** · `virtual void OnDocumentOpen(Context* context, const String& document_path)` · line 43 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L96)
- [x] **Exact evidence linked** · `virtual void OnDocumentUnload(ElementDocument* document)` · line 49 · [`DocumentIdentityDistinguishesIdenticalSnapshotsAndFollowsNativeEventOrder`](../tests/RmlUiSharp.Tests/PluginDocumentIdentityTests.cs), [`LatePluginMatchesAClosingDocumentAndIdentityIsScopedToItsSession`](../tests/RmlUiSharp.Tests/PluginDocumentIdentityTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L97)
- [x] **Exact evidence linked** · `virtual void OnElementCreate(Element* element)` · line 52 · [`IdentityMatchesDetachedElementsAndSurvivesMetadataChangesAndDestruction`](../tests/RmlUiSharp.Tests/PluginElementIdentityTests.cs), [`LegacyAndPassivePluginsObserveElementsWithoutTrackingUnseenSiblings`](../tests/RmlUiSharp.Tests/PluginElementIdentityTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L98)
- [x] **Exact evidence linked** · `virtual void OnElementDestroy(Element* element)` · line 54 · [`IdentityMatchesDetachedElementsAndSurvivesMetadataChangesAndDestruction`](../tests/RmlUiSharp.Tests/PluginElementIdentityTests.cs), [`LatePluginUsesKnownHandlesAndReportsAnUnobservedElementDuringShutdown`](../tests/RmlUiSharp.Tests/PluginElementIdentityTests.cs), [`LegacyAndPassivePluginsObserveElementsWithoutTrackingUnseenSiblings`](../tests/RmlUiSharp.Tests/PluginElementIdentityTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L98)
- [ ] **Needs exact evidence** · `virtual void OnInitialise()` · line 33 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L94)
- [ ] **Needs exact evidence** · `virtual void OnShutdown()` · line 35 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L94)

### `Core/PropertiesIteratorView.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertiesIteratorView.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Needs exact evidence** · `bool AtEnd() const` · line 37 · No exact evidence

### `Core/Property.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Property.h) · [style-inventory.md](style-inventory.md)

- [ ] **Needs exact evidence** · `T Get() const` · line 42 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L44)
- [ ] **Needs exact evidence** · `NumericValue GetNumericValue() const` · line 38 · No exact evidence · Inventory [Available](style-inventory.md?plain=1#L43)
- [x] **Exact evidence linked** · `String ToString() const` · line 35 · [`StandalonePropertyFormattingCombinesNativeRoundingAndUnitSuffixes`](../tests/RmlUiSharp.Tests/NumericFormattingTests.cs) · Inventory [Available](style-inventory.md?plain=1#L43)

### `Core/PropertyDefinition.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertyDefinition.h) · [style-inventory.md](style-inventory.md)

- [x] **Exact evidence linked** · `PropertyDefinition& AddParser(const String& parser_name, const String& parser_parameters = "")` · line 20 · [`ReapplyingPendingShorthandRefreshesNativeLayoutAndPreservesSource`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs), [`AddedParserFollowsExistingParsersAndKeepsTheDefaultAndLiveReferences`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`RejectedParserEditsDoNotAppendEntries`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`AppendedGlobalParserPreservesConcreteStylesAndHandlesLaterParses`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs), [`GlobalParserAppendRejectsBuiltInsAndKeepsRegistrationSessionScoped`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs) · Inventory [Partial](style-inventory.md?plain=1#L52)
- [x] **Exact evidence linked** · `const Property* GetDefaultValue() const` · line 43 · [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs) · Inventory [Available](style-inventory.md?plain=1#L54)
- [x] **Exact evidence linked** · `PropertyId GetId() const` · line 49 · [`RetainedDefinitionFormattingUsesTheOriginalParserWithoutReparsing`](../tests/RmlUiSharp.Tests/StyleSpecificationTests.cs) · Inventory [Available](style-inventory.md?plain=1#L54)
- [x] **Exact evidence linked** · `RelativeTarget GetRelativeTarget() const` · line 46 · [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`RelativeTargetEditsStayLocalAndSnapshotsRemainIndependent`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`PropertyRelativeLengthsUseRegisteredTargetsAndCurrentLayout`](../tests/RmlUiSharp.Tests/ElementStyleViewTests.cs), [`GlobalRelativeTargetEditsAffectLiveResolutionAndPreserveSnapshots`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs) · Inventory [Available](style-inventory.md?plain=1#L54)
- [x] **Exact evidence linked** · `bool GetValue(String& value, const Property& property) const` · line 34 · [`DirectDefinitionParsingUsesTheExactLocalParserChainAndNativeConversion`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`DefinitionFormattingPreservesKeywordTextWhenTheNativeFlagIsFalse`](../tests/RmlUiSharp.Tests/StyleSpecificationTests.cs), [`RetainedDefinitionFormattingUsesTheOriginalParserWithoutReparsing`](../tests/RmlUiSharp.Tests/StyleSpecificationTests.cs) · Inventory [Available](style-inventory.md?plain=1#L53)
- [x] **Exact evidence linked** · `bool IsInherited() const` · line 37 · [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs) · Inventory [Available](style-inventory.md?plain=1#L54)
- [x] **Exact evidence linked** · `bool IsLayoutForced() const` · line 40 · [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs) · Inventory [Available](style-inventory.md?plain=1#L54)
- [x] **Exact evidence linked** · `bool ParseValue(Property& property, const String& value) const` · line 29 · [`DirectDefinitionParsingUsesTheExactLocalParserChainAndNativeConversion`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`DefinitionFormattingPreservesKeywordTextWhenTheNativeFlagIsFalse`](../tests/RmlUiSharp.Tests/StyleSpecificationTests.cs) · Inventory [Available](style-inventory.md?plain=1#L53)
- [x] **Exact evidence linked** · `PropertyDefinition& SetRelativeTarget(RelativeTarget relative_target)` · line 23 · [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`RelativeTargetEditsStayLocalAndSnapshotsRemainIndependent`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`GlobalRelativeTargetEditsAffectLiveResolutionAndPreserveSnapshots`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs), [`GlobalRelativeTargetEditsRequireACurrentCustomLonghandAndValidTarget`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs) · Inventory [Partial](style-inventory.md?plain=1#L52)

### `Core/PropertyDictionary.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertyDictionary.h) · [effect-inventory.md](effect-inventory.md)

- [x] **Exact evidence linked** · `void Clear()` · line 66 · [`CopiesAndOverridesAllThreeKindsWithNativeSpecificity`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`FillsLiveLocalDefaultsAndFormatsWithLocalNamesInIdOrder`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L105)
- [x] **Exact evidence linked** · `bool Empty() const` · line 39 · [`CopiesAndOverridesAllThreeKindsWithNativeSpecificity`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`FillsLiveLocalDefaultsAndFormatsWithLocalNamesInIdOrder`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L104)
- [x] **Exact evidence linked** · `const UnorderedMap<String, Property>& GetCustomProperties() const` · line 45 · [`FillsLiveLocalDefaultsAndFormatsWithLocalNamesInIdOrder`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L104)
- [x] **Exact evidence linked** · `const Property* GetCustomProperty(const String& name) const` · line 29 · [`NamedEntriesObeyLocalLookupCopyAndRemovalRules`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L102)
- [x] **Exact evidence linked** · `int GetNumProperties() const` · line 41 · [`CopiesAndOverridesAllThreeKindsWithNativeSpecificity`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`FillsLiveLocalDefaultsAndFormatsWithLocalNamesInIdOrder`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L104)
- [x] **Exact evidence linked** · `const PropertyMap& GetProperties() const` · line 43 · [`FillsLiveLocalDefaultsAndFormatsWithLocalNamesInIdOrder`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`RollsBackPartialShorthandsAndParserExceptionsAndPreservesPendingEntries`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L104)
- [x] **Exact evidence linked** · `const Property* GetProperty(PropertyId id) const` · line 22 · [`RegisteredIdsAddressOrdinaryAndUnresolvedShorthandEntries`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`NamedEntriesObeyLocalLookupCopyAndRemovalRules`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`AliasedEffectsComposeUsingTheSameNativeSpecification`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`TypedLocalEntriesKeepShorthandIdsSeparateAndRespectSpecificationOwnership`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L101)
- [x] **Exact evidence linked** · `const Property* GetVarShorthand(ShorthandId id) const` · line 36 · [`RegisteredIdsAddressOrdinaryAndUnresolvedShorthandEntries`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`NamedEntriesObeyLocalLookupCopyAndRemovalRules`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`TypedLocalEntriesKeepShorthandIdsSeparateAndRespectSpecificationOwnership`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L103)
- [x] **Exact evidence linked** · `const UnorderedMap<ShorthandId, Property>& GetVarShorthands() const` · line 47 · [`RollsBackPartialShorthandsAndParserExceptionsAndPreservesPendingEntries`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L104)
- [x] **Exact evidence linked** · `void Import(const PropertyDictionary& property_dictionary, int specificity = -1)` · line 56 · [`CopiesAndOverridesAllThreeKindsWithNativeSpecificity`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`ImportAndMergeCompareSpecificityAcrossAllLocalEntryKinds`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`MergeRejectsOverflowInEachLocalEntryMap`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`AliasedEffectsComposeUsingTheSameNativeSpecification`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L105)
- [x] **Exact evidence linked** · `void Merge(const PropertyDictionary& property_dictionary, int specificity_offset = 0)` · line 63 · [`CopiesAndOverridesAllThreeKindsWithNativeSpecificity`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`ImportAndMergeCompareSpecificityAcrossAllLocalEntryKinds`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`AliasedEffectsComposeUsingTheSameNativeSpecification`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L105)
- [x] **Exact evidence linked** · `bool RemoveCustomProperty(const String& name)` · line 27 · [`CopiesAndOverridesAllThreeKindsWithNativeSpecificity`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`NamedEntriesObeyLocalLookupCopyAndRemovalRules`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L102)
- [x] **Exact evidence linked** · `void RemoveProperty(PropertyId id)` · line 20 · [`CopiesAndOverridesAllThreeKindsWithNativeSpecificity`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`RegisteredIdsAddressOrdinaryAndUnresolvedShorthandEntries`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`NamedEntriesObeyLocalLookupCopyAndRemovalRules`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`TypedLocalEntriesKeepShorthandIdsSeparateAndRespectSpecificationOwnership`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L101)
- [x] **Exact evidence linked** · `bool RemoveVarShorthand(ShorthandId id)` · line 34 · [`CopiesAndOverridesAllThreeKindsWithNativeSpecificity`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`RegisteredIdsAddressOrdinaryAndUnresolvedShorthandEntries`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`NamedEntriesObeyLocalLookupCopyAndRemovalRules`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`TypedLocalEntriesKeepShorthandIdsSeparateAndRespectSpecificationOwnership`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L103)
- [x] **Exact evidence linked** · `void SetCustomProperty(String name, Property property)` · line 25 · [`NamedEntriesObeyLocalLookupCopyAndRemovalRules`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`BatchApplyResolvesPendingShorthandsAndInvalidatesInheritedVariableUsers`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L102)
- [x] **Exact evidence linked** · `void SetProperty(PropertyId id, const Property& property)` · line 18 · [`RegisteredIdsAddressOrdinaryAndUnresolvedShorthandEntries`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`NamedEntriesObeyLocalLookupCopyAndRemovalRules`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`AliasedEffectsComposeUsingTheSameNativeSpecification`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`TypedLocalEntriesKeepShorthandIdsSeparateAndRespectSpecificationOwnership`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L101)
- [x] **Exact evidence linked** · `void SetSourceOfAllProperties(const SharedPtr<const PropertySource>& property_source)` · line 69 · [`CopiesAndOverridesAllThreeKindsWithNativeSpecificity`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`NamedEntriesObeyLocalLookupCopyAndRemovalRules`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L105)
- [x] **Exact evidence linked** · `void SetVarShorthand(ShorthandId id, Property property)` · line 32 · [`RegisteredIdsAddressOrdinaryAndUnresolvedShorthandEntries`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`NamedEntriesObeyLocalLookupCopyAndRemovalRules`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`TypedLocalEntriesKeepShorthandIdsSeparateAndRespectSpecificationOwnership`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`BatchApplyResolvesPendingShorthandsAndInvalidatesInheritedVariableUsers`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L103)

### `Core/PropertyIdSet.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertyIdSet.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Needs exact evidence** · `void Clear()` · line 33 · No exact evidence
- [ ] **Needs exact evidence** · `bool Contains(PropertyId id) const` · line 41 · No exact evidence
- [ ] **Needs exact evidence** · `bool Empty() const` · line 40 · No exact evidence
- [ ] **Needs exact evidence** · `inline PropertyIdSetIterator Erase(PropertyIdSetIterator it)` · line 78 · No exact evidence
- [ ] **Needs exact evidence** · `void Erase(PropertyId id)` · line 34 · No exact evidence
- [ ] **Needs exact evidence** · `void Insert(PropertyId id)` · line 27 · No exact evidence
- [ ] **Needs exact evidence** · `size_t Size() const` · line 43 · No exact evidence
- [ ] **Needs exact evidence** · `inline PropertyIdSetIterator begin() const` · line 73 · No exact evidence
- [ ] **Needs exact evidence** · `inline PropertyIdSetIterator end() const` · line 74 · No exact evidence

### `Core/PropertyParser.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertyParser.h) · [style-types-inventory.md](style-types-inventory.md)

- [x] **Exact evidence linked** · `virtual bool ParseValue(Property& property, const String& value, const ParameterMap& parameters) const = 0` · line 23 · [`StandaloneParsersReturnIndependentValuesWithoutRegisteringAProperty`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs), [`StandaloneManagedParserReceivesTheParameterMapAndPropagatesItsException`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs)

### `Core/PropertySpecification.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/PropertySpecification.h) · [effect-inventory.md](effect-inventory.md)

- [x] **Exact evidence linked** · `const PropertyDefinition* GetProperty(PropertyId id) const` · line 54 · [`EffectPropertyChainUsesFirstMatchForDefaultsAndDeclarations`](../tests/RmlUiSharp.Tests/EffectParserChainTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L87)
- [x] **Exact evidence linked** · `const PropertyDefinition* GetProperty(const String& property_name) const` · line 55 · [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`NamedEntriesObeyLocalLookupCopyAndRemovalRules`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L87)
- [x] **Exact evidence linked** · `const PropertyIdSet& GetRegisteredInheritedProperties() const` · line 60 · [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L88)
- [x] **Exact evidence linked** · `const PropertyIdSet& GetRegisteredProperties() const` · line 58 · [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`SparseIdsStayStableAndAutomaticRegistrationFillsTheLowestFreeSlots`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L88)
- [x] **Exact evidence linked** · `const PropertyIdSet& GetRegisteredPropertiesForcingLayout() const` · line 62 · [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L88)
- [x] **Exact evidence linked** · `const ShorthandDefinition* GetShorthand(ShorthandId id) const` · line 76 · [`LocalShorthandsExpandToDistinctOrderedIdsThroughNestedOptionalItems`](../tests/RmlUiSharp.Tests/LocalShorthandTraversalTests.cs), [`NativeEffectShorthandsUseTheirOwnLonghandIds`](../tests/RmlUiSharp.Tests/LocalShorthandTraversalTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L89)
- [x] **Exact evidence linked** · `const ShorthandDefinition* GetShorthand(const String& shorthand_name) const` · line 77 · [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`LocalShorthandsExpandToDistinctOrderedIdsThroughNestedOptionalItems`](../tests/RmlUiSharp.Tests/LocalShorthandTraversalTests.cs), [`NativeEffectShorthandsUseTheirOwnLonghandIds`](../tests/RmlUiSharp.Tests/LocalShorthandTraversalTests.cs), [`NamedEntriesObeyLocalLookupCopyAndRemovalRules`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L89)
- [x] **Exact evidence linked** · `bool ParsePropertyDeclaration(PropertyDictionary& dictionary, PropertyId property_id, const String& property_value) const` · line 82 · [`TypedDeclarationsAndDefaultsPreserveExplicitValuesAndVariableShorthands`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`RegisteredIdsAddressOrdinaryAndUnresolvedShorthandEntries`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`FillsLiveLocalDefaultsAndFormatsWithLocalNamesInIdOrder`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`RollsBackPartialShorthandsAndParserExceptionsAndPreservesPendingEntries`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`TypedDeclarationParsingPreservesVariablesAndSessionRegistrations`](../tests/RmlUiSharp.Tests/ElementStyleTests.cs), [`TypedDeclarationParsingRejectsInvalidIdsAndValues`](../tests/RmlUiSharp.Tests/ElementStyleTests.cs)
- [x] **Exact evidence linked** · `bool ParsePropertyDeclaration(PropertyDictionary& dictionary, const String& property_name, const String& property_value) const` · line 80 · [`EffectPropertyChainUsesFirstMatchForDefaultsAndDeclarations`](../tests/RmlUiSharp.Tests/EffectParserChainTests.cs), [`FillsLiveLocalDefaultsAndFormatsWithLocalNamesInIdOrder`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`RollsBackPartialShorthandsAndParserExceptionsAndPreservesPendingEntries`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs)
- [x] **Exact evidence linked** · `bool ParseShorthandDeclaration(PropertyDictionary& dictionary, ShorthandId shorthand_id, const String& property_value) const` · line 85 · [`TypedDeclarationsAndDefaultsPreserveExplicitValuesAndVariableShorthands`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`RegisteredIdsAddressOrdinaryAndUnresolvedShorthandEntries`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`SparseIdsStayStableAndAutomaticRegistrationFillsTheLowestFreeSlots`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`NativeEffectShorthandsUseTheirOwnLonghandIds`](../tests/RmlUiSharp.Tests/LocalShorthandTraversalTests.cs), [`RollsBackPartialShorthandsAndParserExceptionsAndPreservesPendingEntries`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`TypedDeclarationParsingPreservesVariablesAndSessionRegistrations`](../tests/RmlUiSharp.Tests/ElementStyleTests.cs), [`TypedDeclarationParsingRejectsInvalidIdsAndValues`](../tests/RmlUiSharp.Tests/ElementStyleTests.cs), [`ParserExceptionDoesNotRegisterOrApplyAFlexShorthandEvenWithFallback`](../tests/RmlUiSharp.Tests/FlexShorthandTests.cs), [`RejectedFlexDeclarationLeavesEarlierStylesIntact`](../tests/RmlUiSharp.Tests/FlexShorthandTests.cs)
- [x] **Exact evidence linked** · `String PropertiesToString(const PropertyDictionary& dictionary, bool include_name, char delimiter) const` · line 92 · [`FormatsOrdinaryPropertiesInNativeIdOrder`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`FillsLiveLocalDefaultsAndFormatsWithLocalNamesInIdOrder`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs)
- [x] **Exact evidence linked** · `PropertyDefinition& RegisterProperty(const String& property_name, const String& default_value, bool inherited, bool forces_layout, PropertyId id = PropertyId::Invalid)` · line 49 · [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`InvalidRegistrationsLeaveLocalNamesAvailableAndTheViewFollowsItsSessionLifetime`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`SparseIdsStayStableAndAutomaticRegistrationFillsTheLowestFreeSlots`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`FailedExplicitRegistrationsLeaveTheirNamesAndIdsAvailable`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`LocalShorthandsExpandToDistinctOrderedIdsThroughNestedOptionalItems`](../tests/RmlUiSharp.Tests/LocalShorthandTraversalTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L86)
- [x] **Exact evidence linked** · `ShorthandId RegisterShorthand(const String& shorthand_name, const String& property_names, ShorthandType type, ShorthandId id = ShorthandId::Invalid)` · line 71 · [`LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`InvalidRegistrationsLeaveLocalNamesAvailableAndTheViewFollowsItsSessionLifetime`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`SparseIdsStayStableAndAutomaticRegistrationFillsTheLowestFreeSlots`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`FailedExplicitRegistrationsLeaveTheirNamesAndIdsAvailable`](../tests/RmlUiSharp.Tests/LocalPropertySpecificationTests.cs), [`LocalShorthandsExpandToDistinctOrderedIdsThroughNestedOptionalItems`](../tests/RmlUiSharp.Tests/LocalShorthandTraversalTests.cs), [`InvalidFlexMembersDoNotConsumeLocalNameOrExplicitId`](../tests/RmlUiSharp.Tests/FlexShorthandTests.cs) · Inventory [Partial](effect-inventory.md?plain=1#L86)
- [x] **Exact evidence linked** · `void SetPropertyDefaults(PropertyDictionary& dictionary) const` · line 89 · [`TypedDeclarationsAndDefaultsPreserveExplicitValuesAndVariableShorthands`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs), [`FillsLiveLocalDefaultsAndFormatsWithLocalNamesInIdOrder`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`RollsBackPartialShorthandsAndParserExceptionsAndPreservesPendingEntries`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs), [`BuiltInEffectDictionariesUseTheirOwnLocalSpecification`](../tests/RmlUiSharp.Tests/LocalPropertyDictionaryTests.cs)

### `Core/Rectangle.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Rectangle.h) · [value-inventory.md](value-inventory.md)

- [x] **Exact evidence linked** · `Type Bottom() const` · line 37 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `Vector2Type BottomLeft() const` · line 30 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `Vector2Type BottomRight() const` · line 29 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `Vector2Type Center() const` · line 32 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `bool Contains(Vector2Type point) const` · line 65 · [`ContainsIncludesEdgesAndInteriorPointsUseNativeOverlapComparisons`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L82)
- [x] **Exact evidence linked** · `Rectangle Extend(Type v) const` · line 41 · [`BoundsCanExtendTranslateAndJoin`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`IntegerRectanglesCanExtendTranslateAndJoin`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L81)
- [x] **Exact evidence linked** · `Rectangle Extend(Vector2Type top_left, Vector2Type bottom_right) const` · line 43 · [`BoundsCanExtendTranslateAndJoin`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`IntegerRectanglesCanExtendTranslateAndJoin`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L81)
- [x] **Exact evidence linked** · `Rectangle Extend(Vector2Type v) const` · line 42 · [`BoundsCanExtendTranslateAndJoin`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`IntegerRectanglesCanExtendTranslateAndJoin`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L81)
- [x] **Exact evidence linked** · `static inline Rectangle FromCorners(Vector2Type top_left, Vector2Type bottom_right)` · line 21 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L79)
- [x] **Exact evidence linked** · `static inline Rectangle FromPosition(Vector2Type pos)` · line 18 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L79)
- [x] **Exact evidence linked** · `static inline Rectangle FromPositionSize(Vector2Type pos, Vector2Type size)` · line 19 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L79)
- [x] **Exact evidence linked** · `static inline Rectangle FromSize(Vector2Type size)` · line 20 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L79)
- [x] **Exact evidence linked** · `Type Height() const` · line 39 · [`NativeScissorTransfersTheWidthAndHeightOfNestedClips`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `Rectangle Intersect(Rectangle other) const` · line 50 · [`IntersectionClampsDisconnectedAxesAndTouchesDoNotIntersect`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L82)
- [x] **Exact evidence linked** · `Rectangle IntersectIfValid(Rectangle other) const` · line 57 · [`IntersectionClampsDisconnectedAxesAndTouchesDoNotIntersect`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`InvalidIntersectionFallbackKeepsTheReceiver`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L82)
- [x] **Exact evidence linked** · `bool Intersects(Rectangle other) const` · line 64 · [`IntersectionClampsDisconnectedAxesAndTouchesDoNotIntersect`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ContainsIncludesEdgesAndInteriorPointsUseNativeOverlapComparisons`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L82)
- [x] **Exact evidence linked** · `Rectangle Join(Rectangle other) const` · line 48 · [`BoundsCanExtendTranslateAndJoin`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`IntegerRectanglesCanExtendTranslateAndJoin`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L81)
- [x] **Exact evidence linked** · `Rectangle Join(Vector2Type p) const` · line 47 · [`BoundsCanExtendTranslateAndJoin`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`IntegerRectanglesCanExtendTranslateAndJoin`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L81)
- [x] **Exact evidence linked** · `Type Left() const` · line 34 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `static inline Rectangle MakeInvalid()` · line 22 · [`InvalidIntersectionFallbackKeepsTheReceiver`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L79)
- [x] **Exact evidence linked** · `Vector2Type Position() const` · line 24 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `Type Right() const` · line 35 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `Vector2Type Size() const` · line 25 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `Type Top() const` · line 36 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `Vector2Type TopLeft() const` · line 27 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `Vector2Type TopRight() const` · line 28 · [`BoundsFactoriesAndAccessorsUseNativeCorners`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`ClipFactoriesAndAccessorsUseNativeIntegerRounding`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)
- [x] **Exact evidence linked** · `Rectangle Translate(Vector2Type v) const` · line 45 · [`BoundsCanExtendTranslateAndJoin`](../tests/RmlUiSharp.Tests/RectangleTests.cs), [`IntegerRectanglesCanExtendTranslateAndJoin`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L81)
- [x] **Exact evidence linked** · `bool Valid() const` · line 67 · [`InvalidIntersectionFallbackKeepsTheReceiver`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L82)
- [x] **Exact evidence linked** · `Type Width() const` · line 38 · [`NativeScissorTransfersTheWidthAndHeightOfNestedClips`](../tests/RmlUiSharp.Tests/RectangleTests.cs) · Inventory [Available](value-inventory.md?plain=1#L80)

### `Core/RenderBox.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/RenderBox.h) · [style-inventory.md](style-inventory.md)

- [ ] **Needs exact evidence** · `Vector2f GetBorderOffset() const` · line 30 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L24)
- [ ] **Needs exact evidence** · `CornerSizes GetBorderRadius() const` · line 40 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L24)
- [ ] **Needs exact evidence** · `EdgeSizes GetBorderWidths() const` · line 35 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L24)
- [ ] **Needs exact evidence** · `Vector2f GetFillOffset() const` · line 27 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L24)
- [ ] **Needs exact evidence** · `Vector2f GetFillSize() const` · line 23 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L24)
- [ ] **Needs exact evidence** · `void SetBorderOffset(Vector2f value)` · line 32 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L25)
- [ ] **Needs exact evidence** · `void SetBorderRadius(CornerSizes value)` · line 42 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L25)
- [ ] **Needs exact evidence** · `void SetBorderWidths(EdgeSizes value)` · line 37 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L25)
- [ ] **Needs exact evidence** · `void SetFillSize(Vector2f value)` · line 25 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L25)

### `Core/RenderInterface.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/RenderInterface.h) · [interface-inventory.md](interface-inventory.md)

- [x] **Exact evidence linked** · `virtual CompiledFilterHandle CompileFilter(const String& name, const Dictionary& parameters)` · line 122 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`OpenGL3InvertsGradientLayerAndRestoresUnfilteredPixelsNextFrame`](../tests/RmlUiSharp.OpenGL.Tests/RendererTests.cs), [`CompiledFiltersAreAppliedInOrderOnTheirOwnerManager`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L38)
- [x] **Exact evidence linked** · `virtual CompiledGeometryHandle CompileGeometry(Span<const Vertex> vertices, Span<const int> indices) = 0` · line 40 · [`CompiledGeometryReusesImmutableVerticesWithDifferentTexturesAndDrawingState`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaRendererTests.cs), [`ShaderDrawSharesRetainedGeometryAndKeepsTheNativeParametersAndTexture`](../tests/RmlUiSharp.Tests/CompiledShaderDrawingTests.cs), [`RetainedGeometryFollowsUploadsWithoutKeepingTheTextureAlive`](../tests/RmlUiSharp.Tests/CallbackTextureDrawingTests.cs), [`SharedGeometryCompilesOnceAndResolvesTheFileForEachDocument`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs), [`CompiledMasksReplayWithTheSameHandleOrBorrowedMeshWhenScissorExpands`](../tests/RmlUiSharp.Tests/CompiledClipMaskTests.cs), [`ShaderDrawUsesOptInHandleOrMeshAndPreservesCurrentDrawArguments`](../tests/RmlUiSharp.Tests/CompiledShaderRendererTests.cs), [`ReusesManagerGeometryForMasksAndOrdinaryDrawsAcrossFrames`](../tests/RmlUiSharp.Tests/RetainedClipMaskTests.cs), [`RejectsForeignGeometryAndRestoresTheMaskAfterCallbackFailure`](../tests/RmlUiSharp.Tests/RetainedClipMaskTests.cs), [`UpdatesTheWholeListOnceAndRestoresRetainedTransformsAfterAnInnerLayer`](../tests/RmlUiSharp.Tests/RetainedClipMaskListTests.cs), [`ReusesOneRetainedMeshAtRoundedOffsetsWithTextureAndShaderOverrides`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `virtual CompiledShaderHandle CompileShader(const String& name, const Dictionary& parameters)` · line 131 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`OpenGL3InvertsGradientLayerAndRestoresUnfilteredPixelsNextFrame`](../tests/RmlUiSharp.OpenGL.Tests/RendererTests.cs), [`NamedShadersPreserveNativeFieldsAndOwnedStopsAfterRelease`](../tests/RmlUiSharp.Tests/RenderEffectTests.cs), [`ShaderDrawSharesRetainedGeometryAndKeepsTheNativeParametersAndTexture`](../tests/RmlUiSharp.Tests/CompiledShaderDrawingTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L38)
- [x] **Exact evidence linked** · `virtual void CompositeLayers(LayerHandle source, LayerHandle destination, BlendMode blend_mode, Span<const CompiledFilterHandle> filters)` · line 105 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`OpenGL3InvertsGradientLayerAndRestoresUnfilteredPixelsNextFrame`](../tests/RmlUiSharp.OpenGL.Tests/RendererTests.cs), [`LayersCaptureRmlBoxShadowAndPreserveHostPixelsAfterResize`](../tests/RmlUiSharp.SdlGpu.Tests/SdlGpuClipMaskTests.cs), [`CompiledFiltersAreAppliedInOrderOnTheirOwnerManager`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`MaskIsCapturedAfterContentAndAppendedAfterExistingFilters`](../tests/RmlUiSharp.Tests/MaskedLayerDrawingTests.cs), [`FailedDrawingAlwaysPopsOwnedLayersAndReleasesAnyCapturedMask`](../tests/RmlUiSharp.Tests/MaskedLayerDrawingTests.cs), [`CustomElementMaskPixelsFollowAlphaAfterTheContentFilter`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaEffectsTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`FailedReadPassSkipsFinalCompositeAndRestoresState`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`CustomBackdropFiltersPreviouslyDrawnPixelsWithinOnlyTheFinalClip`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaEffectsTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `virtual void EnableClipMask(bool enable)` · line 78 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`MaskReplacementIntersectionAndNestedRestorationReplayNativeGeometry`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs), [`MaskReplayFailureDuringLayerRestoreSkipsCompositeAndCleansUp`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`FailedReadPassSkipsFinalCompositeAndRestoresState`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`CompiledMasksReplayWithTheSameHandleOrBorrowedMeshWhenScissorExpands`](../tests/RmlUiSharp.Tests/CompiledClipMaskTests.cs), [`CompiledMaskCallbackFailureReleasesTheHandleAndRestoresState`](../tests/RmlUiSharp.Tests/CompiledClipMaskTests.cs), [`ReusesManagerGeometryForMasksAndOrdinaryDrawsAcrossFrames`](../tests/RmlUiSharp.Tests/RetainedClipMaskTests.cs), [`RejectsForeignGeometryAndRestoresTheMaskAfterCallbackFailure`](../tests/RmlUiSharp.Tests/RetainedClipMaskTests.cs), [`UpdatesTheWholeListOnceAndRestoresRetainedTransformsAfterAnInnerLayer`](../tests/RmlUiSharp.Tests/RetainedClipMaskListTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L36)
- [x] **Exact evidence linked** · `virtual void EnableScissorRegion(bool enable) = 0` · line 66 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`FailedReadPassSkipsFinalCompositeAndRestoresState`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`CompiledMasksReplayWithTheSameHandleOrBorrowedMeshWhenScissorExpands`](../tests/RmlUiSharp.Tests/CompiledClipMaskTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L35)
- [x] **Exact evidence linked** · `virtual TextureHandle GenerateTexture(Span<const byte> source, Vector2i source_dimensions) = 0` · line 59 · [`CopiedPixelsUploadLazilyRetryAndReleaseOnce`](../tests/RmlUiSharp.Tests/CallbackTextureTests.cs), [`InterpolatesScaledTextureIncludingAcrossItsEdges`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaRendererTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `virtual TextureHandle LoadTexture(Vector2i& texture_dimensions, const String& source) = 0` · line 54 · [`CustomFontOverflowRemeasuresWholeScalarsAndDrawsOnlyTheAbbreviatedRun`](../tests/RmlUiSharp.Tests/FontTests.cs), [`RepeatsRcssDecoratorTextureAcrossBothAxes`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaRendererTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `virtual void PopLayer()` · line 107 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`OpenGL3InvertsGradientLayerAndRestoresUnfilteredPixelsNextFrame`](../tests/RmlUiSharp.OpenGL.Tests/RendererTests.cs), [`LayersCaptureRmlBoxShadowAndPreserveHostPixelsAfterResize`](../tests/RmlUiSharp.SdlGpu.Tests/SdlGpuClipMaskTests.cs), [`CompiledFiltersAreAppliedInOrderOnTheirOwnerManager`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`MaskReplayFailureDuringLayerRestoreSkipsCompositeAndCleansUp`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs), [`ThrowingBackendDiscardsLayerRestoresScissorAndCanRetry`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs), [`MaskIsCapturedAfterContentAndAppendedAfterExistingFilters`](../tests/RmlUiSharp.Tests/MaskedLayerDrawingTests.cs), [`FailedDrawingAlwaysPopsOwnedLayersAndReleasesAnyCapturedMask`](../tests/RmlUiSharp.Tests/MaskedLayerDrawingTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`FailedReadPassSkipsFinalCompositeAndRestoresState`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`OffscreenCaptureSurvivesItsLayerAndRestoresStateAfterFailureAndRetry`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `virtual LayerHandle PushLayer()` · line 98 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`OpenGL3InvertsGradientLayerAndRestoresUnfilteredPixelsNextFrame`](../tests/RmlUiSharp.OpenGL.Tests/RendererTests.cs), [`LayersCaptureRmlBoxShadowAndPreserveHostPixelsAfterResize`](../tests/RmlUiSharp.SdlGpu.Tests/SdlGpuClipMaskTests.cs), [`CompiledFiltersAreAppliedInOrderOnTheirOwnerManager`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`MaskIsCapturedAfterContentAndAppendedAfterExistingFilters`](../tests/RmlUiSharp.Tests/MaskedLayerDrawingTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`OffscreenCaptureSurvivesItsLayerAndRestoresStateAfterFailureAndRetry`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `virtual void ReleaseFilter(CompiledFilterHandle filter)` · line 125 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`CompiledFiltersAreAppliedInOrderOnTheirOwnerManager`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`MaskIsCapturedAfterContentAndAppendedAfterExistingFilters`](../tests/RmlUiSharp.Tests/MaskedLayerDrawingTests.cs), [`FailedDrawingAlwaysPopsOwnedLayersAndReleasesAnyCapturedMask`](../tests/RmlUiSharp.Tests/MaskedLayerDrawingTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L38)
- [x] **Exact evidence linked** · `virtual void ReleaseGeometry(CompiledGeometryHandle geometry) = 0` · line 48 · [`CompiledGeometryReusesImmutableVerticesWithDifferentTexturesAndDrawingState`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaRendererTests.cs), [`TemporaryShaderGeometryAndManagerRetirementReleaseEachResource`](../tests/RmlUiSharp.Tests/CompiledShaderDrawingTests.cs), [`RetainedGeometryFollowsUploadsWithoutKeepingTheTextureAlive`](../tests/RmlUiSharp.Tests/CallbackTextureDrawingTests.cs), [`TransientDrawRejectsAnotherRenderManagerBeforeUploading`](../tests/RmlUiSharp.Tests/CallbackTextureDrawingTests.cs), [`SharedGeometryCompilesOnceAndResolvesTheFileForEachDocument`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs), [`CompiledMasksReplayWithTheSameHandleOrBorrowedMeshWhenScissorExpands`](../tests/RmlUiSharp.Tests/CompiledClipMaskTests.cs), [`CompiledMaskCallbackFailureReleasesTheHandleAndRestoresState`](../tests/RmlUiSharp.Tests/CompiledClipMaskTests.cs), [`ShaderDrawUsesOptInHandleOrMeshAndPreservesCurrentDrawArguments`](../tests/RmlUiSharp.Tests/CompiledShaderRendererTests.cs), [`FailedCompiledShaderCallbackReleasesTemporaryGeometryWithoutRepeatingTheDraw`](../tests/RmlUiSharp.Tests/CompiledShaderRendererTests.cs), [`ReusesManagerGeometryForMasksAndOrdinaryDrawsAcrossFrames`](../tests/RmlUiSharp.Tests/RetainedClipMaskTests.cs), [`UpdatesTheWholeListOnceAndRestoresRetainedTransformsAfterAnInnerLayer`](../tests/RmlUiSharp.Tests/RetainedClipMaskListTests.cs), [`ReusesOneRetainedMeshAtRoundedOffsetsWithTextureAndShaderOverrides`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `virtual void ReleaseShader(CompiledShaderHandle shader)` · line 140 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`ShaderDrawSharesRetainedGeometryAndKeepsTheNativeParametersAndTexture`](../tests/RmlUiSharp.Tests/CompiledShaderDrawingTests.cs), [`TemporaryShaderGeometryAndManagerRetirementReleaseEachResource`](../tests/RmlUiSharp.Tests/CompiledShaderDrawingTests.cs), [`ShaderDrawUsesOptInHandleOrMeshAndPreservesCurrentDrawArguments`](../tests/RmlUiSharp.Tests/CompiledShaderRendererTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L38)
- [x] **Exact evidence linked** · `virtual void ReleaseTexture(TextureHandle texture) = 0` · line 62 · [`RetainedGeometryFollowsUploadsWithoutKeepingTheTextureAlive`](../tests/RmlUiSharp.Tests/CallbackTextureDrawingTests.cs), [`CaptureUsesActiveScissorAndExpiresWithoutCapturingAnotherLayer`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs), [`RejectedGlyphTextureIsReleasedOnItsRendererAndTheDrawCanRetry`](../tests/RmlUiSharp.Tests/FontTests.cs), [`OffscreenCaptureSurvivesItsLayerAndRestoresStateAfterFailureAndRetry`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L34)
- [x] **Exact evidence linked** · `virtual void RenderGeometry(CompiledGeometryHandle geometry, Vector2f translation, TextureHandle texture) = 0` · line 45 · [`CompiledGeometryReusesImmutableVerticesWithDifferentTexturesAndDrawingState`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaRendererTests.cs), [`ShaderDrawSharesRetainedGeometryAndKeepsTheNativeParametersAndTexture`](../tests/RmlUiSharp.Tests/CompiledShaderDrawingTests.cs), [`RetainedGeometryFollowsUploadsWithoutKeepingTheTextureAlive`](../tests/RmlUiSharp.Tests/CallbackTextureDrawingTests.cs), [`TransientDrawRejectsAnotherRenderManagerBeforeUploading`](../tests/RmlUiSharp.Tests/CallbackTextureDrawingTests.cs), [`SharedGeometryCompilesOnceAndResolvesTheFileForEachDocument`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs), [`ShaderDrawUsesOptInHandleOrMeshAndPreservesCurrentDrawArguments`](../tests/RmlUiSharp.Tests/CompiledShaderRendererTests.cs), [`ReusesManagerGeometryForMasksAndOrdinaryDrawsAcrossFrames`](../tests/RmlUiSharp.Tests/RetainedClipMaskTests.cs), [`CustomFontOverflowRemeasuresWholeScalarsAndDrawsOnlyTheAbbreviatedRun`](../tests/RmlUiSharp.Tests/FontTests.cs), [`ReusesOneRetainedMeshAtRoundedOffsetsWithTextureAndShaderOverrides`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs), [`InterpolatesScaledTextureIncludingAcrossItsEdges`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaRendererTests.cs), [`RepeatsRcssDecoratorTextureAcrossBothAxes`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaRendererTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `virtual void RenderShader(CompiledShaderHandle shader, CompiledGeometryHandle geometry, Vector2f translation, TextureHandle texture)` · line 137 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`OpenGL3InvertsGradientLayerAndRestoresUnfilteredPixelsNextFrame`](../tests/RmlUiSharp.OpenGL.Tests/RendererTests.cs), [`ShaderDrawSharesRetainedGeometryAndKeepsTheNativeParametersAndTexture`](../tests/RmlUiSharp.Tests/CompiledShaderDrawingTests.cs), [`TemporaryShaderGeometryAndManagerRetirementReleaseEachResource`](../tests/RmlUiSharp.Tests/CompiledShaderDrawingTests.cs), [`ShaderDrawUsesOptInHandleOrMeshAndPreservesCurrentDrawArguments`](../tests/RmlUiSharp.Tests/CompiledShaderRendererTests.cs), [`FailedCompiledShaderCallbackReleasesTemporaryGeometryWithoutRepeatingTheDraw`](../tests/RmlUiSharp.Tests/CompiledShaderRendererTests.cs), [`ReusesOneRetainedMeshAtRoundedOffsetsWithTextureAndShaderOverrides`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs), [`CreationUsesVertexAlphaWithoutTintingTheProceduralColor`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaEffectsTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L38)
- [x] **Exact evidence linked** · `virtual void RenderToClipMask(ClipMaskOperation operation, CompiledGeometryHandle geometry, Vector2f translation)` · line 86 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`MaskReplacementIntersectionAndNestedRestorationReplayNativeGeometry`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs), [`ScissorExpansionAndWiderLayerRestorationReplayTheExistingMask`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs), [`MaskReplayFailureDuringLayerRestoreSkipsCompositeAndCleansUp`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs), [`CompiledMasksReplayWithTheSameHandleOrBorrowedMeshWhenScissorExpands`](../tests/RmlUiSharp.Tests/CompiledClipMaskTests.cs), [`CompiledMaskCallbackFailureReleasesTheHandleAndRestoresState`](../tests/RmlUiSharp.Tests/CompiledClipMaskTests.cs), [`ReusesManagerGeometryForMasksAndOrdinaryDrawsAcrossFrames`](../tests/RmlUiSharp.Tests/RetainedClipMaskTests.cs), [`RejectsForeignGeometryAndRestoresTheMaskAfterCallbackFailure`](../tests/RmlUiSharp.Tests/RetainedClipMaskTests.cs), [`UpdatesTheWholeListOnceAndRestoresRetainedTransformsAfterAnInnerLayer`](../tests/RmlUiSharp.Tests/RetainedClipMaskListTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L36)
- [x] **Exact evidence linked** · `virtual CompiledFilterHandle SaveLayerAsMaskImage()` · line 116 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`MaskIsCapturedAfterContentAndAppendedAfterExistingFilters`](../tests/RmlUiSharp.Tests/MaskedLayerDrawingTests.cs), [`FailedDrawingAlwaysPopsOwnedLayersAndReleasesAnyCapturedMask`](../tests/RmlUiSharp.Tests/MaskedLayerDrawingTests.cs), [`CustomElementMaskPixelsFollowAlphaAfterTheContentFilter`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaEffectsTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `virtual TextureHandle SaveLayerAsTexture()` · line 112 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`LayersCaptureRmlBoxShadowAndPreserveHostPixelsAfterResize`](../tests/RmlUiSharp.SdlGpu.Tests/SdlGpuClipMaskTests.cs), [`CaptureUsesActiveScissorAndExpiresWithoutCapturingAnotherLayer`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs), [`BackendDeclinesCaptureAndForeignManagerCannotStartIt`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs), [`ThrowingBackendDiscardsLayerRestoresScissorAndCanRetry`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs), [`OffscreenCaptureSurvivesItsLayerAndRestoresStateAfterFailureAndRetry`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L37)
- [x] **Exact evidence linked** · `virtual void SetScissorRegion(Rectanglei region) = 0` · line 70 · [`RendersLayersCapturesAndFiltersOnDevice`](../tests/RmlUiSharp.MonoGame.Tests/GraphicsTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`CustomBackdropFiltersPreviouslyDrawnPixelsWithinOnlyTheFinalClip`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaEffectsTests.cs), [`CompiledMasksReplayWithTheSameHandleOrBorrowedMeshWhenScissorExpands`](../tests/RmlUiSharp.Tests/CompiledClipMaskTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L35)
- [x] **Exact evidence linked** · `virtual void SetTransform(const Matrix4f* transform)` · line 93 · [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`NativeRcssOrderAndCustomDrawUseTheSameRendererMatrixLayout`](../tests/RmlUiSharp.Tests/MatrixTests.cs), [`CompiledMasksReplayWithTheSameHandleOrBorrowedMeshWhenScissorExpands`](../tests/RmlUiSharp.Tests/CompiledClipMaskTests.cs), [`UpdatesTheWholeListOnceAndRestoresRetainedTransformsAfterAnInnerLayer`](../tests/RmlUiSharp.Tests/RetainedClipMaskListTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L36)

### `Core/RenderInterfaceCompatibility.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/RenderInterfaceCompatibility.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Needs exact evidence** · `CompiledGeometryHandle CompileGeometry(Span<const Vertex> vertices, Span<const int> indices) override` · line 59 · No exact evidence
- [ ] **Needs exact evidence** · `virtual CompiledGeometryHandle CompileGeometry(Vertex* vertices, int num_vertices, int* indices, int num_indices, TextureHandle texture)` · line 34 · No exact evidence
- [ ] **Needs exact evidence** · `void EnableClipMask(bool enable) override` · line 70 · No exact evidence
- [ ] **Needs exact evidence** · `virtual void EnableScissorRegion(bool enable) = 0` · line 38 · No exact evidence
- [ ] **Needs exact evidence** · `void EnableScissorRegion(bool enable) override` · line 63 · No exact evidence
- [ ] **Needs exact evidence** · `TextureHandle GenerateTexture(Span<const byte> source_data, Vector2i source_dimensions) override` · line 67 · No exact evidence
- [ ] **Needs exact evidence** · `virtual bool GenerateTexture(TextureHandle& texture_handle, const byte* source, const Vector2i& source_dimensions)` · line 42 · No exact evidence
- [ ] **Needs exact evidence** · `RenderInterface* GetAdaptedInterface()` · line 47 · No exact evidence
- [ ] **Needs exact evidence** · `TextureHandle LoadTexture(Vector2i& texture_dimensions, const String& source) override` · line 66 · No exact evidence
- [ ] **Needs exact evidence** · `virtual bool LoadTexture(TextureHandle& texture_handle, Vector2i& texture_dimensions, const String& source)` · line 41 · No exact evidence
- [ ] **Needs exact evidence** · `virtual void ReleaseCompiledGeometry(CompiledGeometryHandle geometry)` · line 36 · No exact evidence
- [ ] **Needs exact evidence** · `void ReleaseGeometry(CompiledGeometryHandle handle) override` · line 61 · No exact evidence
- [ ] **Needs exact evidence** · `virtual void ReleaseTexture(TextureHandle texture)` · line 43 · No exact evidence
- [ ] **Needs exact evidence** · `void ReleaseTexture(TextureHandle texture_handle) override` · line 68 · No exact evidence
- [ ] **Needs exact evidence** · `virtual void RenderCompiledGeometry(CompiledGeometryHandle geometry, const Vector2f& translation)` · line 35 · No exact evidence
- [ ] **Needs exact evidence** · `virtual void RenderGeometry(Vertex* vertices, int num_vertices, int* indices, int num_indices, TextureHandle texture, const Vector2f& translation) = 0` · line 31 · No exact evidence
- [ ] **Needs exact evidence** · `void RenderGeometry(CompiledGeometryHandle handle, Vector2f translation, TextureHandle texture) override` · line 60 · No exact evidence
- [ ] **Needs exact evidence** · `void RenderToClipMask(ClipMaskOperation operation, CompiledGeometryHandle geometry, Vector2f translation) override` · line 71 · No exact evidence
- [ ] **Needs exact evidence** · `virtual void SetScissorRegion(int x, int y, int width, int height) = 0` · line 39 · No exact evidence
- [ ] **Needs exact evidence** · `void SetScissorRegion(Rectanglei region) override` · line 64 · No exact evidence
- [ ] **Needs exact evidence** · `virtual void SetTransform(const Matrix4f* transform)` · line 45 · No exact evidence
- [ ] **Needs exact evidence** · `void SetTransform(const Matrix4f* transform) override` · line 73 · No exact evidence

### `Core/RenderManager.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/RenderManager.h) · [graphics-inventory.md](graphics-inventory.md)

- [x] **Exact evidence linked** · `CompiledFilter CompileFilter(const String& name, const Dictionary& parameters)` · line 75 · [`CompiledFiltersAreAppliedInOrderOnTheirOwnerManager`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L19)
- [x] **Exact evidence linked** · `CompiledShader CompileShader(const String& name, const Dictionary& parameters)` · line 76 · [`ShaderDrawSharesRetainedGeometryAndKeepsTheNativeParametersAndTexture`](../tests/RmlUiSharp.Tests/CompiledShaderDrawingTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L19)
- [x] **Exact evidence linked** · `void CompositeLayers(LayerHandle source, LayerHandle destination, BlendMode blend_mode, Span<const CompiledFilterHandle> filters)` · line 79 · [`CompiledFiltersAreAppliedInOrderOnTheirOwnerManager`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`ThrowingDrawDiscardsLayerAndRejectsReleaseDuringItsScope`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`MaskIsCapturedAfterContentAndAppendedAfterExistingFilters`](../tests/RmlUiSharp.Tests/MaskedLayerDrawingTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`EnclosingLayerCanSupplyBackdropButAPartiallyClearedSourceCannot`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`InPlaceLayerFilterReplacesPixelsBeforeCapture`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaEffectsTests.cs), [`NativeLayerUsesItsPushTimeScissorAfterTheCallbackExpandsItsOwnScissor`](../tests/RmlUiSharp.Tests/ExplicitLayerCompositeTests.cs), [`CompositesBaseAndGrandparentPixelsAndKeepsDrawingIntoTheCurrentLayer`](../tests/RmlUiSharp.SkiaSharp.Tests/SkiaLayerCompositeTests.cs) · Inventory [Partial](graphics-inventory.md?plain=1#L20)
- [x] **Exact evidence linked** · `void DisableClipMask()` · line 58 · [`MaskReplacementIntersectionAndNestedRestorationReplayNativeGeometry`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L14)
- [x] **Exact evidence linked** · `void DisableScissorRegion()` · line 54 · [`ReplacingAndDisablingScissorClampsToTheViewportAndRestoresTheCallbackState`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L13)
- [x] **Exact evidence linked** · `LayerHandle GetNextLayer() const` · line 83 · [`ReportsBaseAndNestedLayerTargetsWithoutChangingTheStack`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L22)
- [x] **Exact evidence linked** · `Rectanglei GetScissorRegion() const` · line 56 · [`ScissorAndTransformOverridesStayInsideTheCallback`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs), [`FirstScissorUsesViewportWhenClippingIsDisabled`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs), [`ReplacingAndDisablingScissorClampsToTheViewportAndRestoresTheCallbackState`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L13)
- [x] **Exact evidence linked** · `const RenderState& GetState() const` · line 66 · [`ScissorAndTransformOverridesStayInsideTheCallback`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs), [`NativeOwnAndAncestorClippingRestoresActualMasks`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`NativeRcssOrderAndCustomDrawUseTheSameRendererMatrixLayout`](../tests/RmlUiSharp.Tests/MatrixTests.cs), [`NestedDrawingStateRestoresRetainedClippingAndTransformWithoutPushingALayer`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs), [`ActiveClipMaskSnapshotCopiesInheritedAndCustomMasksWithoutRendererCalls`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs) · Inventory [Partial](graphics-inventory.md?plain=1#L16)
- [x] **Exact evidence linked** · `LayerHandle GetTopLayer() const` · line 82 · [`ReportsBaseAndNestedLayerTargetsWithoutChangingTheStack`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs), [`CompiledFiltersAreAppliedInOrderOnTheirOwnerManager`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`FailedNestedLayerPushKeepsTheEnclosingLayerIntact`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`EnclosingLayerCanSupplyBackdropButAPartiallyClearedSourceCannot`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L22)
- [x] **Exact evidence linked** · `Vector2i GetViewport() const` · line 52 · [`ViewportTracksTheLastContextToResizeOrRenderOnTheSharedManager`](../tests/RmlUiSharp.Tests/RenderManagerTests.cs), [`ScissorAndTransformOverridesStayInsideTheCallback`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L11)
- [x] **Exact evidence linked** · `Texture LoadTexture(const String& source, const String& document_path = String())` · line 72 · [`ThrowingPathResolverLeavesTextureUnresolvedUntilRetry`](../tests/RmlUiSharp.Tests/RenderManagerTests.cs), [`SharedGeometryCompilesOnceAndResolvesTheFileForEachDocument`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs), [`RetainedDecoratorMeshBorrowsAFileTextureWithoutChangingItsDefaultReplay`](../tests/RmlUiSharp.Tests/DecoratorFrameTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L18)
- [x] **Exact evidence linked** · `CallbackTexture MakeCallbackTexture(CallbackTextureFunction callback)` · line 73 · [`CopiedPixelsUploadLazilyRetryAndReleaseOnce`](../tests/RmlUiSharp.Tests/CallbackTextureTests.cs), [`RetainedGeometryFollowsUploadsWithoutKeepingTheTextureAlive`](../tests/RmlUiSharp.Tests/CallbackTextureDrawingTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L18)
- [x] **Exact evidence linked** · `Geometry MakeGeometry(Mesh&& mesh)` · line 70 · [`ShaderDrawSharesRetainedGeometryAndKeepsTheNativeParametersAndTexture`](../tests/RmlUiSharp.Tests/CompiledShaderDrawingTests.cs), [`RetainedGeometryFollowsUploadsWithoutKeepingTheTextureAlive`](../tests/RmlUiSharp.Tests/CallbackTextureDrawingTests.cs), [`SharedGeometryCompilesOnceAndResolvesTheFileForEachDocument`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs), [`ReusesManagerGeometryForMasksAndOrdinaryDrawsAcrossFrames`](../tests/RmlUiSharp.Tests/RetainedClipMaskTests.cs), [`UpdatesTheWholeListOnceAndRestoresRetainedTransformsAfterAnInnerLayer`](../tests/RmlUiSharp.Tests/RetainedClipMaskListTests.cs), [`ReplacingMeshPreservesSharedGeometryAndReleasesOnlyItsOldCompilation`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L17)
- [x] **Exact evidence linked** · `void PopLayer()` · line 80 · [`CompiledFiltersAreAppliedInOrderOnTheirOwnerManager`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`FailedNestedLayerPushKeepsTheEnclosingLayerIntact`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`ThrowingDrawDiscardsLayerAndRejectsReleaseDuringItsScope`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`ScissorRestoreFailureDiscardsTheLayerBeforeCompositing`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`EnclosingLayerCanSupplyBackdropButAPartiallyClearedSourceCannot`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`OffscreenCaptureSurvivesItsLayerAndRestoresStateAfterFailureAndRetry`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs), [`FailingSecondIntersectionRestoresParentAndDiscardsLayerBeforeRetry`](../tests/RmlUiSharp.Tests/RetainedClipMaskListTests.cs) · Inventory [Partial](graphics-inventory.md?plain=1#L20)
- [ ] **Needs exact evidence** · `void PrepareRender(Vector2i dimensions)` · line 50 · No exact evidence
- [x] **Exact evidence linked** · `LayerHandle PushLayer()` · line 78 · [`CompiledFiltersAreAppliedInOrderOnTheirOwnerManager`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`FailedNestedLayerPushKeepsTheEnclosingLayerIntact`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`EnclosingLayerCanSupplyBackdropButAPartiallyClearedSourceCannot`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`OffscreenCaptureSurvivesItsLayerAndRestoresStateAfterFailureAndRetry`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs), [`FailingSecondIntersectionRestoresParentAndDiscardsLayerBeforeRetry`](../tests/RmlUiSharp.Tests/RetainedClipMaskListTests.cs) · Inventory [Partial](graphics-inventory.md?plain=1#L20)
- [x] **Exact evidence linked** · `void ResetState()` · line 68 · [`ContextRenderResetsNativeClipAndTransformAfterTheLastDraw`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs) · Inventory [Partial](graphics-inventory.md?plain=1#L16)
- [x] **Exact evidence linked** · `CompiledFilter SaveLayerAsMaskImage()` · line 85 · [`MaskIsCapturedAfterContentAndAppendedAfterExistingFilters`](../tests/RmlUiSharp.Tests/MaskedLayerDrawingTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L21)
- [x] **Exact evidence linked** · `void SetClipMask(ClipMaskGeometryList clip_elements)` · line 59 · [`NativeOwnAndAncestorClippingRestoresActualMasks`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs), [`MaskReplacementIntersectionAndNestedRestorationReplayNativeGeometry`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs), [`UpdatesTheWholeListOnceAndRestoresRetainedTransformsAfterAnInnerLayer`](../tests/RmlUiSharp.Tests/RetainedClipMaskListTests.cs), [`FailingSecondIntersectionRestoresParentAndDiscardsLayerBeforeRetry`](../tests/RmlUiSharp.Tests/RetainedClipMaskListTests.cs), [`NestedDrawingStateRestoresRetainedClippingAndTransformWithoutPushingALayer`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L14)
- [x] **Exact evidence linked** · `void SetClipMask(ClipMaskOperation operation, Geometry* geometry, Vector2f translation)` · line 60 · [`ReusesManagerGeometryForMasksAndOrdinaryDrawsAcrossFrames`](../tests/RmlUiSharp.Tests/RetainedClipMaskTests.cs), [`RejectsForeignGeometryAndRestoresTheMaskAfterCallbackFailure`](../tests/RmlUiSharp.Tests/RetainedClipMaskTests.cs), [`ReplaysTheSameRetainedMaskWithIdentityTransformAfterScissorAndLayerRestores`](../tests/RmlUiSharp.Tests/RetainedClipMaskTests.cs), [`RejectsAnInvalidTailBeforeReplacingTheActiveMask`](../tests/RmlUiSharp.Tests/RetainedClipMaskListTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L14)
- [x] **Exact evidence linked** · `void SetScissorRegion(Rectanglei region)` · line 55 · [`ScissorAndTransformOverridesStayInsideTheCallback`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs), [`FirstScissorUsesViewportWhenClippingIsDisabled`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs), [`ReplacingAndDisablingScissorClampsToTheViewportAndRestoresTheCallbackState`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L13)
- [x] **Exact evidence linked** · `void SetState(const RenderState& next)` · line 67 · [`NativeOwnAndAncestorClippingRestoresActualMasks`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs), [`CompiledFiltersAreAppliedInOrderOnTheirOwnerManager`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`ScissorRestoreFailureDiscardsTheLayerBeforeCompositing`](../tests/RmlUiSharp.Tests/CompiledFilterLayerTests.cs), [`MaskReplacementIntersectionAndNestedRestorationReplayNativeGeometry`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`OffscreenCaptureSurvivesItsLayerAndRestoresStateAfterFailureAndRetry`](../tests/RmlUiSharp.Tests/LayerCaptureTests.cs), [`NestedDrawingStateRestoresRetainedClippingAndTransformWithoutPushingALayer`](../tests/RmlUiSharp.Tests/ElementMaskDrawingTests.cs) · Inventory [Partial](graphics-inventory.md?plain=1#L16)
- [x] **Exact evidence linked** · `void SetTransform(const Matrix4f* new_transform)` · line 62 · [`ScissorAndTransformOverridesStayInsideTheCallback`](../tests/RmlUiSharp.Tests/ElementRenderStateTests.cs), [`SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping`](../tests/RmlUiSharp.Tests/BackdropDrawingTests.cs), [`NativeRcssOrderAndCustomDrawUseTheSameRendererMatrixLayout`](../tests/RmlUiSharp.Tests/MatrixTests.cs) · Inventory [Partial](graphics-inventory.md?plain=1#L15)
- [ ] **Needs exact evidence** · `void SetViewport(Vector2i dimensions)` · line 51 · No exact evidence

### `Core/ScriptInterface.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ScriptInterface.h) · [extension-inventory.md](extension-inventory.md)

- [x] **Exact evidence linked** · `virtual ScriptObject GetScriptObject() const` · line 19 · [`ScriptAssociationIsSnapshottedAndRetainedUntilNativeRelease`](../tests/RmlUiSharp.Tests/ElementScriptObjectTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L32)

### `Core/Span.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Span.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Needs exact evidence** · `T* begin() const` · line 33 · No exact evidence
- [ ] **Needs exact evidence** · `T* data() const` · line 29 · No exact evidence
- [ ] **Needs exact evidence** · `bool empty() const` · line 31 · No exact evidence
- [ ] **Needs exact evidence** · `T* end() const` · line 34 · No exact evidence
- [ ] **Needs exact evidence** · `size_t size() const` · line 30 · No exact evidence

### `Core/Spritesheet.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Spritesheet.h) · [effect-inventory.md](effect-inventory.md)

- [x] **Exact evidence linked** · `bool AddSpriteSheet(const String& name, const String& image_source, const String& definition_source, int definition_line_number, float display_scale, const SpriteDefinitionList& sprite_definitions)` · line 36 · [`ListOwnsItsDefinitionsAndMergeOverwritesOnlyMatchingNames`](../tests/RmlUiSharp.Tests/SpriteSheetListTests.cs), [`AuthoredSheetsResolveTheWinningAtlasRelativeToItsDeclarationOnEachRenderer`](../tests/RmlUiSharp.Tests/SpriteSheetListTests.cs), [`ReplacingAndRemovingDeclarationsUpdatesManagedAndCompiledSpritePrecedence`](../tests/RmlUiSharp.Tests/SpriteSheetListTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L114)
- [x] **Exact evidence linked** · `const Sprite* GetSprite(const String& name) const` · line 41 · [`ListOwnsItsDefinitionsAndMergeOverwritesOnlyMatchingNames`](../tests/RmlUiSharp.Tests/SpriteSheetListTests.cs), [`AuthoredSheetsResolveTheWinningAtlasRelativeToItsDeclarationOnEachRenderer`](../tests/RmlUiSharp.Tests/SpriteSheetListTests.cs), [`ReplacingAndRemovingDeclarationsUpdatesManagedAndCompiledSpritePrecedence`](../tests/RmlUiSharp.Tests/SpriteSheetListTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L113)
- [x] **Exact evidence linked** · `void Merge(const SpritesheetList& other)` · line 44 · [`ListOwnsItsDefinitionsAndMergeOverwritesOnlyMatchingNames`](../tests/RmlUiSharp.Tests/SpriteSheetListTests.cs), [`AuthoredSheetsResolveTheWinningAtlasRelativeToItsDeclarationOnEachRenderer`](../tests/RmlUiSharp.Tests/SpriteSheetListTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L114)
- [x] **Exact evidence linked** · `size_t NumSpriteSheets() const` · line 47 · [`ListOwnsItsDefinitionsAndMergeOverwritesOnlyMatchingNames`](../tests/RmlUiSharp.Tests/SpriteSheetListTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L114)
- [x] **Exact evidence linked** · `size_t NumSprites() const` · line 48 · [`ListOwnsItsDefinitionsAndMergeOverwritesOnlyMatchingNames`](../tests/RmlUiSharp.Tests/SpriteSheetListTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L114)
- [x] **Exact evidence linked** · `void Reserve(size_t size_sprite_sheets, size_t size_sprites)` · line 46 · [`ListOwnsItsDefinitionsAndMergeOverwritesOnlyMatchingNames`](../tests/RmlUiSharp.Tests/SpriteSheetListTests.cs) · Inventory [Available](effect-inventory.md?plain=1#L114)

### `Core/StableVector.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StableVector.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Needs exact evidence** · `void clear()` · line 46 · No exact evidence
- [ ] **Needs exact evidence** · `bool empty() const` · line 41 · No exact evidence
- [ ] **Needs exact evidence** · `T erase(StableVectorIndex index)` · line 51 · No exact evidence
- [ ] **Needs exact evidence** · `void for_each(Func&& func)` · line 71 · No exact evidence
- [ ] **Needs exact evidence** · `StableVectorIndex insert(T value)` · line 23 · No exact evidence
- [ ] **Needs exact evidence** · `void reserve(size_t reserve_size)` · line 44 · No exact evidence
- [ ] **Needs exact evidence** · `size_t size() const` · line 42 · No exact evidence

### `Core/Stream.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Stream.h) · [factory-inventory.md](factory-inventory.md)

- [ ] **Needs exact evidence** · `virtual void Close()` · line 32 · No exact evidence · Inventory [Available](factory-inventory.md?plain=1#L92)
- [x] **Exact evidence linked** · `const URL& GetSourceURL() const` · line 38 · [`DocumentReadsFromCurrentPositionAndResolvesAssetsUsingTheSelectedSource`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L93)
- [x] **Exact evidence linked** · `int GetStreamMode() const` · line 35 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L93)
- [x] **Exact evidence linked** · `virtual bool IsEOS() const` · line 41 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L93)
- [x] **Exact evidence linked** · `virtual bool IsReadReady() = 0` · line 85 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L94)
- [x] **Exact evidence linked** · `virtual bool IsWriteReady() = 0` · line 89 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L94)
- [x] **Exact evidence linked** · `virtual size_t Length() const = 0` · line 44 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L92)
- [x] **Exact evidence linked** · `virtual size_t Peek(void* buffer, size_t bytes) const` · line 58 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L93)
- [x] **Exact evidence linked** · `virtual size_t PopBack(size_t bytes)` · line 80 · [`DequeOperationsAndRangeEraseKeepAnAddressableCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L94)
- [x] **Exact evidence linked** · `virtual size_t PopFront(size_t bytes)` · line 78 · [`DequeOperationsAndRangeEraseKeepAnAddressableCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L94)
- [x] **Exact evidence linked** · `virtual size_t PushBack(const void* buffer, size_t bytes)` · line 75 · [`DequeOperationsAndRangeEraseKeepAnAddressableCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L94)
- [x] **Exact evidence linked** · `virtual size_t PushFront(const void* buffer, size_t bytes)` · line 73 · [`DequeOperationsAndRangeEraseKeepAnAddressableCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L94)
- [x] **Exact evidence linked** · `virtual size_t Read(Stream* stream, size_t bytes) const` · line 54 · [`BoundedTransfersAdvanceBothStreamsAndKeepTheirOwnership`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L92)
- [ ] **Needs exact evidence** · `virtual size_t Read(String& buffer, size_t bytes) const` · line 56 · No exact evidence · Inventory [Available](factory-inventory.md?plain=1#L92)
- [x] **Exact evidence linked** · `virtual size_t Read(void* buffer, size_t bytes) const = 0` · line 52 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L92)
- [ ] **Needs exact evidence** · `virtual bool Seek(long offset, int origin) const = 0` · line 49 · No exact evidence · Inventory [Available](factory-inventory.md?plain=1#L92)
- [x] **Exact evidence linked** · `virtual size_t Tell() const = 0` · line 47 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L92)
- [ ] **Needs exact evidence** · `virtual size_t Truncate(size_t bytes) = 0` · line 70 · No exact evidence · Inventory [Available](factory-inventory.md?plain=1#L94)
- [x] **Exact evidence linked** · `virtual size_t Write(const Stream* stream, size_t bytes)` · line 63 · [`BoundedTransfersAdvanceBothStreamsAndKeepTheirOwnership`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L94)
- [ ] **Needs exact evidence** · `virtual size_t Write(const String& string)` · line 67 · No exact evidence · Inventory [Available](factory-inventory.md?plain=1#L94)
- [ ] **Needs exact evidence** · `virtual size_t Write(const char* string)` · line 65 · No exact evidence · Inventory [Available](factory-inventory.md?plain=1#L94)
- [x] **Exact evidence linked** · `virtual size_t Write(const void* buffer, size_t bytes) = 0` · line 61 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](factory-inventory.md?plain=1#L94)

### `Core/StreamMemory.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StreamMemory.h) · [extension-inventory.md](extension-inventory.md)

- [x] **Exact evidence linked** · `void Close() override` · line 23 · [`ReadOnlyStreamOwnsItsBytesAndTracksClosure`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `void Erase(size_t offset, size_t bytes)` · line 61 · [`DequeOperationsAndRangeEraseKeepAnAddressableCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool IsEOS() const override` · line 26 · [`SignedSeekRejectsOutOfRangeOffsetsWithoutChangingPosition`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool IsReadReady() override` · line 64 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs), [`ReadOnlyStreamOwnsItsBytesAndTracksClosure`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool IsWriteReady() override` · line 67 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs), [`ReadOnlyStreamOwnsItsBytesAndTracksClosure`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `size_t Length() const override` · line 29 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `size_t Peek(void* buffer, size_t bytes) const override` · line 42 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `size_t PopFront(size_t bytes) override` · line 55 · [`DequeOperationsAndRangeEraseKeepAnAddressableCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `size_t PushFront(const void* buffer, size_t bytes) override` · line 52 · [`DequeOperationsAndRangeEraseKeepAnAddressableCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [ ] **Internal** · `const byte* RawStream() const` · line 58 · No exact evidence · Inventory [Internal](extension-inventory.md?plain=1#L41) · Internal native pointer access. `RmlMemoryStream.ToArray` gives the caller an independent copy.
- [x] **Exact evidence linked** · `size_t Read(void* buffer, size_t bytes) const override` · line 39 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs), [`ReadOnlyStreamOwnsItsBytesAndTracksClosure`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `bool Seek(long offset, int origin) const override` · line 35 · [`SignedSeekRejectsOutOfRangeOffsetsWithoutChangingPosition`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [ ] **Needs exact evidence** · `void SetSourceURL(const URL& url)` · line 71 · No exact evidence · Inventory [Available](extension-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `size_t Tell() const override` · line 32 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs), [`SignedSeekRejectsOutOfRangeOffsetsWithoutChangingPosition`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `size_t Truncate(size_t bytes) override` · line 49 · [`SignedSeekRejectsOutOfRangeOffsetsWithoutChangingPosition`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)
- [x] **Exact evidence linked** · `size_t Write(const void* buffer, size_t bytes) override` · line 46 · [`ReadWriteModeAndReadinessFollowTheCursor`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs), [`ReadOnlyStreamOwnsItsBytesAndTracksClosure`](../tests/RmlUiSharp.Tests/RmlMemoryStreamTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L40)

### `Core/StringUtilities.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StringUtilities.h) · [extension-inventory.md](extension-inventory.md)

- [ ] **Needs exact evidence** · `RMLUICORE_API size_t BytesUTF8(Character character)` · line 88 · No exact evidence
- [x] **Exact evidence linked** · `RMLUICORE_API int ConvertByteOffsetToCharacterOffset(StringView string, int byte_offset)` · line 118 · [`OffsetConversionsUseUnicodeScalarsAndRejectPartialCodePoints`](../tests/RmlUiSharp.Tests/StringUtilitiesTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L54)
- [x] **Exact evidence linked** · `RMLUICORE_API int ConvertCharacterOffsetToByteOffset(StringView string, int character_offset)` · line 115 · [`OffsetConversionsUseUnicodeScalarsAndRejectPartialCodePoints`](../tests/RmlUiSharp.Tests/StringUtilitiesTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L54)
- [ ] **Needs exact evidence** · `RMLUICORE_API String CreateString(const char* format, ...) RMLUI_ATTRIBUTE_FORMAT_PRINTF(1, 2)` · line 15 · No exact evidence
- [x] **Exact evidence linked** · `RMLUICORE_API String DecodeRml(const String& string)` · line 53 · [`EntityTransformsUseRmlRulesWithoutAnEngine`](../tests/RmlUiSharp.Tests/StringUtilitiesTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L49)
- [x] **Exact evidence linked** · `RMLUICORE_API String EncodeRml(const String& string)` · line 50 · [`EntityTransformsUseRmlRulesWithoutAnEngine`](../tests/RmlUiSharp.Tests/StringUtilitiesTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L49)
- [ ] **Needs exact evidence** · `RMLUICORE_API bool EndsWith(StringView string, StringView end)` · line 79 · No exact evidence
- [x] **Exact evidence linked** · `RMLUICORE_API void ExpandString(StringList& string_list, const String& string, const char delimiter = ',', bool ignore_repeated_delimiters = false)` · line 27 · [`ExpandAppliesNativeDefaultAndNestedQuoting`](../tests/RmlUiSharp.Tests/StringUtilitiesTests.cs), [`VectorAndColorConversionChecksOnlyTheConsumedNativeFields`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs), [`ByteAndFloatColorConversionsKeepTheirOwnNativeSyntax`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L50)
- [x] **Exact evidence linked** · `RMLUICORE_API void ExpandString(StringList& string_list, const String& string, const char delimiter, char quote_character, char unquote_character, bool ignore_repeated_delimiters = false)` · line 36 · [`ExpandAppliesNativeDefaultAndNestedQuoting`](../tests/RmlUiSharp.Tests/StringUtilitiesTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L50)
- [ ] **Needs exact evidence** · `RMLUICORE_API int FormatString(String& string, const char* format, ...) RMLUI_ATTRIBUTE_FORMAT_PRINTF(2, 3)` · line 18 · No exact evidence
- [ ] **Needs exact evidence** · `inline bool IsWhitespace(const char x)` · line 61 · No exact evidence
- [ ] **Needs exact evidence** · `RMLUICORE_API void JoinString(String& string, const StringList& string_list, const char delimiter = ',')` · line 42 · No exact evidence · Inventory [Available](extension-inventory.md?plain=1#L51)
- [ ] **Needs exact evidence** · `RMLUICORE_API size_t LengthUTF8(StringView string_view)` · line 97 · No exact evidence
- [ ] **Needs exact evidence** · `RMLUICORE_API String Replace(String subject, char search, char replace)` · line 58 · No exact evidence
- [ ] **Needs exact evidence** · `RMLUICORE_API String Replace(String subject, const String& search, const String& replace)` · line 56 · No exact evidence
- [x] **Exact evidence linked** · `inline const char* SeekBackwardUTF8(const char* p, const char* p_begin)` · line 107 · [`Utf8SeekSnapsInteriorOffsetsAndPreservesBothEnds`](../tests/RmlUiSharp.Tests/StringUtilitiesTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L55)
- [x] **Exact evidence linked** · `inline const char* SeekForwardUTF8(const char* p, const char* p_end)` · line 100 · [`Utf8SeekSnapsInteriorOffsetsAndPreservesBothEnds`](../tests/RmlUiSharp.Tests/StringUtilitiesTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L55)
- [ ] **Needs exact evidence** · `RMLUICORE_API bool StartsWith(StringView string, StringView start)` · line 77 · No exact evidence
- [x] **Exact evidence linked** · `RMLUICORE_API bool StringCompareCaseInsensitive(StringView lhs, StringView rhs)` · line 82 · [`AsciiCaseAndComparisonMatchNativeByteRules`](../tests/RmlUiSharp.Tests/StringUtilitiesTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L52)
- [ ] **Needs exact evidence** · `RMLUICORE_API String StripWhitespace(StringView string)` · line 70 · No exact evidence
- [ ] **Needs exact evidence** · `RMLUICORE_API String StripWhitespace(const String& string)` · line 67 · No exact evidence
- [ ] **Needs exact evidence** · `RMLUICORE_API Character ToCharacter(const char* p, const char* p_end)` · line 85 · No exact evidence
- [x] **Exact evidence linked** · `RMLUICORE_API String ToLower(String string)` · line 45 · [`AsciiCaseAndComparisonMatchNativeByteRules`](../tests/RmlUiSharp.Tests/StringUtilitiesTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L52)
- [ ] **Needs exact evidence** · `RMLUICORE_API String ToUTF8(Character character)` · line 91 · No exact evidence
- [ ] **Needs exact evidence** · `RMLUICORE_API String ToUTF8(const Character* characters, int num_characters)` · line 94 · No exact evidence
- [x] **Exact evidence linked** · `RMLUICORE_API String ToUpper(String string)` · line 47 · [`AsciiCaseAndComparisonMatchNativeByteRules`](../tests/RmlUiSharp.Tests/StringUtilitiesTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L52)
- [x] **Exact evidence linked** · `RMLUICORE_API void TrimTrailingDotZeros(String& string)` · line 74 · [`DecimalTrimmingPreservesTheNativeSuffixRules`](../tests/RmlUiSharp.Tests/StringUtilitiesTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L53)
- [ ] **Needs exact evidence** · `inline const char* begin() const` · line 146 · No exact evidence
- [ ] **Needs exact evidence** · `inline bool empty() const` · line 149 · No exact evidence
- [ ] **Needs exact evidence** · `inline const char* end() const` · line 147 · No exact evidence
- [ ] **Needs exact evidence** · `inline const char* get() const` · line 190 · No exact evidence
- [ ] **Needs exact evidence** · `std::ptrdiff_t offset() const` · line 193 · No exact evidence
- [ ] **Needs exact evidence** · `inline size_t size() const` · line 150 · No exact evidence

### `Core/StyleSheet.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StyleSheet.h) · [stylesheet-inventory.md](stylesheet-inventory.md)

- [x] **Exact evidence linked** · `void BuildNodeIndex()` · line 38 · [`CompiledMergesReplaceNamedResourcesAndKeepPreviouslyReadSnapshots`](../tests/RmlUiSharp.Tests/CompiledStyleSheetTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L25)
- [x] **Exact evidence linked** · `UniquePtr<StyleSheet> CombineStyleSheet(const StyleSheet& sheet) const` · line 33 · [`CompiledMergesReplaceNamedResourcesAndKeepPreviouslyReadSnapshots`](../tests/RmlUiSharp.Tests/CompiledStyleSheetTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L25)
- [x] **Exact evidence linked** · `SharedPtr<const ElementDefinition> GetElementDefinition(const Element* element) const` · line 54 · [`FailedReloadPreservesCompilationAndRules`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L24)
- [x] **Exact evidence linked** · `const Keyframes* GetKeyframes(const String& name) const` · line 46 · [`KeyframeInspectionResolvesBlockDeclarationsWithoutApplyingThem`](../tests/RmlUiSharp.Tests/ElementStyleViewTests.cs), [`ReloadReplacesRulesAndLiveViewsFollowTheNewCompilation`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L23)
- [x] **Exact evidence linked** · `const NamedDecorator* GetNamedDecorator(const String& name) const` · line 41 · [`CompiledMergesReplaceNamedResourcesAndKeepPreviouslyReadSnapshots`](../tests/RmlUiSharp.Tests/CompiledStyleSheetTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L23)
- [x] **Exact evidence linked** · `const Sprite* GetSprite(const String& name) const` · line 51 · [`CompiledMergesReplaceNamedResourcesAndKeepPreviouslyReadSnapshots`](../tests/RmlUiSharp.Tests/CompiledStyleSheetTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L23)
- [x] **Exact evidence linked** · `const DecoratorPtrList& InstanceDecorators(RenderManager& render_manager, const DecoratorDeclarationList& declaration_list, const PropertySource* decorator_source) const` · line 57 · [`NamedDecoratorsWarmTheNativeCacheWithoutPainting`](../tests/RmlUiSharp.Tests/DecoratorInstancingTests.cs), [`EmptyAndUnresolvedListsReturnZeroAndUnrelatedPropertiesAreRejected`](../tests/RmlUiSharp.Tests/DecoratorInstancingTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L26)
- [x] **Exact evidence linked** · `void MergeStyleSheet(const StyleSheet& sheet)` · line 35 · [`CompiledMergesReplaceNamedResourcesAndKeepPreviouslyReadSnapshots`](../tests/RmlUiSharp.Tests/CompiledStyleSheetTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L25)

### `Core/StyleSheetContainer.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StyleSheetContainer.h) · [stylesheet-inventory.md](stylesheet-inventory.md)

- [ ] **Needs exact evidence** · `SharedPtr<StyleSheetContainer> CombineStyleSheetContainer(const StyleSheetContainer& container) const` · line 34 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L15)
- [x] **Exact evidence linked** · `StyleSheet* GetCompiledStyleSheet()` · line 31 · [`ReloadReplacesRulesAndLiveViewsFollowTheNewCompilation`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs), [`FailedReloadPreservesCompilationAndRules`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs), [`ReloadPreservesOldContentsOnParseCallbackFailureAndDefersTheirRelease`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L14)
- [x] **Exact evidence linked** · `bool LoadStyleSheetContainer(Stream* stream, int begin_line_number = 1)` · line 22 · [`ReloadReplacesRulesAndLiveViewsFollowTheNewCompilation`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs), [`FailedReloadPreservesCompilationAndRules`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs), [`ReloadPreservesOldContentsOnParseCallbackFailureAndDefersTheirRelease`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs), [`SourceLinesStayAtTheNativeLimitAcrossMemoryAndStreamLoads`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L13)
- [ ] **Needs exact evidence** · `void MergeStyleSheetContainer(const StyleSheetContainer& container)` · line 37 · No exact evidence · Inventory [Partial](stylesheet-inventory.md?plain=1#L15)
- [x] **Exact evidence linked** · `bool UpdateCompiledStyleSheet(const Context* context)` · line 28 · [`ReloadReplacesRulesAndLiveViewsFollowTheNewCompilation`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs), [`FailedReloadPreservesCompilationAndRules`](../tests/RmlUiSharp.Tests/StyleSheetContainerTests.cs), [`ReloadPreservesOldContentsOnParseCallbackFailureAndDefersTheirRelease`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs) · Inventory [Partial](stylesheet-inventory.md?plain=1#L14)

### `Core/StyleSheetSpecification.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StyleSheetSpecification.h) · [style-inventory.md](style-inventory.md)

- [x] **Exact evidence linked** · `static PropertyParser* GetParser(const String& parser_name)` · line 28 · [`ManagedParserReceivesParametersAndReturnsNativeTypedValues`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs), [`StandaloneParsersReturnIndependentValuesWithoutRegisteringAProperty`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs) · Inventory [Partial](style-inventory.md?plain=1#L63)
- [x] **Exact evidence linked** · `static const PropertyDefinition* GetProperty(PropertyId id)` · line 41 · [`RegisteredDefinitionsAndShorthandExposeNativeMetadata`](../tests/RmlUiSharp.Tests/StyleSpecificationTests.cs) · Inventory [Available](style-inventory.md?plain=1#L64)
- [ ] **Needs exact evidence** · `static const PropertyDefinition* GetProperty(const String& property_name)` · line 40 · No exact evidence · Inventory [Available](style-inventory.md?plain=1#L64)
- [x] **Exact evidence linked** · `static PropertyId GetPropertyId(const String& property_name)` · line 70 · [`PropertyIdsMatchEveryNativeNameAndByteValue`](../tests/RmlUiSharp.Tests/PropertyIdTests.cs) · Inventory [Available](style-inventory.md?plain=1#L69)
- [x] **Exact evidence linked** · `static const String& GetPropertyName(PropertyId id)` · line 72 · [`PropertyIdsMatchEveryNativeNameAndByteValue`](../tests/RmlUiSharp.Tests/PropertyIdTests.cs) · Inventory [Available](style-inventory.md?plain=1#L69)
- [ ] **Needs exact evidence** · `static const PropertySpecification& GetPropertySpecification()` · line 78 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L67)
- [x] **Exact evidence linked** · `static const PropertyIdSet& GetRegisteredInheritedProperties()` · line 46 · [`RegisteredDefinitionsAndShorthandExposeNativeMetadata`](../tests/RmlUiSharp.Tests/StyleSpecificationTests.cs) · Inventory [Available](style-inventory.md?plain=1#L64)
- [x] **Exact evidence linked** · `static const PropertyIdSet& GetRegisteredProperties()` · line 44 · [`RegisteredDefinitionsAndShorthandExposeNativeMetadata`](../tests/RmlUiSharp.Tests/StyleSpecificationTests.cs) · Inventory [Available](style-inventory.md?plain=1#L64)
- [x] **Exact evidence linked** · `static const PropertyIdSet& GetRegisteredPropertiesForcingLayout()` · line 48 · [`RegisteredDefinitionsAndShorthandExposeNativeMetadata`](../tests/RmlUiSharp.Tests/StyleSpecificationTests.cs) · Inventory [Available](style-inventory.md?plain=1#L64)
- [x] **Exact evidence linked** · `static const ShorthandDefinition* GetShorthand(ShorthandId id)` · line 61 · [`ShorthandDefinitionsRetainOrderAndNestedRulesForAllBuiltIns`](../tests/RmlUiSharp.Tests/StyleSpecificationTests.cs) · Inventory [Available](style-inventory.md?plain=1#L66)
- [ ] **Needs exact evidence** · `static const ShorthandDefinition* GetShorthand(const String& shorthand_name)` · line 60 · No exact evidence · Inventory [Available](style-inventory.md?plain=1#L66)
- [x] **Exact evidence linked** · `static ShorthandId GetShorthandId(const String& shorthand_name)` · line 71 · [`ShorthandIdsMatchEveryNativeNameAndByteValue`](../tests/RmlUiSharp.Tests/PropertyIdTests.cs) · Inventory [Available](style-inventory.md?plain=1#L69)
- [x] **Exact evidence linked** · `static const String& GetShorthandName(ShorthandId id)` · line 73 · [`ShorthandIdsMatchEveryNativeNameAndByteValue`](../tests/RmlUiSharp.Tests/PropertyIdTests.cs) · Inventory [Available](style-inventory.md?plain=1#L69)
- [x] **Exact evidence linked** · `static PropertyIdSet GetShorthandUnderlyingProperties(ShorthandId id)` · line 76 · [`ShorthandDefinitionsRetainOrderAndNestedRulesForAllBuiltIns`](../tests/RmlUiSharp.Tests/StyleSpecificationTests.cs), [`BatchApplyRejectsAnOrphanedShorthandPlaceholderWithoutChangingLiveStyle`](../tests/RmlUiSharp.Tests/PropertyDictionaryTests.cs) · Inventory [Available](style-inventory.md?plain=1#L65)
- [ ] **Needs exact evidence** · `static void Initialise()` · line 15 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L62)
- [x] **Exact evidence linked** · `static bool ParsePropertyDeclaration(PropertyDictionary& dictionary, const String& property_name, const String& property_value)` · line 68 · [`AuthoredTransitionVariantsKeepExpandedSettingsAfterReplacementAndShutdown`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs), [`AuthoredAnimationVariantsOwnNamesAndPlaybackSettings`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs), [`AuthoredAnimationIterationsPreserveDefinedNativeFloatRounding`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs), [`AuthoredAnimationIterationsRejectNonFiniteAndOutOfRangeValues`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs), [`CustomShorthandExpandsToRegisteredProperties`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs), [`RcssColorsClampBeforeByteConversion`](../tests/RmlUiSharp.Tests/VariantDecorationTests.cs), [`RcssPolarAndCartesianColorsUseTheNativeAxisLimits`](../tests/RmlUiSharp.Tests/VariantDecorationTests.cs), [`RcssColorsRejectNaNByteChannels`](../tests/RmlUiSharp.Tests/VariantDecorationTests.cs), [`ColorStopsAndShadowsShareTheSafeColorParser`](../tests/RmlUiSharp.Tests/VariantDecorationTests.cs) · Inventory [Available](style-inventory.md?plain=1#L68)
- [x] **Exact evidence linked** · `static bool RegisterParser(const String& parser_name, PropertyParser* parser)` · line 24 · [`ManagedParserReceivesParametersAndReturnsNativeTypedValues`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs) · Inventory [Partial](style-inventory.md?plain=1#L63)
- [x] **Exact evidence linked** · `static PropertyDefinition& RegisterProperty(const String& property_name, const String& default_value, bool inherited, bool forces_layout = false)` · line 36 · [`RegistersLonghandsWithNativeParsersAndMetadata`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs) · Inventory [Partial](style-inventory.md?plain=1#L63)
- [x] **Exact evidence linked** · `static ShorthandId RegisterShorthand(const String& shorthand_name, const String& property_names, ShorthandType type)` · line 56 · [`CustomShorthandExpandsToRegisteredProperties`](../tests/RmlUiSharp.Tests/CustomStyleTests.cs), [`CustomFlexMatchesPinnedBuiltInExpansion`](../tests/RmlUiSharp.Tests/FlexShorthandTests.cs) · Inventory [Partial](style-inventory.md?plain=1#L63)
- [ ] **Needs exact evidence** · `static void Shutdown()` · line 17 · No exact evidence · Inventory [Partial](style-inventory.md?plain=1#L62)

### `Core/StyleTypes.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StyleTypes.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Needs exact evidence** · `int GetNumber() const` · line 97 · No exact evidence
- [ ] **Needs exact evidence** · `Type GetType() const` · line 98 · No exact evidence

### `Core/SystemInterface.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/SystemInterface.h) · [interface-inventory.md](interface-inventory.md)

- [ ] **Needs exact evidence** · `virtual void ActivateKeyboard(Rml::Vector2f caret_position, float line_height)` · line 59 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L14)
- [ ] **Needs exact evidence** · `virtual void DeactivateKeyboard()` · line 62 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L14)
- [ ] **Needs exact evidence** · `virtual void GetClipboardText(String& text)` · line 54 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L14)
- [ ] **Needs exact evidence** · `virtual double GetElapsedTime()` · line 24 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L13)
- [x] **Exact evidence linked** · `virtual void JoinPath(String& translated_path, const String& document_path, const String& path)` · line 36 · [`ThrowingPathLookupDoesNotLoadOrDrawBeforeRetry`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs), [`ReplaysParsedHeaderWithItsResolvedLinksAfterTheSourceCloses`](../tests/RmlUiSharp.Tests/ParsedDocumentHeaderTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L13)
- [x] **Exact evidence linked** · `virtual bool LogMessage(Log::Type type, const String& message)` · line 42 · [`CallbackExceptionPropagatesAndDoesNotPoisonNextLog`](../tests/RmlUiSharp.Tests/LogTests.cs) · Inventory [Partial](interface-inventory.md?plain=1#L13)
- [ ] **Needs exact evidence** · `virtual void SetClipboardText(const String& text)` · line 50 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L14)
- [ ] **Needs exact evidence** · `virtual void SetMouseCursor(const String& cursor_name)` · line 46 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L14)
- [ ] **Needs exact evidence** · `virtual int TranslateString(String& translated, const String& input)` · line 30 · No exact evidence · Inventory [Partial](interface-inventory.md?plain=1#L13)

### `Core/TextInputContext.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TextInputContext.h) · [interface-inventory.md](interface-inventory.md)

- [x] **Exact evidence linked** · `virtual void CommitComposition(StringView composition) = 0` · line 59 · [`EditsUseUnicodeScalarOffsetsAndCompositionRange`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L85)
- [x] **Exact evidence linked** · `virtual bool GetBoundingBox(Rectanglef& out_rectangle) const = 0` · line 28 · [`FocusReusesInputContextAndDocumentCloseDestroysIt`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L84)
- [x] **Exact evidence linked** · `virtual void GetSelectionRange(int& start, int& end) const = 0` · line 33 · [`EditsUseUnicodeScalarOffsetsAndCompositionRange`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L84)
- [x] **Exact evidence linked** · `virtual void SetCompositionRange(int start, int end) = 0` · line 54 · [`EditsUseUnicodeScalarOffsetsAndCompositionRange`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L85)
- [x] **Exact evidence linked** · `virtual void SetCursorPosition(int position) = 0` · line 42 · [`EditsUseUnicodeScalarOffsetsAndCompositionRange`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L85)
- [x] **Exact evidence linked** · `virtual void SetSelectionRange(int start, int end) = 0` · line 38 · [`EditsUseUnicodeScalarOffsetsAndCompositionRange`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L85)
- [x] **Exact evidence linked** · `virtual void SetText(StringView text, int start, int end) = 0` · line 49 · [`EditsUseUnicodeScalarOffsetsAndCompositionRange`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L85)

### `Core/TextInputHandler.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TextInputHandler.h) · [interface-inventory.md](interface-inventory.md)

- [x] **Exact evidence linked** · `virtual void OnActivate(TextInputContext* )` · line 24 · [`FocusReusesInputContextAndDocumentCloseDestroysIt`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L76)
- [x] **Exact evidence linked** · `virtual void OnDeactivate(TextInputContext* )` · line 28 · [`FocusReusesInputContextAndDocumentCloseDestroysIt`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L76)
- [x] **Exact evidence linked** · `virtual void OnDestroy(TextInputContext* )` · line 32 · [`FocusReusesInputContextAndDocumentCloseDestroysIt`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs), [`SessionShutdownDestroysAnActiveEditor`](../tests/RmlUiSharp.Tests/TextInputContextTests.cs) · Inventory [Available](interface-inventory.md?plain=1#L76)

### `Core/Texture.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Texture.h) · [graphics-inventory.md](graphics-inventory.md)

- [ ] **Needs exact evidence** · `const String& GetDefinitionSource() const` · line 49 · No exact evidence · Inventory [Available](graphics-inventory.md?plain=1#L62)
- [x] **Exact evidence linked** · `Vector2i GetDimensions() const` · line 21 · [`ContextsWithTheSameRendererShareAFileCache`](../tests/RmlUiSharp.Tests/RenderManagerTests.cs), [`FactoryManagerMatchesItsContextAndSharesTheNativeFileCache`](../tests/RmlUiSharp.Tests/DecoratorResourceTests.cs), [`CopiedPixelsUploadLazilyRetryAndReleaseOnce`](../tests/RmlUiSharp.Tests/CallbackTextureTests.cs), [`RetainedGeometryFollowsUploadsWithoutKeepingTheTextureAlive`](../tests/RmlUiSharp.Tests/CallbackTextureDrawingTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L59)
- [ ] **Needs exact evidence** · `const String& GetSource() const` · line 48 · No exact evidence · Inventory [Available](graphics-inventory.md?plain=1#L62)
- [x] **Exact evidence linked** · `Texture GetTexture(RenderManager& render_manager) const` · line 46 · [`ContextsWithTheSameRendererShareAFileCache`](../tests/RmlUiSharp.Tests/RenderManagerTests.cs), [`FactoryManagerMatchesItsContextAndSharesTheNativeFileCache`](../tests/RmlUiSharp.Tests/DecoratorResourceTests.cs), [`BorrowedFileTextureUsesItsDeclaringSourceAndReloadsOnTheSameManager`](../tests/RmlUiSharp.Tests/ManagerGeometryTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L61)

### `Core/Traits.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Traits.h) · [foundation-inventory.md](foundation-inventory.md)

- [x] **Exact evidence linked** · `Rml::ClassId GetClassIdentifier() const override` · line 84 · [`ComparesNativeClassesIndependentlyOfTagsAndCssClasses`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs)
- [x] **Exact evidence linked** · `virtual Rml::ClassId GetClassIdentifier() const` · line 75 · [`ComparesNativeClassesIndependentlyOfTagsAndCssClasses`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs), [`NativeClassComparisonGuardsBothElementLifetimes`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs)
- [ ] **Needs exact evidence** · `static Rml::ClassId GetStaticClassIdentifier()` · lines 74, 83 · No exact evidence
- [ ] **Needs exact evidence** · `static FamilyId Id()` · line 60 · No exact evidence
- [x] **Exact evidence linked** · `bool IsClass(Rml::ClassId type_identifier) const override` · line 85 · [`ComparesNativeClassesIndependentlyOfTagsAndCssClasses`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs)
- [x] **Exact evidence linked** · `virtual bool IsClass(Rml::ClassId type_identifier) const` · line 76 · [`ComparesNativeClassesIndependentlyOfTagsAndCssClasses`](../tests/RmlUiSharp.Tests/ElementInspectionTests.cs)
- [ ] **Needs exact evidence** · `Derived rmlui_dynamic_cast(Base base_instance)` · line 110 · No exact evidence
- [ ] **Needs exact evidence** · `Derived rmlui_static_cast(Base base_instance)` · line 124 · No exact evidence
- [ ] **Needs exact evidence** · `const char* rmlui_type_name()` · lines 141, 154 · No exact evidence
- [ ] **Needs exact evidence** · `const char* rmlui_type_name(const T& )` · line 149 · No exact evidence
- [ ] **Needs exact evidence** · `const char* rmlui_type_name(const T& var)` · line 136 · No exact evidence

### `Core/Transform.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Transform.h) · [graphics-inventory.md](graphics-inventory.md)

- [ ] **Needs exact evidence** · `void AddPrimitive(const TransformPrimitive& p)` · line 38 · No exact evidence · Inventory [Partial](graphics-inventory.md?plain=1#L97)
- [ ] **Needs exact evidence** · `void ClearPrimitives()` · line 35 · No exact evidence · Inventory [Partial](graphics-inventory.md?plain=1#L97)
- [ ] **Needs exact evidence** · `int GetNumPrimitives() const noexcept` · line 41 · No exact evidence · Inventory [Partial](graphics-inventory.md?plain=1#L95)
- [ ] **Needs exact evidence** · `const TransformPrimitive& GetPrimitive(int i) const noexcept` · line 44 · No exact evidence · Inventory [Partial](graphics-inventory.md?plain=1#L95)
- [ ] **Needs exact evidence** · `PrimitiveList& GetPrimitives() noexcept` · line 46 · No exact evidence · Inventory [Partial](graphics-inventory.md?plain=1#L95)
- [ ] **Needs exact evidence** · `const PrimitiveList& GetPrimitives() const noexcept` · line 47 · No exact evidence · Inventory [Partial](graphics-inventory.md?plain=1#L95)
- [x] **Exact evidence linked** · `static Property MakeProperty(PrimitiveList primitives)` · line 32 · [`AuthoredTransformUsesNativeOrderAndResolvesPercentForRendering`](../tests/RmlUiSharp.Tests/TransformAuthoringTests.cs) · Inventory [Available](graphics-inventory.md?plain=1#L96)

### `Core/Tween.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Tween.h) · [style-inventory.md](style-inventory.md)

- [ ] **Needs exact evidence** · `void reverse()` · line 22 · No exact evidence · Inventory [Available](style-inventory.md?plain=1#L33)
- [x] **Exact evidence linked** · `String to_string() const` · line 27 · [`AuthoredTransitionVariantsKeepExpandedSettingsAfterReplacementAndShutdown`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs), [`AuthoredAnimationVariantsOwnNamesAndPlaybackSettings`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs) · Inventory [Available](style-inventory.md?plain=1#L33)

### `Core/TypeConverter.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TypeConverter.h) · [value-inventory.md](value-inventory.md)

- [ ] **Needs exact evidence** · `RMLUICORE_API static bool Convert(const AnimationList& src, AnimationList& dest)` · line 88 · No exact evidence
- [x] **Exact evidence linked** · `RMLUICORE_API static bool Convert(const AnimationList& src, String& dest)` · line 93 · [`ConstructedAnimationsUseNormalStyleApplicationAndRetainPlaybackSettings`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs)
- [ ] **Needs exact evidence** · `RMLUICORE_API static bool Convert(const BoxShadowList& src, BoxShadowList& dest)` · line 142 · No exact evidence
- [x] **Exact evidence linked** · `RMLUICORE_API static bool Convert(const BoxShadowList& src, String& dest)` · line 147 · [`DecorationFormattingRestoresStraightColorsAndRespectsOptionalUnits`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs)
- [ ] **Needs exact evidence** · `RMLUICORE_API static bool Convert(const ColorStopList& src, ColorStopList& dest)` · line 131 · No exact evidence
- [x] **Exact evidence linked** · `RMLUICORE_API static bool Convert(const ColorStopList& src, String& dest)` · line 136 · [`DecorationFormattingRestoresStraightColorsAndRespectsOptionalUnits`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs)
- [x] **Exact evidence linked** · `RMLUICORE_API static bool Convert(const Colourb& src, String& dest)` · line 54 · [`VectorAndColorFormattingUsesNativeSeparatorsAndHexAlphaRules`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs), [`ByteColorConversionUsesTheNativeRcssConverter`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs)
- [ ] **Needs exact evidence** · `RMLUICORE_API static bool Convert(const DecoratorsPtr& src, DecoratorsPtr& dest)` · line 99 · No exact evidence
- [ ] **Needs exact evidence** · `RMLUICORE_API static bool Convert(const DecoratorsPtr& src, String& dest)` · line 104 · No exact evidence
- [ ] **Needs exact evidence** · `RMLUICORE_API static bool Convert(const FiltersPtr& src, FiltersPtr& dest)` · line 109 · No exact evidence
- [ ] **Needs exact evidence** · `RMLUICORE_API static bool Convert(const FiltersPtr& src, String& dest)` · line 114 · No exact evidence
- [x] **Exact evidence linked** · `RMLUICORE_API static bool Convert(const FontEffectsPtr& src, FontEffectsPtr& dest)` · line 120 · [`NativeFreeTypeDrawsCustomFontEffectInItsLayerWithPremultipliedColor`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs)
- [x] **Exact evidence linked** · `RMLUICORE_API static bool Convert(const FontEffectsPtr& src, String& dest)` · line 125 · [`NativeFreeTypeDrawsCustomFontEffectInItsLayerWithPremultipliedColor`](../tests/RmlUiSharp.Tests/CustomFontEffectTests.cs)
- [x] **Exact evidence linked** · `RMLUICORE_API static bool Convert(const String& src, Colourb& dest)` · line 59 · [`ByteColorConversionUsesTheNativeRcssConverter`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs), [`ByteAndFloatColorConversionsKeepTheirOwnNativeSyntax`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs)
- [ ] **Needs exact evidence** · `RMLUICORE_API static bool Convert(const TransformPtr& src, String& dest)` · line 71 · No exact evidence
- [ ] **Needs exact evidence** · `RMLUICORE_API static bool Convert(const TransformPtr& src, TransformPtr& dest)` · line 65 · No exact evidence
- [x] **Exact evidence linked** · `RMLUICORE_API static bool Convert(const TransitionList& src, String& dest)` · line 82 · [`ConstructedTransitionsUseNormalStyleApplicationAndNativeFormatting`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs)
- [ ] **Needs exact evidence** · `RMLUICORE_API static bool Convert(const TransitionList& src, TransitionList& dest)` · line 77 · No exact evidence
- [x] **Exact evidence linked** · `RMLUICORE_API static bool Convert(const Unit& src, String& dest)` · line 49 · [`DecorationFormattingRestoresStraightColorsAndRespectsOptionalUnits`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs), [`UnitFormattingDistinguishesTheEmptyNumericSuffixFromFallback`](../tests/RmlUiSharp.Tests/NumericFormattingTests.cs)
- [ ] **Needs exact evidence** · `static bool Convert(const SourceType& src, DestType& dest)` · line 25 · No exact evidence
- [ ] **Needs exact evidence** · `inline T FromString(const String& string, T default_value = T())` · line 37 · No exact evidence
- [x] **Exact evidence linked** · `inline String ToString(const T& value, String default_value = String())` · line 29 · [`DecorationFormattingRestoresStraightColorsAndRespectsOptionalUnits`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs), [`UnitFormattingDistinguishesTheEmptyNumericSuffixFromFallback`](../tests/RmlUiSharp.Tests/NumericFormattingTests.cs)

### `Core/TypeConverter.inl`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TypeConverter.inl) · [value-inventory.md](value-inventory.md)

- [ ] **Needs exact evidence** · `static bool Convert(ScriptInterface* const& src, String& dest)` · line 368 · No exact evidence
- [ ] **Needs exact evidence** · `static bool Convert(char* const& src, String& dest)` · line 352 · No exact evidence
- [ ] **Needs exact evidence** · `static bool Convert(const SourceType& , String& )` · line 421 · No exact evidence
- [x] **Exact evidence linked** · `static bool Convert(const SourceType& src, String& dest)` · line 380 · [`VectorAndColorFormattingUsesNativeSeparatorsAndHexAlphaRules`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const String& src, DestType& dest)` · line 245 · [`VectorAndColorConversionChecksOnlyTheConsumedNativeFields`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const String& src, bool& dest)` · line 225 · [`BooleanConversionDistinguishesFalseFromFailureWithoutTrimming`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const String& src, byte& dest)` · line 219 · [`IntegerConversionsReadDecimalPrefixesAndRetainTheFullWidth`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs), [`IntegerConversionsRejectMissingDigitsOverflowAndNegativeUnsignedValues`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const String& src, int& dest)` · line 183 · [`IntegerConversionsReadDecimalPrefixesAndRetainTheFullWidth`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs), [`IntegerConversionsRejectMissingDigitsOverflowAndNegativeUnsignedValues`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const String& src, long long& dest)` · line 207 · [`IntegerConversionsReadDecimalPrefixesAndRetainTheFullWidth`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs), [`IntegerConversionsRejectMissingDigitsOverflowAndNegativeUnsignedValues`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const String& src, long& dest)` · line 195 · [`IntegerConversionsReadDecimalPrefixesAndRetainTheFullWidth`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs), [`IntegerConversionsRejectMissingDigitsOverflowAndNegativeUnsignedValues`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const String& src, type& dest) \` · line 264 · [`FloatingConversionKeepsNativePrefixAndMissingNumberSemantics`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs), [`VectorAndColorConversionChecksOnlyTheConsumedNativeFields`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs), [`RangeFailuresDoNotExposePartialValuesOrAffectSubsequentCalls`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const String& src, unsigned int& dest)` · line 189 · [`IntegerConversionsReadDecimalPrefixesAndRetainTheFullWidth`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs), [`IntegerConversionsRejectMissingDigitsOverflowAndNegativeUnsignedValues`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const String& src, unsigned long long& dest)` · line 213 · [`IntegerConversionsReadDecimalPrefixesAndRetainTheFullWidth`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs), [`IntegerConversionsRejectMissingDigitsOverflowAndNegativeUnsignedValues`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const String& src, unsigned long& dest)` · line 201 · [`IntegerConversionsReadDecimalPrefixesAndRetainTheFullWidth`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs), [`IntegerConversionsRejectMissingDigitsOverflowAndNegativeUnsignedValues`](../tests/RmlUiSharp.Tests/VariantParsingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const bool& src, String& dest)` · line 342 · [`ScalarFormattingPreservesIntegerWidthsAndNativeCharacterAndFloatRules`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const byte& src, String& dest)` · line 336 · [`ScalarFormattingPreservesIntegerWidthsAndNativeCharacterAndFloatRules`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const char& src, String& dest)` · line 374 · [`ScalarFormattingPreservesIntegerWidthsAndNativeCharacterAndFloatRules`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const int& src, String& dest)` · line 300 · [`ScalarFormattingPreservesIntegerWidthsAndNativeCharacterAndFloatRules`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs)
- [ ] **Needs exact evidence** · `static bool Convert(const long long& src, String& dest)` · line 324 · No exact evidence
- [ ] **Needs exact evidence** · `static bool Convert(const long& src, String& dest)` · line 312 · No exact evidence
- [x] **Exact evidence linked** · `static bool Convert(const type& src, String& dest) \` · lines 286, 401 · [`ScalarFormattingPreservesIntegerWidthsAndNativeCharacterAndFloatRules`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs)
- [x] **Exact evidence linked** · `static bool Convert(const unsigned int& src, String& dest)` · line 306 · [`ScalarFormattingPreservesIntegerWidthsAndNativeCharacterAndFloatRules`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs)
- [ ] **Needs exact evidence** · `static bool Convert(const unsigned long long& src, String& dest)` · line 330 · No exact evidence
- [ ] **Needs exact evidence** · `static bool Convert(const unsigned long& src, String& dest)` · line 318 · No exact evidence
- [ ] **Needs exact evidence** · `static bool Convert(void* const& src, String& dest)` · line 362 · No exact evidence

### `Core/URL.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/URL.h) · [extension-inventory.md](extension-inventory.md)

- [x] **Exact evidence linked** · `void ClearParameters()` · line 73 · [`ReplacingAndClearingQueriesNeverReusesSerializedOrCallerOwnedState`](../tests/RmlUiSharp.Tests/ResourceUrlBuilderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L74)
- [x] **Exact evidence linked** · `const String& GetExtension() const` · line 66 · [`RelativeAssetUsesNativePathAndQueryRulesAndOutlivesSession`](../tests/RmlUiSharp.Tests/ResourceUrlTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L70)
- [x] **Exact evidence linked** · `const String& GetFileName() const` · line 61 · [`RelativeAssetUsesNativePathAndQueryRulesAndOutlivesSession`](../tests/RmlUiSharp.Tests/ResourceUrlTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L70)
- [x] **Exact evidence linked** · `const String& GetHost() const` · line 44 · [`RelativeAssetUsesNativePathAndQueryRulesAndOutlivesSession`](../tests/RmlUiSharp.Tests/ResourceUrlTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L70)
- [ ] **Needs exact evidence** · `const String& GetLogin() const` · line 34 · No exact evidence · Inventory [Partial](extension-inventory.md?plain=1#L70)
- [x] **Exact evidence linked** · `const Parameters& GetParameters() const` · line 70 · [`RelativeAssetUsesNativePathAndQueryRulesAndOutlivesSession`](../tests/RmlUiSharp.Tests/ResourceUrlTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L70)
- [ ] **Needs exact evidence** · `const String& GetPassword() const` · line 39 · No exact evidence · Inventory [Partial](extension-inventory.md?plain=1#L70)
- [x] **Exact evidence linked** · `const String& GetPath() const` · line 56 · [`RelativeAssetUsesNativePathAndQueryRulesAndOutlivesSession`](../tests/RmlUiSharp.Tests/ResourceUrlTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L70)
- [x] **Exact evidence linked** · `String GetPathedFileName() const` · line 76 · [`RelativeAssetUsesNativePathAndQueryRulesAndOutlivesSession`](../tests/RmlUiSharp.Tests/ResourceUrlTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L70)
- [x] **Exact evidence linked** · `int GetPort() const` · line 49 · [`RelativeAssetUsesNativePathAndQueryRulesAndOutlivesSession`](../tests/RmlUiSharp.Tests/ResourceUrlTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L70)
- [x] **Exact evidence linked** · `const String& GetProtocol() const` · line 29 · [`RelativeAssetUsesNativePathAndQueryRulesAndOutlivesSession`](../tests/RmlUiSharp.Tests/ResourceUrlTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L70)
- [ ] **Needs exact evidence** · `String GetQueryString() const` · line 78 · No exact evidence · Inventory [Partial](extension-inventory.md?plain=1#L75)
- [ ] **Needs exact evidence** · `const String& GetURL() const` · line 24 · No exact evidence · Inventory [Available](extension-inventory.md?plain=1#L71)
- [x] **Exact evidence linked** · `bool PrefixPath(const String& prefix)` · line 54 · [`StartsFromOwnedSnapshotAndNormalizesAnEditedResourcePath`](../tests/RmlUiSharp.Tests/ResourceUrlBuilderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L73)
- [x] **Exact evidence linked** · `bool SetExtension(const String& extension)` · line 64 · [`StartsFromOwnedSnapshotAndNormalizesAnEditedResourcePath`](../tests/RmlUiSharp.Tests/ResourceUrlBuilderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L73)
- [x] **Exact evidence linked** · `bool SetFileName(const String& file_name)` · line 59 · [`StartsFromOwnedSnapshotAndNormalizesAnEditedResourcePath`](../tests/RmlUiSharp.Tests/ResourceUrlBuilderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L73)
- [x] **Exact evidence linked** · `bool SetHost(const String& host)` · line 42 · [`AuthoritativeComponentsRoundTripIncludingExplicitZeroPort`](../tests/RmlUiSharp.Tests/ResourceUrlBuilderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L72)
- [x] **Exact evidence linked** · `bool SetLogin(const String& login)` · line 32 · [`AuthoritativeComponentsRoundTripIncludingExplicitZeroPort`](../tests/RmlUiSharp.Tests/ResourceUrlBuilderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L72)
- [x] **Exact evidence linked** · `void SetParameter(const String& name, const String& value)` · line 71 · [`ReplacingAndClearingQueriesNeverReusesSerializedOrCallerOwnedState`](../tests/RmlUiSharp.Tests/ResourceUrlBuilderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L74)
- [x] **Exact evidence linked** · `void SetParameters(const Parameters& parameters)` · line 72 · [`ReplacingAndClearingQueriesNeverReusesSerializedOrCallerOwnedState`](../tests/RmlUiSharp.Tests/ResourceUrlBuilderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L74)
- [x] **Exact evidence linked** · `bool SetPassword(const String& password)` · line 37 · [`AuthoritativeComponentsRoundTripIncludingExplicitZeroPort`](../tests/RmlUiSharp.Tests/ResourceUrlBuilderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L72)
- [x] **Exact evidence linked** · `bool SetPath(const String& path)` · line 52 · [`StartsFromOwnedSnapshotAndNormalizesAnEditedResourcePath`](../tests/RmlUiSharp.Tests/ResourceUrlBuilderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L73)
- [x] **Exact evidence linked** · `bool SetPort(int port)` · line 47 · [`AuthoritativeComponentsRoundTripIncludingExplicitZeroPort`](../tests/RmlUiSharp.Tests/ResourceUrlBuilderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L72)
- [x] **Exact evidence linked** · `bool SetProtocol(const String& protocol)` · line 27 · [`AuthoritativeComponentsRoundTripIncludingExplicitZeroPort`](../tests/RmlUiSharp.Tests/ResourceUrlBuilderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L72)
- [x] **Exact evidence linked** · `bool SetURL(const String& url)` · line 22 · [`RelativeAssetUsesNativePathAndQueryRulesAndOutlivesSession`](../tests/RmlUiSharp.Tests/ResourceUrlTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L70)
- [ ] **Needs exact evidence** · `static String UrlDecode(const String& value)` · line 86 · No exact evidence · Inventory [Partial](extension-inventory.md?plain=1#L75)
- [ ] **Needs exact evidence** · `static String UrlEncode(const String& value)` · line 85 · No exact evidence · Inventory [Partial](extension-inventory.md?plain=1#L75)

### `Core/UniqueRenderResource.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/UniqueRenderResource.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Needs exact evidence** · `static constexpr Handle InvalidHandle()` · line 16 · No exact evidence

### `Core/Unit.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Unit.h) · [value-inventory.md](value-inventory.md)

- [x] **Exact evidence linked** · `inline bool Any(Units units)` · line 84 · [`UnitMasksUseThePinnedBitPatterns`](../tests/RmlUiSharp.Tests/UnitMaskTests.cs), [`UnitMasksMatchByIntersectionAndParserValuesRequireOneUnit`](../tests/RmlUiSharp.Tests/UnitMaskTests.cs)

### `Core/Utilities.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Utilities.h) · [extension-inventory.md](extension-inventory.md)

- [ ] **Needs exact evidence** · `inline void HashCombine(size_t& seed, const T& v)` · line 10 · No exact evidence

### `Core/Variant.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Variant.h) · [value-inventory.md](value-inventory.md)

- [ ] **Needs exact evidence** · `void Clear()` · line 65 · No exact evidence
- [ ] **Needs exact evidence** · `T Get(T default_value = T()) const` · line 74 · No exact evidence
- [x] **Exact evidence linked** · `bool GetInto(T& value) const` · line 82 · [`StandaloneEnumReadsRespectEveryUnderlyingIntegerWidth`](../tests/RmlUiSharp.Tests/OwnedVariantConversionTests.cs), [`ScalarFormattingPreservesIntegerWidthsAndNativeCharacterAndFloatRules`](../tests/RmlUiSharp.Tests/VariantFormattingTests.cs), [`EventConversionsMatchNativeTextRulesDuringDispatchAndAfterShutdown`](../tests/RmlUiSharp.Tests/OwnedVariantConversionTests.cs)
- [x] **Exact evidence linked** · `const T& GetReference() const` · line 87 · [`AuthoredTransitionVariantsKeepExpandedSettingsAfterReplacementAndShutdown`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs), [`AuthoredAnimationVariantsOwnNamesAndPlaybackSettings`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs)
- [x] **Exact evidence linked** · `inline Type GetType() const` · line 67 · [`AuthoredTransitionVariantsKeepExpandedSettingsAfterReplacementAndShutdown`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs), [`AuthoredAnimationVariantsOwnNamesAndPlaybackSettings`](../tests/RmlUiSharp.Tests/ComputedStyleTests.cs)

### `Core/Vector2.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Vector2.h) · [value-inventory.md](value-inventory.md)

- [x] **Exact evidence linked** · `inline Type DotProduct(Vector2 rhs) const` · line 41 · [`LengthAndProductsUseAllComponentsInOrder`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline float Magnitude() const` · line 27 · [`LengthAndProductsUseAllComponentsInOrder`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline Vector2 Normalise() const` · line 33 · [`NormalizationPreservesNearZeroVectorsAndDividesAtTheThreshold`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline Vector2 Rotate(float theta) const` · line 46 · [`TwoComponentRoundingAndRotationFollowThePinnedConventions`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline Vector2 Round() const` · line 36 · [`TwoComponentRoundingAndRotationFollowThePinnedConventions`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline Type SquaredMagnitude() const` · line 30 · [`LengthAndProductsUseAllComponentsInOrder`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)

### `Core/Vector3.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Vector3.h) · [value-inventory.md](value-inventory.md)

- [x] **Exact evidence linked** · `inline Vector3 CrossProduct(const Vector3& rhs) const` · line 44 · [`CrossProductPreservesOperandOrderAndPerspectiveDivideUsesW`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline Type DotProduct(const Vector3& rhs) const` · line 39 · [`LengthAndProductsUseAllComponentsInOrder`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline float Magnitude() const` · line 28 · [`LengthAndProductsUseAllComponentsInOrder`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline Vector3 Normalise() const` · line 34 · [`NormalizationPreservesNearZeroVectorsAndDividesAtTheThreshold`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline Type SquaredMagnitude() const` · line 31 · [`LengthAndProductsUseAllComponentsInOrder`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)

### `Core/Vector4.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Vector4.h) · [value-inventory.md](value-inventory.md)

- [x] **Exact evidence linked** · `inline Type DotProduct(const Vector4& rhs) const` · line 43 · [`LengthAndProductsUseAllComponentsInOrder`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline float Magnitude() const` · line 32 · [`LengthAndProductsUseAllComponentsInOrder`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline Vector4 Normalise() const` · line 38 · [`NormalizationPreservesNearZeroVectorsAndDividesAtTheThreshold`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline Vector3<Type> PerspectiveDivide() const` · line 46 · [`CrossProductPreservesOperandOrderAndPerspectiveDivideUsesW`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)
- [x] **Exact evidence linked** · `inline Type SquaredMagnitude() const` · line 35 · [`LengthAndProductsUseAllComponentsInOrder`](../tests/RmlUiSharp.Tests/VectorMathTests.cs)

### `Core/XMLNodeHandler.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/XMLNodeHandler.h) · [extension-inventory.md](extension-inventory.md)

- [x] **Exact evidence linked** · `virtual bool ElementData(XMLParser* parser, const String& data, XMLDataType type) = 0` · line 36 · [`HandlesNativeStartDataAndEndWithOrdinaryBuiltInParsing`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L95)
- [x] **Exact evidence linked** · `virtual bool ElementEnd(XMLParser* parser, const String& name) = 0` · line 31 · [`HandlesNativeStartDataAndEndWithOrdinaryBuiltInParsing`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L95)
- [x] **Exact evidence linked** · `virtual Element* ElementStart(XMLParser* parser, const String& name, const XMLAttributes& attributes) = 0` · line 26 · [`OpeningElementSelectorCreatesANativeInputAndKeepsTheMarkupFrame`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`HandlesNativeStartDataAndEndWithOrdinaryBuiltInParsing`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L95)

### `Core/XMLParser.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/XMLParser.h) · [extension-inventory.md](extension-inventory.md)

- [x] **Exact evidence linked** · `DocumentHeader* GetDocumentHeader()` · line 44 · [`SnapshotsNativeFramesAndAccumulatedHeaderWithoutBorrowingParserState`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`ReplaysParsedHeaderWithItsResolvedLinksAfterTheSourceCloses`](../tests/RmlUiSharp.Tests/ParsedDocumentHeaderTests.cs), [`TransparentGroupInHeadCollectsNativeResourcesAndRestoresTheParentHandler`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`StandaloneHeadersAccumulateNativeResourcesWithoutLoadingADocument`](../tests/RmlUiSharp.Tests/ParsedDocumentHeaderTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L108)
- [x] **Exact evidence linked** · `static XMLNodeHandler* GetNodeHandler(const String& tag)` · line 38 · [`LooksUpExplicitNativeAndManagedHandlersWithinTheirSession`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`TransparentGroupInHeadCollectsNativeResourcesAndRestoresTheParentHandler`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`StandaloneHeadersAccumulateNativeResourcesWithoutLoadingADocument`](../tests/RmlUiSharp.Tests/ParsedDocumentHeaderTests.cs), [`TransparentGroupInTextAreaUsesNativeTranslatedValueAndRestoresTheParentHandler`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L105)
- [x] **Exact evidence linked** · `const ParseFrame* GetParseFrame() const` · line 69 · [`SnapshotsNativeFramesAndAccumulatedHeaderWithoutBorrowingParserState`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`ChildHandlerInheritsUntilTheNativeParserRestoresTheParentFrame`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`OpeningSelectorUsesOwnedSnapshotAndSelectsNativeChildHandlersPerElement`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`TransparentGroupInHeadCollectsNativeResourcesAndRestoresTheParentHandler`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`HeadSelectionRequiresAnExplicitTransparentGroupInsideTheDocumentHead`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`TransparentGroupInTextAreaUsesNativeTranslatedValueAndRestoresTheParentHandler`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`TextAreaSelectionRequiresAnExplicitTransparentGroupInsideANativeTextArea`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L108)
- [x] **Exact evidence linked** · `const URL& GetSourceURL() const` · line 72 · [`StreamNodeDataKeepsTheNativeSourceUrlAndClassificationAfterDisposal`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L107)
- [x] **Exact evidence linked** · `void HandleData(const String& data, XMLDataType type) override` · line 75 · [`StreamNodeDataKeepsTheNativeSourceUrlAndClassificationAfterDisposal`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L107)
- [x] **Exact evidence linked** · `void PushDefaultHandler()` · line 66 · [`ChildHandlerInheritsUntilTheNativeParserRestoresTheParentFrame`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`OpeningSelectorUsesOwnedSnapshotAndSelectsNativeChildHandlersPerElement`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L109)
- [x] **Exact evidence linked** · `bool PushHandler(const String& tag)` · line 64 · [`ChildHandlerInheritsUntilTheNativeParserRestoresTheParentFrame`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`OpeningSelectorUsesOwnedSnapshotAndSelectsNativeChildHandlersPerElement`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`TransparentGroupInHeadCollectsNativeResourcesAndRestoresTheParentHandler`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`HeadSelectionRequiresAnExplicitTransparentGroupInsideTheDocumentHead`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`TransparentGroupInTextAreaUsesNativeTranslatedValueAndRestoresTheParentHandler`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs), [`TextAreaSelectionRequiresAnExplicitTransparentGroupInsideANativeTextArea`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L109)
- [x] **Exact evidence linked** · `static XMLNodeHandler* RegisterNodeHandler(const String& tag, SharedPtr<XMLNodeHandler> handler)` · line 34 · [`ReplacesCallbacksBetweenParsesAndKeepsTheActiveFramesConsistent`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L104)
- [x] **Exact evidence linked** · `static void RegisterPersistentCDATATag(const String& _tag)` · line 28 · [`StreamNodeDataKeepsTheNativeSourceUrlAndClassificationAfterDisposal`](../tests/RmlUiSharp.Tests/XmlNodeHandlerTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L103)
- [ ] **Needs exact evidence** · `static void ReleaseHandlers()` · line 40 · No exact evidence

### `Debugger/Debugger.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Debugger/Debugger.h) · [data-inventory.md](data-inventory.md)

- [x] **Exact evidence linked** · `RMLUIDEBUGGER_API bool Initialise(Context* host_context)` · line 15 · [`DebuggerCanSwitchContextsAndReinitializeAfterHostDisposal`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerCanClearAndResumeInspectionWithoutUpdatingTargets`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerClearSurvivesTargetUnloadAndHostTeardown`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerShutdownToleratesAnAlreadyClosedHostHook`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerRestoresApplicationFactoriesWithoutUpdatingTheInspectionTarget`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerInitializationRollsBackWhenAManagedCallbackFails`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerLogSurvivesExternalBeaconClose`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerMenuUnloadCanLogWhileAnotherDebuggerDocumentIsBeingDestroyed`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L59)
- [x] **Exact evidence linked** · `RMLUIDEBUGGER_API bool IsVisible()` · line 32 · [`DebuggerCanSwitchContextsAndReinitializeAfterHostDisposal`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerCanClearAndResumeInspectionWithoutUpdatingTargets`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerVisibilityIsInactiveAfterTheHostClosesItsMenu`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerDetachesTargetListenersWhenTheHostClosesInfo`](../tests/RmlUiSharp.Tests/ContextTests.cs) · Inventory [Available](data-inventory.md?plain=1#L61)
- [x] **Exact evidence linked** · `RMLUIDEBUGGER_API bool SetContext(Context* context)` · line 25 · [`DebuggerCanSwitchContextsAndReinitializeAfterHostDisposal`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerCanClearAndResumeInspectionWithoutUpdatingTargets`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerClearSurvivesTargetUnloadAndHostTeardown`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerRestoresApplicationFactoriesWithoutUpdatingTheInspectionTarget`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerDetachesTargetListenersWhenTheHostClosesInfo`](../tests/RmlUiSharp.Tests/ContextTests.cs) · Inventory [Available](data-inventory.md?plain=1#L60)
- [x] **Exact evidence linked** · `RMLUIDEBUGGER_API void SetVisible(bool visibility)` · line 29 · [`DebuggerCanSwitchContextsAndReinitializeAfterHostDisposal`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerCanClearAndResumeInspectionWithoutUpdatingTargets`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerVisibilityIsInactiveAfterTheHostClosesItsMenu`](../tests/RmlUiSharp.Tests/ContextTests.cs) · Inventory [Available](data-inventory.md?plain=1#L61)
- [x] **Exact evidence linked** · `RMLUIDEBUGGER_API void Shutdown()` · line 20 · [`DebuggerCanSwitchContextsAndReinitializeAfterHostDisposal`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerCanClearAndResumeInspectionWithoutUpdatingTargets`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerClearSurvivesTargetUnloadAndHostTeardown`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerShutdownToleratesAnAlreadyClosedHostHook`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerRestoresApplicationFactoriesWithoutUpdatingTheInspectionTarget`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerDisposalStaysCommittedWhenAHostUpdateCallbackFails`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerLogSurvivesExternalBeaconClose`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerDetachesTargetListenersWhenTheHostClosesInfo`](../tests/RmlUiSharp.Tests/ContextTests.cs), [`DebuggerMenuUnloadCanLogWhileAnotherDebuggerDocumentIsBeingDestroyed`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](data-inventory.md?plain=1#L59)

### `Lottie/ElementLottie.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lottie/ElementLottie.h) · [extension-inventory.md](extension-inventory.md)

- [x] **Exact evidence linked** · `void EnsureSourceLoaded()` · line 25 · [`ReassigningLottieSourceReloadsChangedBytesAtTheSamePath`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs), [`EagerSourceLoadingUsesBothExtensionsBeforeLayoutAndDoesNotReloadCurrentSources`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs), [`EagerSourceLoadingRejectsLuaClosedDocumentsBeforeUpdateWithoutFileAccess`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L120)
- [x] **Exact evidence linked** · `bool GetIntrinsicDimensions(Vector2f& dimensions, float& ratio) override` · line 22 · [`ReassigningLottieSourceReloadsChangedBytesAtTheSamePath`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs), [`EagerSourceLoadingUsesBothExtensionsBeforeLayoutAndDoesNotReloadCurrentSources`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L119)

### `Lua/Interpreter.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/Interpreter.h) · [extension-inventory.md](extension-inventory.md)

- [ ] **Needs exact evidence** · `RMLUILUA_API void BeginCall(int funRef)` · line 37 · No exact evidence · Inventory [Partial](extension-inventory.md?plain=1#L134)
- [x] **Exact evidence linked** · `RMLUILUA_API bool DoString(const String& code, const String& name = "")` · line 27 · [`TryExecuteLuaReturnsInterpreterStatusAndPreservesManagedErrors`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaRuntimeErrorDeliversEventsAlreadyRaisedByTheScript`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L132)
- [ ] **Needs exact evidence** · `RMLUILUA_API void EndCall(int res = 0)` · line 49 · No exact evidence · Inventory [Partial](extension-inventory.md?plain=1#L134)
- [ ] **Needs exact evidence** · `RMLUILUA_API bool ExecuteCall(int params = 0, int res = 0)` · line 46 · No exact evidence · Inventory [Partial](extension-inventory.md?plain=1#L134)
- [x] **Exact evidence linked** · `RMLUILUA_API lua_State* GetLuaState()` · line 17 · [`BuiltInLuaStateViewTracksTheSessionAndProtectedStack`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`HostLuaStateViewVerifiesIdentityAndRejectsDisposedHandles`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaStateQueriesRequireLuaAndTheCreatingThread`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L133)
- [x] **Exact evidence linked** · `RMLUILUA_API bool LoadFile(const String& file)` · line 23 · [`TryExecuteLuaFileClosesEmptyAndIncompleteStreamsBeforeReturning`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L132)
- [ ] **Needs exact evidence** · `RMLUILUA_API bool LoadString(const String& code, const String& name = "")` · line 32 · No exact evidence · Inventory [Partial](extension-inventory.md?plain=1#L134)

### `Lua/Lua.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/Lua.h) · [extension-inventory.md](extension-inventory.md)

- [x] **Exact evidence linked** · `RMLUILUA_API void Initialise()` · line 12 · [`LuaInitializersRegisterNativeValuePropertiesAndScriptMethods`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L142)
- [x] **Exact evidence linked** · `RMLUILUA_API void Initialise(lua_State* L)` · line 19 · [`LuaInitializersRegisterNativeValuePropertiesAndScriptMethods`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L142)

### `Lua/LuaType.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/LuaType.h) · [extension-inventory.md](extension-inventory.md)

- [x] **Exact evidence linked** · `static inline void Register(lua_State* L)` · line 118 · [`LuaInitializersRegisterNativeValuePropertiesAndScriptMethods`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L152)
- [x] **Exact evidence linked** · `static inline void _regfunctions(lua_State* L, int meta, int method)` · line 156 · [`LuaInitializersRegisterNativeValuePropertiesAndScriptMethods`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L152)
- [x] **Exact evidence linked** · `static inline T* check(lua_State* L, int narg)` · line 128 · [`OwnedLuaValueReadsRejectFinalizedRetaggedAndForeignUserdata`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`OptedInManagedMembersReceiveOwnedLuaVectorAndColorCopies`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaDocumentAndElementBorrowsExpireTogetherAcrossInheritedMethodsAndCasts`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L152)
- [ ] **Needs exact evidence** · `static inline int eq_T(lua_State* L)` · line 145 · No exact evidence · Inventory [Partial](extension-inventory.md?plain=1#L152)
- [x] **Exact evidence linked** · `static inline int gc_T(lua_State* L)` · line 140 · [`GlobalVectorWriteRequiresTheNativeFinalizerBeforeTakingOwnership`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`OwnedLuaValueReadsRejectFinalizedRetaggedAndForeignUserdata`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`ManagedResultsRecoverFromMissingFinalizersAndPreserveCallbackExceptions`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaElementOwnersTransferOnceAndOwnedResultsAreReleasedBeforeTheHostStateCloses`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaDefersUnrelatedOwnerCollectionUntilTheOutermostNativeElementCallReturns`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L152)
- [x] **Exact evidence linked** · `static inline int index(lua_State* L)` · line 148 · [`LuaInitializersRegisterNativeValuePropertiesAndScriptMethods`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L152)
- [x] **Exact evidence linked** · `static inline int newindex(lua_State* L)` · line 151 · [`LuaInitializersRegisterNativeValuePropertiesAndScriptMethods`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L152)
- [x] **Exact evidence linked** · `static inline int push(lua_State* L, T* obj, bool gc = false)` · line 124 · [`OptedInManagedMembersReceiveOwnedLuaVectorAndColorCopies`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaDocumentAndElementBorrowsExpireTogetherAcrossInheritedMethodsAndCasts`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaElementOwnersTransferOnceAndOwnedResultsAreReleasedBeforeTheHostStateCloses`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L152)
- [x] **Exact evidence linked** · `static inline int thunk(lua_State* L)` · line 132 · [`LuaDocumentAndElementBorrowsExpireTogetherAcrossInheritedMethodsAndCasts`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`LuaDefersUnrelatedOwnerCollectionUntilTheOutermostNativeElementCallReturns`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L152)
- [ ] **Needs exact evidence** · `static inline void tostring(char* buff, size_t buff_size, void* obj)` · line 134 · No exact evidence · Inventory [Partial](extension-inventory.md?plain=1#L152)
- [ ] **Needs exact evidence** · `static inline int tostring_T(lua_State* L)` · line 143 · No exact evidence · Inventory [Partial](extension-inventory.md?plain=1#L152)

### `Lua/Utilities.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/Utilities.h) · [extension-inventory.md](extension-inventory.md)

- [x] **Exact evidence linked** · `void AddTypeToElementAsTable(lua_State* L)` · line 56 · [`PackagedLuaRegistersNativeElementCastsAndInheritedMembers`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L172)
- [x] **Exact evidence linked** · `int CastFromElementTo(lua_State* L)` · line 46 · [`PackagedLuaRegistersNativeElementCastsAndInheritedMembers`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L172)
- [x] **Exact evidence linked** · `int RMLUILUA_API GetIndex(lua_State* L, int index)` · line 41 · [`NamedGlobalIndicesConvertBasesAndRejectInvalidValues`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L171)
- [x] **Exact evidence linked** · `void RMLUILUA_API GetVariant(lua_State* L, int index, Variant* variant)` · line 33 · [`NamedGlobalsUsePinnedVariantRulesWithoutCallingMetamethods`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`GlobalIntegersRespectTheInterpreterPrecisionBoundary`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`NamedGlobalVectorsAndColorsRoundTripAsIndependentCopies`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`ScalarGlobalSnapshotsPreserveTypesAndRejectUserdata`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L170)
- [x] **Exact evidence linked** · `void RMLUILUA_API PushIndex(lua_State* L, int index)` · line 36 · [`NamedGlobalIndicesConvertBasesAndRejectInvalidValues`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L171)
- [x] **Exact evidence linked** · `void RMLUILUA_API PushVariant(lua_State* L, const Variant* var)` · line 30 · [`NamedGlobalsUsePinnedVariantRulesWithoutCallingMetamethods`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`GlobalIntegersRespectTheInterpreterPrecisionBoundary`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`NamedGlobalVectorsAndColorsRoundTripAsIndependentCopies`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`ScalarGlobalSnapshotsPreserveTypesAndRejectUserdata`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`CompiledChunkVectorAndColorArgumentsSurviveTheCallAsIndependentCopies`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs), [`ManagedMethodsAndGettersReturnIndependentLuaOwnedVectorsAndColors`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L170)
- [x] **Exact evidence linked** · `lua_Integer luaL_len(lua_State* L, int i)` · line 25 · [`NamedGlobalLengthUsesPinnedMetamethodsAndRestoresTheStack`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L173)
- [x] **Exact evidence linked** · `inline int lua_absindex(lua_State* L, int idx)` · line 16 · [`NamedGlobalLengthUsesPinnedMetamethodsAndRestoresTheStack`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L173)
- [x] **Exact evidence linked** · `void lua_len(lua_State* L, int i)` · line 24 · [`NamedGlobalLengthUsesPinnedMetamethodsAndRestoresTheStack`](../tests/RmlUiSharp.Extensions.Tests/LuaTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L173)

### `SVG/ElementSVG.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/SVG/ElementSVG.h) · [extension-inventory.md](extension-inventory.md)

- [x] **Exact evidence linked** · `void EnsureSourceLoaded()` · line 22 · [`EagerSourceLoadingUsesBothExtensionsBeforeLayoutAndDoesNotReloadCurrentSources`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs), [`EagerSourceLoadingRejectsLuaClosedDocumentsBeforeUpdateWithoutFileAccess`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs), [`EagerSourceLoadingRequiresTheRegisteredNativeTypeAndALiveDocument`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs) · Inventory [Available](extension-inventory.md?plain=1#L182)
- [x] **Exact evidence linked** · `void GetInnerRML(String& content) const override` · line 26 · [`InlineSvgEditsPreserveChildXmlAndSkipExternalSourcesWithoutFileAccess`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs), [`InlineSvgRejectsLuaClosedDocumentsBeforeTheNextContextUpdate`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L183)
- [x] **Exact evidence linked** · `bool GetIntrinsicDimensions(Vector2f& dimensions, float& ratio) override` · line 19 · [`EagerSourceLoadingUsesBothExtensionsBeforeLayoutAndDoesNotReloadCurrentSources`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L181)
- [x] **Exact evidence linked** · `void SetInnerRML(const String& rml) override` · line 30 · [`InlineSvgEditsPreserveChildXmlAndSkipExternalSourcesWithoutFileAccess`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs), [`InlineSvgRejectsLuaClosedDocumentsBeforeTheNextContextUpdate`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs), [`InlineSvgAccessChecksNativeTypeAttachmentAndLifetime`](../tests/RmlUiSharp.Extensions.Tests/FileSystemTests.cs) · Inventory [Partial](extension-inventory.md?plain=1#L183)

## Manual header reviews and exclusions

### `Config/Config.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Config/Config.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Animation.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Animation.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Colour.inl`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Colour.inl) · [value-inventory.md](value-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Containers/itlib/flat_map.hpp`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Containers/itlib/flat_map.hpp) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Excluded dependency** · Vendored container disabled by `RMLUI_NO_THIRDPARTY_CONTAINERS` · No exact evidence

### `Core/Containers/itlib/flat_set.hpp`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Containers/itlib/flat_set.hpp) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Excluded dependency** · Vendored container disabled by `RMLUI_NO_THIRDPARTY_CONTAINERS` · No exact evidence

### `Core/Containers/robin_hood.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Containers/robin_hood.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Excluded dependency** · Vendored container disabled by `RMLUI_NO_THIRDPARTY_CONTAINERS` · No exact evidence

### `Core/DataTypes.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DataTypes.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/DecorationTypes.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/DecorationTypes.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Element.inl`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Element.inl) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/FontMetrics.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/FontMetrics.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Header.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Header.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/ID.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ID.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Input.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Input.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Matrix4.inl`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Matrix4.inl) · [value-inventory.md](value-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Mesh.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Mesh.h) · [graphics-inventory.md](graphics-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/NumericValue.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/NumericValue.h) · [value-inventory.md](value-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Platform.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Platform.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Profiling.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Profiling.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/ScrollTypes.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/ScrollTypes.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/StyleSheetTypes.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/StyleSheetTypes.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/TextShapingContext.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TextShapingContext.h) · [style-types-inventory.md](style-types-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/TransformPrimitive.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TransformPrimitive.h) · [value-inventory.md](value-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Types.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Types.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Variant.inl`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Variant.inl) · [value-inventory.md](value-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Vector2.inl`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Vector2.inl) · [value-inventory.md](value-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Vector3.inl`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Vector3.inl) · [value-inventory.md](value-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Vector4.inl`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Vector4.inl) · [value-inventory.md](value-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Core/Vertex.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Vertex.h) · [value-inventory.md](value-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Debugger.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Debugger.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Debugger/Header.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Debugger/Header.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Lua.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Lua/Header.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/Header.h) · [foundation-inventory.md](foundation-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Lua/IncludeLua.h`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/IncludeLua.h) · [extension-inventory.md](extension-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence

### `Lua/LuaType.inl`

[Upstream header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Lua/LuaType.inl) · [extension-inventory.md](extension-inventory.md)

- [ ] **Manual review** · Review the header and its inventory section for declarations the name check cannot extract · No exact evidence
