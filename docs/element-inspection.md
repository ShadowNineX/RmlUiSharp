# Element inspection

Elements expose their current document and context through `OwnerDocument` and `Context`. Both are null while a subtree is detached. `RmlDocument.Context` identifies the document's owning context. Element references still depend on the lifetime of the document that created them.

Use `ClassNames` and `SetClassNames` for the complete class list, `SetElementId` to change the ID, and `GetAddress` for RmlUi's diagnostic address. `Contains`, `FirstChild`, `LastChild`, `HasChildNodes` and `GetChildCount` inspect the tree. Pass `includeNonDom: true` to count internal children as well. Relative elements outside the owning document are not returned.

`GetElementsByTagName` and `GetElementsByClassName` find descendants by exact, case-sensitive native names without parsing a selector. They search breadth first and exclude the starting element. This also makes them useful for class names containing selector punctuation. `QueryAll` accepts a selector instead. All three return snapshots of element references and work on detached subtrees while their owning document remains alive.

`ActivePseudoClasses` returns a snapshot of active names. `HasPseudoClasses` checks that every supplied name is active, so an empty set matches and repeated names have no special effect. Each name is validated even if an earlier name is absent. Use `SetPseudoClass` to change a pseudo-class.

`GetVisibility` can include ancestors. `IsPointWithin` takes context coordinates. `TryFocus` reports whether focus succeeded and can request a visible focus indication. `FocusLeaf`, `OffsetParent` and `ClosestScrollableContainer` inspect layout and focus relationships. `FocusLeaf` returns the element itself when it has no focused child. Run `context.Update()` first when inspecting layout. Reading `OffsetParent` on a detached element can throw `RmlException` because its previous layout may be stale. `GetLocalStyle` returns only a locally assigned property, while `GetStyle` also resolves inherited and stylesheet values. `AttributeCount`, `IsReplaced` and `DispatcherSummary` provide additional inspection and diagnostics.
