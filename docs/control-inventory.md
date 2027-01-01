# RmlUi 6.3 built-in control API inventory

This inventory compares the pinned public control headers with [RmlElement control operations](../src/RmlUiSharp/RmlElement.Controls.cs), [value operations](../src/RmlUiSharp/RmlElement.cs), [layout inspection](../src/RmlUiSharp/RmlElement.Layout.cs), and the [native control adapter](../native/rmlui-rs/include/controls.hpp). Available means a corresponding managed operation exists. Partial means an overload, signature, ownership or behavior differs. Gap means no public managed equivalent was found. These labels do not imply test coverage or complete behavioral parity.

Each section covers public declarations in its own header. Inherited methods are recorded under their declaring headers, except where a subclass publicly overrides them. Constructors, destructors, operators, protected hooks and private members are excluded. Controls are exposed as `RmlElement`, rather than separate managed subclasses. A control-specific operation checks the native type and rejects an incompatible element.

Run `dotnet run --file tools/inventory.cs` from the repository root to check this inventory alongside the [core](api-inventory.md) and [interface](interface-inventory.md) inventories. Run `dotnet run --file tools/inventory.cs -- --self-test` to exercise missing-name detection for both an interface and a control header. The standard-library-only checker finds distinct public declaration names on individual lines. It is not a C++ parser or a managed parity test. Review overloads, multiline declarations, templates, inherited members and behavior manually. If offline NuGet audit fails, add `-p:NuGetAudit=false`.

## Elements/ElementForm.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementForm.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `Submit` | Available as `SubmitForm(name, value)` on a form element. The bridge invokes the native submit operation, and managed event handlers run according to their subscription mode. `GetFormSubmissionValues(name, value)` reads an owned snapshot from the same native field collector without dispatching. `RmlDocument.ImportElement` copies native forms with supported DOM descendants. Submission uses the controls in the copied form. |

## Elements/ElementFormControl.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementFormControl.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetName`, `SetName` | Available as `ControlName` and `SetControlName`. |
| `GetValue`, `SetValue` | Available as string `Value` and `SetValue` on supported form controls. The native subclass determines the meaning of the value. |
| `IsSubmitted`, `IsDisabled`, `SetDisabled` | Available as `IsSubmitted`, `IsDisabled`, and `SetDisabled`. |

## Elements/ElementFormControlInput.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementFormControlInput.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetValue`, `SetValue`, `IsSubmitted` | Available through `Value`, `SetValue`, and `IsSubmitted`. `RmlDocument.ImportElement` copies native checkboxes, range inputs and button or submit inputs with their default labels. Checkboxes use their checked, value and disabled attributes. Range inputs regenerate their widget children and use the live native slider value as the copied value attribute. Range limits must be finite, the step must be positive, and the recreated widget must report the original value. Button and submit inputs recreate the label from `value`. The submit input triggers its new parent form after insertion. |
| `Select`, `SetSelectionRange`, `GetSelection`, `SetCompositionRange` | Partial as `SelectAllText`, `SetTextSelection`, `TextSelection`, and `SetCompositionRange`. Selection applies to native text and password input types and requires the appropriate focused widget. `RmlTextSelection` collects the range and selected text. Import supports unfocused plain-text inputs with default editor state. Password inputs remain unsupported for import. |

## Elements/ElementFormControlSelect.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementFormControlSelect.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetValue`, `SetValue` | Available as `Value` and `SetValue`. |
| `SetSelection`, `GetSelection`, `GetOption`, `GetNumOptions` | Partial as `SetSelectedOption`, `SelectedOptionIndex`, `GetOption`, and `OptionCount`. Returned options are document-owned element references with managed lifetime checks. |
| `Add` | Partial as `AddOption(rml, value, before, selectable)` and `AddOption(option, before)`. The element overload takes a detached root from the same document. As in native RmlUi, an element with a non-option tag is consumed and returns -1. |
| `Remove`, `RemoveAll` | Available as `RemoveOption` and `ClearOptions`. |
| `ShowSelectBox`, `HideSelectBox`, `CancelSelectBox`, `IsSelectBoxVisible` | Partial as `SetSelectBoxVisible`, `CancelSelectBox`, and `IsSelectBoxVisible`. One managed setter combines show and hide. |

`RmlDocument.ImportElement` uses the destination widget to install independent copies of a native select's active options. It preserves plain option label markup, classes, inline declarations, disabled options and the selected index when values repeat. The source must have finished installing its options and be closed, unfocused and unscrolled. An empty select can be imported with no value. A populated select must have a selected option whose value matches the control. Option labels support plain DOM elements and text. The importer rejects data bindings, active pseudo-classes other than the native checked and disabled states, custom or native widget children, non-DOM content and independent import of a widget-owned option.

## Elements/ElementFormControlTextArea.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementFormControlTextArea.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetValue`, `SetValue` | Available as `Value` and `SetValue`. |
| `SetNumColumns`, `GetNumColumns`, `SetNumRows`, `GetNumRows` | Available as `SetTextAreaColumns`, `TextAreaColumns`, `SetTextAreaRows`, and `TextAreaRows`. |
| `SetMaxLength`, `GetMaxLength`, `SetWordWrap`, `GetWordWrap` | Available as `SetTextAreaMaxLength`, `TextAreaMaxLength`, `SetTextAreaWordWrap`, and `TextAreaWordWrap`. |
| `Select`, `SetSelectionRange`, `GetSelection`, `SetCompositionRange` | Partial as `SelectAllText`, `SetTextSelection`, `TextSelection`, and `SetCompositionRange`. Selection uses the native widget's focus and character-range behavior. |
| `GetIntrinsicDimensions` | Partial as `TryGetIntrinsicDimensions`, with managed vector and ratio outputs. [Importing a textarea](dom-and-events.md#moving-a-subtree-between-documents) recreates its native editor and preserves the literal value when its editor state can be recreated while detached. |

## Elements/ElementProgress.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementProgress.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `GetValue`, `SetValue`, `GetMax`, `SetMax` | Partial as `ProgressValue`, `SetProgressValue`, `ProgressMaximum`, and `SetProgressMaximum`. Managed setters reject non-finite values. `RmlDocument.ImportElement` copies a native progress control's finite value and maximum attributes and recreates its fill in the destination document. |
| `GetIntrinsicDimensions` | Partial as `TryGetIntrinsicDimensions`, which returns managed vector and ratio outputs rather than native references. |

## Elements/ElementTabSet.h

[Pinned header](https://github.com/mikke89/RmlUi/blob/6.3/Include/RmlUi/Core/Elements/ElementTabSet.h).

| Upstream function names | Status and managed mapping |
| --- | --- |
| `SetTab`, `SetPanel` | Partial as `SetTab` and `SetTabPanel` with RML strings or same-document detached elements. The element overloads transfer ownership and replace existing title or panel subtrees. An out-of-range index appends. |
| `RemoveTab`, `GetNumTabs`, `SetActiveTab`, `GetActiveTab` | Available as `RemoveTab`, `TabCount`, `SetActiveTab`, and `ActiveTabIndex`. |
| `ProcessDefaultAction` | Partial as `ProcessTabClick`, which invokes the native click action for the tab set or a descendant using a scoped synthetic event. It can emit `tabchange` and bypasses click listeners. Other inherited default actions are available through normal event dispatch. |
