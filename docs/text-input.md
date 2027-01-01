# Text input and composition

For committed text, forward the host's text input event to `context.TextInput(text)`. A string can contain several characters. Use `System.Text.Rune` for one Unicode scalar, `char` for one non-surrogate UTF-16 code unit, or `byte` for RmlUi's ASCII overload. The ASCII overload returns false for values above 127. The managed boundary rejects embedded NUL. Forward key events separately for navigation and shortcuts.

## Hosting an input method editor

Register an `IRmlTextInputHandler` to connect a platform input method editor (IME) to RmlUi text controls.

```csharp
using RmlUiSharp;

var editor = new Editor();
using var ui = RmlUi.CreateBuilder().WithTextInputHandler(editor).Build();
using var context = ui.CreateContext("chat", 800, 600);
using var document = context.LoadDocumentFromMemory("""
    <rml><body><input id="message" type="text" value="AかなZ"/></body></rml>
    """).Show();
context.Update();
document["message"].Focus();

if (editor.Active is { } input)
{
    input.SetCompositionRange(1, 3).CommitComposition("仮名");
    input.SetCompositionRange(0, 0).SetCursorPosition(3);
    Console.WriteLine(document["message"].Value); // A仮名Z
}

sealed class Editor : IRmlTextInputHandler
{
    public RmlTextInputContext? Active { get; private set; }

    public void OnActivate(RmlTextInputContext input) => Active = input;

    public void OnDeactivate(RmlTextInputContext input)
    {
        if (Active == input) Active = null;
    }

    public void OnDestroy(RmlTextInputContext input) => OnDeactivate(input);
}
```

Pass a handler to `ui.CreateContext("chat", 800, 600, textInputHandler: editor)` to override the default for one context. A null override uses the default at the time of creation. Use `ui.SetTextInputHandler(editor)` to replace the default for future contexts or `ui.SetTextInputHandler(null)` to clear it. Existing contexts keep their original handler, and previously registered defaults stay alive through session shutdown. The session's `TextInputHandler` property reports the current managed default. Each context's property reports the managed handler selected when that context was created.

The callbacks run synchronously inside RmlUi. Record the reference or notify your platform event loop there. Read bounds or change text on the creating thread after the native call returns. RmlUi reuses a widget's input context on refocus. `IsActive` changes on focus and blur. `IsDestroyed` becomes true before `OnDestroy` and subsequent editor calls throw `ObjectDisposedException`. Hosts with independent simultaneously focused contexts can use one handler per context.

## Ranges and lifetime

- `SelectionRange`, `SetSelectionRange` and `SetCursorPosition` use zero-based Unicode scalar offsets. The end of a range is exclusive. A supplementary character such as 🦊 counts once. To convert a valid UTF-16 prefix to a scalar count, enumerate its runes.
- `BoundingBox` gives the projected text area in screen pixels and can be null when projection fails. It covers the editor’s full box.
- `SetText` replaces a character range directly. Upstream allows this operation to bypass input restrictions. Use it for preedit text, then mark the replacement range with `SetCompositionRange`.
- `CommitComposition` runs RmlUi's composition commit logic, including its length handling. An empty composition range does nothing. Clear the range with `SetCompositionRange(0, 0)` when the platform ends the composition.
- `TextInput`, `SetValue`, `SetText` on the input context, and `CommitComposition` reject strings with unpaired surrogates before changing the text or selection.
- Send a committed edit through one path only. Forwarding it again through `TextInput` can insert it twice.

The host owns the operating system integration, candidate window and event routing. See the upstream [TextInputHandler](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TextInputHandler.h) and [TextInputContext](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/TextInputContext.h) contracts.
