# DOM, events and input

A context owns documents. A document exposes its root and supports ID and selector queries. `Append` returns the new child, while setters return the element for chaining.

```csharp
var status = document["status"];
status.SetText("Ready").SetClass("active").SetStyle("color", "white");
var child = status.Append("span").SetText("!");
using var subscription = document["button"].Subscribe("click", e =>
    status.SetText($"Clicked {e.TargetId}"));
```

`SetText` inserts plain text. `SetInnerRml` parses markup and replaces children, so only use trusted markup. Replacing children through markup changes, closing a document or disposing its context invalidates affected `RmlElement` references. Query again after structural changes. `Value` and `SetValue` apply to form controls. `Bounds` reflects layout, so update the context before relying on it.

Use `element.GetChildren()` to iterate the immediate DOM children in native order, including text nodes. The read-only list keeps its original membership and order as you edit the DOM. Each entry is a live element reference and follows the same lifetime rules as `GetChild(index)`.

Use `element.IsAlive` to check a saved reference before reading or editing it. A detached element stays alive until its subtree is released. Holding a reference or checking it does not extend the native element's lifetime.

## Named document roots

Register a tag with `ui.RegisterDocumentRootTag("flight-panel")`. Set `context.DocumentsBaseTag` to that tag before loading RML, or pass it to `context.CreateDocument("flight-panel")` for an empty document. A loaded RML file still uses `<body>` for root attributes and children. The native document root has the registered tag, which selectors can match. The active body instancer supplies document behavior, including scripts when Lua is enabled.

Document, stylesheet, script and source paths preserve valid Unicode. Malformed UTF-16 paths fail before native file or script callbacks run.

## Document headers

`RmlDocument.ProcessHeader` applies RmlUi's header pipeline to an existing document. Use it when your application assembles the title and resources in code.

```csharp
document.ProcessHeader(new RmlDocumentHeader(
    sourceUrl: "views/menu.rml",
    title: "Flight controls",
    templateResources: ["templates/common.rml"],
    styleSheets:
    [
        RmlDocumentResource.External("styles/menu.rcss"),
        RmlDocumentResource.Inline("#controls { width: 420px; }", sourceLine: 24)
    ]));
document.Show();
```

The header snapshots its resource lists. Linked resources resolve relative to the source URL through the active system interface. Templates contribute their headers before the document's own styles and scripts. Template cycle detection compares resolved paths within each branch after removing dot segments such as `./`. File loading uses the paths produced by the resolver. RmlUi logs a warning and skips cycles and links beyond 64 templates in a branch. The depth limit also bounds chains of opaque aliases from virtual file providers. Each document header can queue up to 4,096 template references across all branches, including repeated links and references that are skipped. RmlUi warns when further references are dropped and still applies the document's own styles and scripts.

RCSS entries merge in order. A successfully loaded cascade replaces the document's previous stylesheet. If no stylesheet loads, the existing stylesheet stays in use.

The processor updates the source URL and title and hides the document. Call `Show` when you want it to appear again. Inline resources use the document source by default and accept a separate source URL and one-based opening line for diagnostics. A scripting plugin such as Lua handles the script resources in order.

If a managed resource callback fails, `ProcessHeader` propagates the original exception. Native processing may already have applied some changes.

Use `ui.ParseDocumentHeader(stream, sourceUrl)` to inspect a standalone head or the direct head sections of an RML document. RmlUi translates titles and resolves stylesheet and script paths through the current system interface. The returned snapshot owns its contents, including inline source lines and resource order across repeated heads. Parsing leaves the stream open and creates no document, opens no linked files, and runs no scripts. Registered handlers outside the head are ignored. A tag with a separate registered handler inside the head makes the operation fail before that handler runs.

Use `document.ProcessParsedHeader(snapshot)` to replay a standalone snapshot or the header captured in a parser callback, even after the original document has closed. When capturing from a callback, use a body callback after the parser has collected the head. The replay uses the stylesheet and script links already resolved in the snapshot. It skips links with an empty resolved path and resolves template links through the native header pipeline.

## Detached elements

Create elements and text nodes through the document, then insert them into an element from the same document. `AppendChild` and `InsertBefore` transfer a detached root to the parent. `RemoveChild` and `ReplaceChild` return the removed subtree as a detached root, which can be reinserted or released. `Clone` creates another detached root.

```csharp
var item = document.CreateElement("span").SetClass("label");
item.AppendChild(document.CreateTextNode("Ready"));
document["status"].AppendChild(item);

var removed = document["status"].RemoveChild(item);
document["status"].InsertBefore(removed);
```

`IsDetached` is true for roots and descendants in a detached subtree. Call `ReleaseDetached` only on a detached root that is no longer needed. Releasing it invalidates every reference to that subtree. Detached roots are also released when the document responsible for them, their context or the session closes. Insertion requires the same owning document and rejects cycles. `TextContent` reads raw text recursively. `AppendChild` can also create a non-DOM child with `dom: false`.

Use `GetChildView(index, includeNonDom: true)` to inspect live internal children such as native scrollbar widgets. The read-only view follows the selected native child when sibling indices change. Attributes and computed styles are owned snapshots, and the view requires the child and document to remain live. `GetChildSnapshot` copies the immediate child's tag, ID and DOM membership.

### Moving a subtree between documents

Use `AdoptElement` to transfer a detached root between live top-level documents in one session. Existing element references, native identity and element subscriptions follow the subtree. Adoption keeps it detached, with a null `OwnerDocument`, until it is inserted. Once adopted, the destination document is responsible for releasing it. Across contexts, the native render manager, dimensions and density ratio must match. Resources whose wrappers are tied to the source context follow their own disposal rules.

```csharp
var item = source["list"].RemoveChild(source["item"]);
destination.AdoptElement(item);
destination["list"].AppendChild(item);
context.Update();
```

Adoption accepts plain elements, text, and managed custom elements when the source context has no data models. Across contexts, a plain leaf or text node created directly with `CreateElement` or `CreateTextNode` is also eligible with source models if it has never been inserted. A supported subtree is free of native widgets, non-DOM children, model attachments, model declarations and structural bindings. Ordinary data views and controllers bind to the destination parent's model on insertion. The destination context's next update refreshes decorators, masks, filters and backdrop filters, including assets resolved relative to its document. If validation fails, the detached subtree stays with its current document.

Use `ImportElement` to copy a supported subtree into the destination document. An eligible textarea or plain-text input gets a fresh native editor with its authored attributes and literal current value. A plain-text input may have `type="text"` or omit `type`. The source must be initialized, unfocused, and unscrolled, with default selection, no active composition, and only its supported native widget children. A plain-text input also needs its default caret position.

A native `input` with `type="button"` or `type="submit"` can be imported with its default label. The destination factory regenerates that label from `value`. A copied submit input submits its destination form when clicked. Import the whole input with its label. An edited label or authored child makes the input ineligible.

### Raw text nodes

Use `IsTextNode` to identify a native text node. `GetTextNodeText()` reads the node's own raw text, including whitespace and literal escape sequences. `SetTextNodeText(text)` changes that text in place and returns the node. Both methods throw `RmlException` for other elements. An empty string clears the raw text and keeps the node in the tree.

A changed value invalidates layout unless `SuppressTextAutoLayout()` was called for the node. Assigning the same value leaves layout alone. Call `Update()` to recompute invalidated layout. An independent layout pass can still regenerate lines after suppression.

## Events

Use [event attributes](event-attributes.md) to register controller methods in one call. `On` keeps a listener until RmlUi detaches it. A subtree held by `RemoveChild` can retain its listeners. `Subscribe` returns a disposable registration for earlier cancellation. Subscribe on a context to listen at the shared root of every document. Pass `capture: true` to observe events on the way down to the target.

`On` and `Subscribe` deliver a snapshot after native dispatch ends. You can edit the DOM safely in these callbacks. Input processing, `Click`, `DispatchEvent` and `Update` drain the queue before returning. Call `ui.DispatchEvents()` to explicitly drain events queued by other operations.

Pass `onDetach` with `capture` to an element or context `Subscribe` call to release resources when the native listener detaches. The callback runs synchronously once, whether the registration is disposed or RmlUi destroys the element or context root. The callback cannot call RmlUi APIs, and its exceptions propagate from the initiating managed call.

Use `context.DispatchEvent` to target the synthetic context root directly, including in a context with no documents. Pass a name or registered ID and typed parameters. The root is both the target and current element at delivery, and the event follows native cancellation rules. Context listeners receive it without routing through document children.

```csharp
ui.RegisterEventType("selection", interruptible: true, bubbles: true);
using var filter = context.Intercept("selection", e =>
    e.Parameters["enabled"] is true
        ? RmlEventPropagation.Continue
        : RmlEventPropagation.StopImmediate, capture: true);

using var selected = document.Root.Subscribe("selection", e =>
    document.Title = $"{e.TargetId} selected {e.Parameters["count"]}");

bool accepted = document["button"].DispatchEvent("selection",
    new Dictionary<string, object?> { ["enabled"] = true, ["count"] = 3 });
```

`Intercept` runs synchronously. Read the event snapshot and return a propagation decision without calling back into RmlUi. `Stop` completes listeners on the current level. `StopImmediate` stops those listeners too. RmlUi ignores cancellation on noninterruptible events. Earlier deferred listeners still receive their snapshots.

Use `InterceptWithEndpoints` on a context or element when a synchronous handler needs to inspect the target or current element before choosing a propagation decision. An endpoint gives its event-time ID and identifies the synthetic context root. `Matches` compares a reference obtained before dispatch, including an unnamed element. `IsSameElement` compares the two callback endpoints. `HasClass` and `HasPseudoClass` query the native element during the callback. `TryGetAttribute` reports whether a named attribute exists and copies its stored value for use after dispatch. An existing empty or unsupported value is returned as null. `IsAvailable` is false when native dispatch omits the endpoint handle, such as during session shutdown.

Read `endpoints.Target.TagName` or `endpoints.CurrentTarget.HasFocusPseudoClass` directly during interception. The listener receives each element's tag and `:focus` state at entry. A focus or blur default action can change the pseudo-class later. An unavailable endpoint reports an empty tag and false. Calling the live element's methods from this callback still throws.

Use `TryGetParent` on either endpoint to inspect ancestors during the callback. Each parent supports the same tag, identity, class and attribute queries, even if the application has never obtained an `RmlElement` for it. A loaded document's native parent is the synthetic context root. The root, a detached subtree's topmost element and unavailable endpoints have no parent. This walks the live native DOM at the time of each call. Native dispatch collects its listener route before it invokes listeners, so the two paths can differ after a native listener moves an element.

```csharp
using var blockLockedSelection = context.InterceptWithEndpoints("selection", (_, endpoints) =>
{
    var element = endpoints.Target;
    while (element.TryGetParent(out var parent))
    {
        if (parent.HasClass("locked"))
            return RmlEventPropagation.StopImmediate;
        element = parent;
    }
    return RmlEventPropagation.Continue;
}, capture: true);
```

Use `SubscribeWithElements` on a context or element when a deferred handler needs the actual target or current element, including elements without an ID. The callback receives the event snapshot and an `RmlEventElements` value. Each endpoint exposes either a document `Element` or the read-only `ContextRoot`. The current DOM determines whether an endpoint is available when the callback starts. Earlier deferred handlers can attach or remove an element, or unload its document. A returned element follows its document's lifetime rules.

Use `DispatchEvent(type, parameters, interruptible, bubbles)` to choose whether this call can be stopped and whether it reaches ancestor bubble listeners. Capture listeners and native default actions still apply. The registered options remain in effect for other dispatches.

`TargetId` identifies the original target. `CurrentTargetId` identifies the element whose listener received the event. The snapshot includes `Phase`, `Id`, propagation flags, unprojected mouse coordinates and a read-only parameter dictionary. For simple string events, use `DispatchEvent("selection", "Pilot")` and read `e.Value` without a dictionary lookup.

`RmlEvent.DragSource` identifies the dragged element in native drag events received by context or element listeners. In `dragdrop`, the target is the drop destination and the source is the element being dragged. Use `e.DragSource is { } source && source.Matches(element)` to compare a previously obtained element, including an unnamed element. You can retain the copied metadata and identity after dispatch or element destruction. A listener receives null if the source is detached or destroyed when it runs. The `Parameters` dictionary preserves user-supplied `drag_element` values separately from `DragSource`.

Removing the source during a drag cancels the rest of that drag sequence. The event already in progress follows the native listener lifetime and propagation rules, and ordinary pointer input continues.

When a native listener destroys the event target, RmlUi ends the remaining dispatch and skips any pending default actions. `DispatchEvent` returns false, including for noninterruptible events. Snapshots queued before the target was destroyed still reach deferred handlers whose subscriptions remain active.

Use `e.GetParameter("checked", false)` for a Boolean or `e.GetParameter("count", 0)` for an integer. The fallback selects the destination type. For example, `e.GetParameter("token", 0UL)` keeps all 64 bits of an unsigned integer. Numeric reads accept Booleans and 32- or 64-bit numbers. Converting to an integer truncates toward zero and returns the fallback on overflow. `e.GetNumericParameter("mouse_x", 0d)` remains available for double results.

Use the exact type with `GetParameter` for strings, bytes, signed characters, vectors, colors and decoration lists. For example, `e.GetParameter("point", Vector2.Zero)` reads a stored `Vector2`. Only Boolean lookups parse strings.

Use `e.GetConvertedParameter("point", Vector2.Zero)` to also accept a native comma-separated vector string. The opt-in getter uses checked numeric conversions and native text formatting and parsing. You can use it during synchronous interception and after shutdown. `RmlVariant.TryConvert` applies the same rules to owned values outside event handlers. For RCSS byte-color parsing, use `ui.TryParseVariant` on a live session.

`GetConvertedParameter` also accepts an enum fallback, such as `e.GetConvertedParameter("key_identifier", RmlKey.Unknown)`. Enum conversions read a signed 64-bit value and check that it fits the enum's underlying type. Color-stop and box-shadow snapshots can be read by their exact types or formatted as strings with the native formatter, during a callback or after shutdown.

Supported parameter values include null, strings, booleans, `byte`, `sbyte`, 32-bit and 64-bit signed and unsigned integers, `float`, `double`, `System.Numerics.Vector2`, `Vector3`, `Vector4`, `RmlColor`, `RmlColorF`, `RmlColorStopList` and `RmlBoxShadowList`. Other types passed from C# throw `NotSupportedException`. Unsupported native values, including engine pointers, appear as null. Snapshot lookups work during synchronous callbacks and after the session closes.

See [scrolling and document focus](scrolling.md) for smooth scrolling, alignment and focus history.

### Project a synthetic event

Use `PrepareEvent` to inspect how a screen position maps into an element's transformed coordinates. Update layout and render first so the native transform state is current.

```csharp
context.Update().Render();
var projection = document["button"].PrepareEvent("click")
    .WithParameter("button", 0)
    .WithMousePosition(new(75, 35));
var capture = projection.At(document["panel"], RmlEventPhase.Capture).Build();
var screen = projection.WithoutCurrentElement().Build();
```

Each `Build()` creates and releases a native event through the registered instancer. It returns an owned snapshot without invoking listeners or default actions. The capture snapshot carries projected `mouse_x` and `mouse_y` parameters. Its `UnprojectedMousePosition` keeps the original screen coordinates. The second snapshot has no current element and uses the original coordinates.

Use attached elements from the same document. Register custom event types before building a projection. If you supply mouse parameters by name, set both coordinates to finite numbers. Byte and signed byte coordinates widen to integers before native projection.

## Input

Forward mouse position, buttons, wheel, leave, key transitions and text input from the window system using the context methods. Send text separately from key events so composed text works. The returned boolean is RmlUi's propagation result, where `true` means the input may propagate to the application. Forward coordinates in the context's pixel space. Call `Update` once per frame before rendering and after input or DOM changes, then call `Render`. All session operations and subscription disposal belong on the creating thread.

`RmlKey` and `RmlModifiers` follow the identifiers and modifier bits in RmlUi 6.3. Applications can cast values in the custom key range to `RmlKey`. Mouse button indices 0, 1 and 2 mean left, right and middle. `MouseDown` and `MouseUp` also accept integer indices for other buttons.
