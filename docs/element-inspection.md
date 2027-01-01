# Element inspection

Elements expose their current document and context through `OwnerDocument` and `Context`. Both are null while a subtree is detached. `RmlDocument.Context` identifies the document's owning context. Element references still depend on the lifetime of the document that created them.

Implement `IRmlCustomElementMarkup` to supply element-specific content for `InnerRml` and handle `SetInnerRml` writes. Return null from the getter to serialize native DOM children. Return false from the setter to let RmlUi parse the supplied RML into DOM children. An empty string is an explicit getter result. Handled writes and setter exceptions leave existing DOM children in place. Callbacks run synchronously and cannot re-enter RmlUi. `SetText` still replaces DOM children with plain text.

When serializing an ancestor, RmlUi still writes child elements without DOM children as self-closing tags. Read those elements' `InnerRml` directly to get their custom markup.

If a custom markup write throws during a data-bound update, fix the cause, mark the source variable dirty and update again. The view retries the same markup. A failed initialization of a generated `data-for` row removes that row and leaves earlier rows in place.

Use `ClassNames` and `SetClassNames` for the complete class list, `SetElementId` to change the ID, and `GetAddress` for RmlUi's diagnostic address. `Contains`, `FirstChild`, `LastChild`, `HasChildNodes` and `GetChildCount` inspect the tree. Pass `includeNonDom: true` to count internal children as well. `GetChildSnapshot(index, includeNonDom: true)` copies a direct child's tag, ID and DOM membership in native order, including manually attached non-DOM children and internal widgets. The snapshot can outlive the document. Use `GetChild(index)` to obtain a live DOM child. Relative elements outside the owning document are not returned.

`GetElementsByTagName` and `GetElementsByClassName` find descendants by exact, case-sensitive native names without parsing a selector. They search breadth first and exclude the starting element. This also makes them useful for class names containing selector punctuation. `QueryAll` accepts a selector instead. All three return snapshots of element references and work on detached subtrees while their owning document remains alive.

`ActivePseudoClasses` returns a snapshot of active names. `HasPseudoClasses` checks that every supplied name is active, so an empty set matches and repeated names have no special effect. Each name is validated even if an earlier name is absent. Use `SetPseudoClass` to change a pseudo-class.

`GetVisibility` can include ancestors. `IsPointWithin` takes context coordinates. `TryFocus` reports whether focus succeeded and can request a visible focus indication. `FocusLeaf`, `OffsetParent` and `ClosestScrollableContainer` inspect layout and focus relationships. `FocusLeaf` returns the element itself when it has no focused child. Run `context.Update()` first when inspecting layout. Reading `OffsetParent` on a detached element can throw `RmlException` because its previous layout may be stale. `GetLocalStyle` returns only a locally assigned property, while `GetStyle` also resolves inherited and stylesheet values. `AttributeCount`, `IsReplaced` and `DispatcherSummary` provide additional inspection and diagnostics.
