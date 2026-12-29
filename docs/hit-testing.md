# Hit testing

`RmlContext.HoverElement` and `FocusElement` return the currently hovered and focused document elements. `GetElementAtPoint` tests a point in context pixel coordinates against the current layout. Update the context after layout changes before querying it.

```csharp
context.Update();
var hit = context.GetElementAtPoint(new System.Numerics.Vector2(mouseX, mouseY));
if (hit is not null)
    Console.WriteLine(hit.ElementId);
```

Pass `ignoreElement` to exclude an attached element and its descendants. Pass `searchRoot` to limit the search to an attached subtree. Both must belong to this context. Hit testing follows RmlUi stacking, clipping, transforms and pointer-event rules. The optional search root is passed to the upstream internal traversal, so its stacking context affects the result.

These APIs return null when no document element matches and also when RmlUi reports its synthetic context root. They return elements associated with their actual document, even when a context contains several documents. Like other element references, results become invalid when their element is removed or their document or context closes.

Use `HoverTarget`, `FocusTarget` and `HitTest` when you need to distinguish the synthetic root from an empty result. Their `RmlContextElement` result contains either a document `Element` or the read-only `ContextRoot`. Both properties are null when RmlUi finds no target, such as a hit outside the viewport with no element at that point. `HitTest` can also search or exclude a nested body as part of its containing loaded document.

Detaching a hovered nested body or a subtree that contains it clears native hover for the nested elements before invoking `mouseout` handlers. The callbacks run for surviving elements in the old hover chain. The next pointer move runs hit testing again.

## Context root

Use `context.RootElement` to inspect the synthetic element's native tag, ID and viewport bounds. Its direct DOM children are the loaded documents in DOM order, including hidden documents. Use `GetChild` for direct document roots or `Query` and `QueryAll` to search across documents with native selectors.

The root is read-only and lives for the lifetime of the context. Selector results track their containing loaded document, including elements inside a nested native document element. Closing a document invalidates its results while the context root and elements from other open documents remain valid.
