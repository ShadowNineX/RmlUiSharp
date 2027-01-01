# Inspecting element layout

After changing a document, call `context.Update()` before inspecting layout. `element.Layout` returns a snapshot in pixels. Later updates do not change a snapshot already returned.

```csharp
context.Update();
RmlElementLayout layout = element.Layout;
Console.WriteLine($"Border box {layout.Offset.Width} × {layout.Offset.Height}");
Console.WriteLine($"Scrollable size {layout.ScrollSize}");

if (element.TryGetIntrinsicDimensions(out var dimensions, out var ratio))
    Console.WriteLine($"Intrinsic size {dimensions}, aspect ratio {ratio}");

if (element.TryProject(new Vector2(100, 50), out var projected))
    Console.WriteLine($"Point on element plane {projected}");
```

`Client.X` and `Client.Y` are offsets from the border edge to the client area. The client size includes padding and excludes borders and scrollbars. `Offset.X` and `Offset.Y` are relative to the offset parent. The offset size includes padding, borders and scrollbars but excludes margins. `ScrollSize` includes padding, and `ContainingBlock` gives the dimensions used for relative layout. `Baseline` measures upward from the bottom margin edge. `ZIndex` and `LineHeight` report the current computed values.

Intrinsic dimensions come from replaced elements such as images when provided by RmlUi. The result can differ from the final styled size. `TryProject` maps a point in window coordinates onto the element's plane, taking its transform into account. RmlUi prepares transform state during rendering, so render the updated context before projecting a changed transform. Projection returns false when it cannot be computed and sets the output to zero. Like other element operations, these methods require a live owning document and its UI thread.

After detaching an element, its old layout may refer to an offset parent that no longer exists. `Layout` throws `RmlException` in that case. Reattach the element and update the context before inspecting its layout.

## Text measurement and window coordinates

`element.MeasureText(text, previousCharacter)` passes the element's resolved font, language, direction, kerning and letter spacing to the active font engine. Pass an optional `Rune` for the preceding character. RmlUi returns zero if no font face is resolved.

`element.TryGetWindowBounds(out bounds)` projects the main border box into the window and includes the box-shadow overflow reported by RmlUi 6.3. Filter overflow and descendants are outside this calculation. Pass a `RmlBoxArea` to project only that area's rectangle. Render after an update when inspecting changed transforms. The native projection can fail if a corner lies beyond a depth clip plane.

`element.GetScissorRegion()` queries the rectangular clipping geometry of the element's layout ancestors. Use `forceClipSelf: true` to include the element's border area. This rectangular query follows native layout coordinates, with no projection or clip-mask geometry. The renderer can produce different clipping for transformed or rounded elements.

## Boxes and offsets

`GetBox()` returns the main content size and margin, border and padding edges. `BoxCount` includes the main box and any additional boxes. `GetBox(index, out offset)` returns an additional box and its offset, while an out-of-range index falls back to the main box with a zero offset. `GetRenderBox` calculates fill dimensions, border widths, border radii and offsets for the requested area. Its fill area can be border, padding or content.

```csharp
using System.Numerics;

RmlBox box = element.GetBox();
RmlRenderBox renderBox = element.GetRenderBox(RmlBoxArea.Content);
Vector2 contentOffset = element.GetAbsoluteOffset(RmlBoxArea.Content);

element.SetBox(new RmlBox(new Vector2(100, 40), Padding: new RmlEdges(4, 8, 4, 8)));
element.AddBox(box, new Vector2(0, 50));
element.SetClipArea(RmlBoxArea.Padding);
```

`SetBox` replaces the main box and clears additional boxes. `SetOffset` sets a relative position and accepts an ancestor in the same document, or null, as its offset parent. `SetScrollableOverflowRectangle` changes the scrollable extent and can clamp the current scroll offset. Scrollbars reduce the available client area, so use `element.Layout.Client` to calculate the remaining scroll range.

These are low-level layout operations and a later layout update can replace their values. `FontFaceHandle` is the current native font face handle and can be zero when no font face is resolved. A nonzero handle belongs to the font engine. Never free it or retain it across font invalidation.

`element.BuildLayoutBox(containingBlock, inline: false)` calculates a box from resolved styles and intrinsic dimensions. Automatic content sizes can be `-1` until layout resolves them. Use `element.FormatLayout(containingBlock)` to format the element and its contents within the supplied pixel dimensions. Native custom elements can use these helpers when laying out content manually.

After changing managed state that supplies a custom element's intrinsic dimensions or baseline, call `element.InvalidateCustomLayout()` on the session thread outside native callbacks. The next `context.Update()` recalculates the owning document's layout, including the element's siblings.

`element.TryPositionInParent(offset, RmlPositionAnchor.BottomRight)` sizes the box against the parent's content area and positions its margin box from the chosen edge or corner. It returns false for a detached element with no parent. The default corner is `TopLeft`.
