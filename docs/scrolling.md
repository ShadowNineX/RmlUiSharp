# Scrolling and document focus

## Scrollbar widgets

After layout, use `list.GetScrollbar(RmlScrollbarOrientation.Vertical)` to read a snapshot of a bar's absolute bounds and thickness. It returns null before the widget exists. A hidden bar stays allocated and reports zero thickness. Use `GetScrollbarSize` when you only need thickness, including while a moved element is waiting for layout.

For custom layout, `EnableScrollbar(orientation, elementWidth)` resolves percentage sizes against the host width. Call `UpdateScrollbarProperties()` after style changes and `FormatScrollbars()` after sizing the host. `UpdateScrollbar(orientation)` synchronizes the thumb. `UpdateScrollbarArrows()` advances button repeat timers. Normal context updates already manage these widgets and may override manual visibility according to RCSS overflow.

Hit testing can reach native scrollbar parts. Removing or replacing them would invalidate the native widget's references, so the binding rejects structural edits to those parts. Application-created non-DOM children remain editable.

## Scroll offsets

After updating layout, scroll an element immediately with `ScrollTo`, or ask an element to bring itself into view:

```csharp
context.Update();
var list = document["list"];
list.ScrollTo(0, 120); // Instant by default; offsets are in pixels.
document["selected"].ScrollIntoView(
    vertical: RmlScrollAlignment.Center,
    horizontal: RmlScrollAlignment.Nearest,
    behavior: RmlScrollBehavior.Smooth,
    parentage: RmlScrollParentage.Closest);
```

For independent immediate offsets, use `element.ScrollLeft`, `element.ScrollTop`, `element.SetScrollLeft(x)` and `element.SetScrollTop(y)`. Each native setter changes only its own axis, clamps to the available range and emits a scroll event only when its offset changes. Managed subscriptions receive queued events on `ui.DispatchEvents()` or the next context update. `ScrollOffset` and `SetScroll` remain available for both axes.

`ScrollTo` accepts either separate coordinates or a `Vector2`, and clamps the destination to the element's scrollable range. `ScrollIntoView()` defaults to vertical start, horizontal nearest, instant scrolling, and all scrollable ancestors, matching RmlUi 6.3. Its boolean overload selects top or bottom alignment with the other defaults unchanged. `Adaptive` leaves an already visible element in place and otherwise centers it. `Closest` limits the operation to the nearest scrollable ancestor; `All` adjusts each as needed.

Use `context.SetDefaultScrollBehavior(RmlScrollBehavior.Instant)` to prefer immediate context-driven scrolling, or `Smooth` to prefer animation. The optional speed factor defaults to 1 and must be finite and positive. `Auto` uses that context preference; an explicitly requested `Smooth` animation remains smooth. Keep calling `context.Update()` as the host clock advances for smooth scrolling to progress. RmlUi allows one smooth-scroll target at a time; when scrolling several ancestors into view, further ancestors move instantly.

`context.MouseWheel(y, x)` sends both axes to the nearest scrollable container under the pointer. It returns `true` when RmlUi leaves the wheel input unhandled. A scrollable target handles it even at its scroll limit. A `mousescroll` listener that stops propagation also handles the input and prevents the default scroll.

A middle-button press over a scrollable container can start autoscroll. To block it, stop propagation of the `mousescroll` event whose `autoscroll` parameter is `true`. Once active, pointer movement sets the scroll direction and speed, and `context.Update()` advances it. The next wheel input cancels autoscroll without applying its delta. Releasing the middle button also exits autoscroll after it has moved the container.

Use `document.FindNextTabElement()` to find the first tab stop from the document root. Pass `forward: false` to search from the other end. This lookup leaves focus where it is. Use the overload that takes an element to continue from a specific tab stop.

`document.Unfocus()` removes the document from the context's focus history and restores focus to the previous document if there is one. `context.UnfocusDocument(document)` offers the same operation and rejects documents from another context. Neither operation closes or hides the document. Use `context.FocusElement` to inspect the resulting focused element.
