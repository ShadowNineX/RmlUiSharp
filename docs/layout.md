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
