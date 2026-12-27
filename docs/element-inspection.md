# Element inspection

Elements expose their current document and context through `OwnerDocument` and `Context`. Both are null while a subtree is detached. `RmlDocument.Context` identifies the document's owning context. Element references still depend on the lifetime of the document that created them.

Use `ClassNames` and `SetClassNames` for the complete class list, `SetElementId` to change the ID, and `GetAddress` for RmlUi's diagnostic address. `Contains`, `FirstChild`, `LastChild`, `HasChildNodes` and `GetChildCount` inspect the tree. Pass `includeNonDom: true` to count internal children as well. Relative elements outside the owning document are not returned.

`GetVisibility` can include ancestors. `IsPointWithin` takes context coordinates. `TryFocus` reports whether focus succeeded and can request a visible focus indication. `FocusLeaf`, `OffsetParent` and `ClosestScrollableContainer` inspect layout and focus relationships. `FocusLeaf` returns the element itself when it has no focused child. Run `context.Update()` first when inspecting layout. Reading `OffsetParent` on a detached element can throw `RmlException` because its previous layout may be stale. `GetLocalStyle` returns only a locally assigned property, while `GetStyle` also resolves inherited and stylesheet values. `AttributeCount`, `IsReplaced` and `DispatcherSummary` provide additional inspection and diagnostics.
