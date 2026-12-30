# Forms and controls

`RmlElement` exposes typed operations for RmlUi's built-in controls. The element must have the appropriate native type. Calling an operation on a different element raises `RmlException`. The ordinary `Value` and `SetValue` methods apply to form controls and use strings.

```csharp
using var ui = RmlUi.Create();
using var context = ui.CreateContext("main", 800, 600);
using var document = context.LoadDocumentFromMemory("""
    <rml><body><form id="settings">
      <input id="name" type="text" name="name" value="Tails" />
      <select id="mode" name="mode" />
      <progress id="load" />
    </form></body></rml>
    """).Show();
context.Update();

var name = document["name"];
name.Focus().SetTextSelection(0, 5);
RmlTextSelection selected = name.TextSelection;
var mode = document["mode"];
mode.AddOption("Normal", "normal");
mode.AddOption("Fast", "fast");
mode.SetSelectedOption(1);
document["load"].SetProgressMaximum(100).SetProgressValue(50);
document["settings"].SubmitForm();
```

Form controls expose name, disabled state and whether RmlUi considers them submittable. `SubmitForm` dispatches RmlUi's submit event. Read the submitted fields from the event's `Parameters`. Use `GetFormSubmissionValues(name, value)` to preview an owned dictionary of the same fields without dispatching an event. RmlUi joins repeated field values with a comma and space and skips disabled, unnamed and nonsubmitting controls.

Text selection uses Unicode scalar offsets and an exclusive end. RmlUi requires the text control to have focus when selecting a range or selecting all. Selection methods on `input` apply to text and password types. They have no effect on other input types. Textareas also expose their rows, columns, maximum character length and word-wrap setting. Changing the character limit can truncate the current value at a scalar boundary. `SetCompositionRange` controls visual IME feedback.

After a textarea has been laid out, `SetValue` or `SetAttribute("value", ...)` changes its value immediately. RmlUi may defer text formatting and scrollbar geometry until `context.Render()` if `context.Update()` has no pending layout work. Read the updated scrollbar geometry after that render pass.

Select controls expose their option count, selected index, option lookup, insertion, removal and dropdown visibility. Option labels accept RML. A negative or out-of-range insertion index appends. An out-of-range selected index clears the selection. Canceling an open dropdown restores the value it had when opened. Options can share a value, so this may resolve to a different index. Returned option elements are borrowed from the same document. Removing an option or closing its document invalidates them.

Progress values are clamped by RmlUi when read. Tab sets expose title and panel RML, active index and removal. When a title or panel index does not exist, RmlUi appends it. Update the context after changing controls to refresh layout and rendering. Event handlers are dispatched after the corresponding managed control operation returns from native code.
