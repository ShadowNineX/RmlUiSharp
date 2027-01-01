using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Selected text and its character range in an input or textarea.</summary>
/// <param name="Start">First selected character.</param>
/// <param name="End">First character after the selection.</param>
/// <param name="Text">Selected text.</param>
public readonly record struct RmlTextSelection(int Start, int End, string Text);

public sealed partial class RmlElement
{
    private int ControlInt(int op) { Ui.Check(Native.ControlInt(Id, op, out var value)); return value; }
    private float ControlFloat(int op) { Ui.Check(Native.ControlFloat(Id, op, out var value)); return value; }
    private RmlElement ControlSet(int op, int a = 0, int b = 0, string text = "", string extra = "")
    {
        Ui.Check(Native.ControlSet(Id, op, a, b, text, extra));
        Ui.DispatchEvents();
        return this;
    }
    private RmlElement ControlSetFloat(int op, float value)
    {
        if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        Ui.Check(Native.ControlSetFloat(Id, op, value));
        Ui.DispatchEvents();
        return this;
    }

    /// <summary>Gets the name of a form control.</summary>
    public string ControlName => Ui.Read(Native.ControlName(Id));
    /// <summary>Sets the name of a form control.</summary>
    public RmlElement SetControlName(string name) => ControlSet(0, text: RmlUi.Utf8Text(name));
    /// <summary>Gets whether a form control is disabled.</summary>
    public bool IsDisabled => ControlInt(0) != 0;
    /// <summary>Enables or disables a form control.</summary>
    public RmlElement SetDisabled(bool disabled = true) => ControlSet(1, disabled ? 1 : 0);
    /// <summary>Gets whether a form control's value is submitted with its form.</summary>
    public bool IsSubmitted => ControlInt(1) != 0;
    /// <summary>Gets whether a checkbox or radio input is checked, even when disabled.</summary>
    /// <exception cref="RmlException">This element is not a checkbox or radio input.</exception>
    public bool IsChecked
    {
        get
        {
            if (TagName != "input" || GetAttribute("type") is not ("checkbox" or "radio"))
                throw new RmlException("Checked state requires a checkbox or radio input.");
            return IsSubmitted;
        }
    }

    /// <summary>Changes the checked state of a checkbox or radio input and returns this element.</summary>
    /// <remarks>Checking a radio input uses RmlUi's native group behavior. An unchanged state leaves the input alone.</remarks>
    /// <exception cref="RmlException">This element is not a checkbox or radio input.</exception>
    public RmlElement SetChecked(bool isChecked = true)
    {
        if (IsChecked == isChecked)
            return this;
        if (isChecked)
            SetAttribute("checked", "");
        else
            RemoveAttribute("checked");
        Ui.DispatchEvents();
        return this;
    }

    /// <summary>Submits a form with optional submitter name and value.</summary>
    public RmlElement SubmitForm(string name = "", string value = "") => ControlSet(2, text: RmlUi.Utf8Text(name), extra: RmlUi.Text(value));

    /// <summary>Copies the fields RmlUi would collect for this form without dispatching a submit event.</summary>
    /// <param name="name">Optional submitter name. An empty name uses the native <c>submit</c> key.</param>
    /// <param name="value">The value contributed by the submitter.</param>
    /// <returns>A read-only snapshot of field names and values.</returns>
    public IReadOnlyDictionary<string, string> GetFormSubmissionValues(string name = "", string value = "")
    {
        var transfer = new AttributeTransfer();
        using var handle = new GCHandle<AttributeTransfer>(transfer);
        Ui.Check(Native.SnapshotFormSubmission(Id, RmlUi.Utf8Text(name), RmlUi.Text(value),
            (nuint)GCHandle<AttributeTransfer>.ToIntPtr(handle)));
        return transfer.Values!.ToDictionary(pair => pair.Key, pair => (string)pair.Value!, StringComparer.Ordinal).AsReadOnly();
    }

    /// <summary>Selects all text in a focused text or password input or textarea.</summary>
    public RmlElement SelectAllText() => ControlSet(3);
    /// <summary>Selects the character range in a focused text or password input or textarea.</summary>
    public RmlElement SetTextSelection(int start, int end) => ControlSet(4, start, end);
    /// <summary>Sets visual IME composition feedback for a character range.</summary>
    public RmlElement SetCompositionRange(int start, int end) => ControlSet(5, start, end);
    /// <summary>Gets the selected character range and text from an input or textarea.</summary>
    public RmlTextSelection TextSelection
    {
        get
        {
            var text = Ui.Read(Native.ControlSelection(Id, out var start, out var end));
            return new(start, end, text);
        }
    }

    /// <summary>Gets the number of options in a select control.</summary>
    public int OptionCount => ControlInt(2);
    /// <summary>Gets the selected option index, or the upstream sentinel when no option is selected.</summary>
    public int SelectedOptionIndex => ControlInt(3);
    /// <summary>Sets the selected option index. An out-of-range index clears the selection.</summary>
    public RmlElement SetSelectedOption(int index) => ControlSet(6, index);
    /// <summary>Gets an option by index, or null when out of bounds.</summary>
    public RmlElement? GetOption(int index)
    {
        var id = Ui.Check(Native.ControlOption(Id, index));
        return id == 0 ? null : new(_document, id);
    }
    /// <summary>Adds an option with RML label content and returns its index.</summary>
    public int AddOption(string rml, string value, int before = -1, bool selectable = true)
    {
        Ui.Check(Native.ControlAddOption(Id, RmlUi.Text(rml), RmlUi.Text(value), before, selectable, out var index));
        Ui.DispatchEvents();
        return index;
    }
    /// <summary>Adds a detached option element to a select control, transferring its ownership.</summary>
    /// <param name="option">A detached root from the same document.</param>
    /// <param name="before">Insertion index, or an out-of-range value to append.</param>
    /// <returns>The inserted index, or -1 if the element is not an option.</returns>
    /// <remarks>An invalid tag is consumed and its references become invalid. Rejected ownership or control types do not consume the element.</remarks>
    public int AddOption(RmlElement option, int before = -1)
    {
        ArgumentNullException.ThrowIfNull(option);
        Ui.Check(Native.ControlAddOptionElement(Id, option.Id, before, out var index));
        Ui.DispatchEvents();
        return index;
    }
    /// <summary>Removes the option at the given index if present.</summary>
    public RmlElement RemoveOption(int index) => ControlSet(7, index);
    /// <summary>Removes all options from a select control.</summary>
    public RmlElement ClearOptions() => ControlSet(8);
    /// <summary>Gets whether the select control's dropdown is visible.</summary>
    public bool IsSelectBoxVisible => ControlInt(4) != 0;
    /// <summary>Shows or hides the select control's dropdown.</summary>
    public RmlElement SetSelectBoxVisible(bool visible = true) => ControlSet(9, visible ? 1 : 0);
    /// <summary>Restores the value from when the dropdown was opened and closes it.</summary>
    public RmlElement CancelSelectBox() => ControlSet(10);

    /// <summary>Gets the approximate number of visible textarea columns.</summary>
    public int TextAreaColumns => ControlInt(5);
    /// <summary>Sets the approximate number of visible textarea columns.</summary>
    public RmlElement SetTextAreaColumns(int columns) => ControlSet(11, columns);
    /// <summary>Gets the number of visible textarea rows.</summary>
    public int TextAreaRows => ControlInt(6);
    /// <summary>Sets the number of visible textarea rows.</summary>
    public RmlElement SetTextAreaRows(int rows) => ControlSet(12, rows);
    /// <summary>Gets the textarea character limit, or a negative value for no limit.</summary>
    public int TextAreaMaxLength => ControlInt(7);
    /// <summary>Sets the textarea character limit, with negative values meaning no limit.</summary>
    public RmlElement SetTextAreaMaxLength(int length) => ControlSet(13, length);
    /// <summary>Gets whether a textarea wraps words.</summary>
    public bool TextAreaWordWrap => ControlInt(8) != 0;
    /// <summary>Enables or disables textarea word wrapping.</summary>
    public RmlElement SetTextAreaWordWrap(bool wrap) => ControlSet(14, wrap ? 1 : 0);

    /// <summary>Gets the progress element's clamped value.</summary>
    public float ProgressValue => ControlFloat(0);
    /// <summary>Sets the progress element's value.</summary>
    public RmlElement SetProgressValue(float value) => ControlSetFloat(0, value);
    /// <summary>Gets the progress element's maximum value.</summary>
    public float ProgressMaximum => ControlFloat(1);
    /// <summary>Sets the progress element's maximum value.</summary>
    public RmlElement SetProgressMaximum(float value) => ControlSetFloat(1, value);

    /// <summary>Gets the number of tabs in a tab set.</summary>
    public int TabCount => ControlInt(9);
    /// <summary>Gets the active tab index.</summary>
    public int ActiveTabIndex => ControlInt(10);
    /// <summary>Sets the active tab index.</summary>
    public RmlElement SetActiveTab(int index) => ControlSet(18, index);
    /// <summary>Sets the title RML for a tab, appending one if needed.</summary>
    public RmlElement SetTab(int index, string rml)
    {
        return ControlSet(15, index, text: RmlUi.Text(rml));
    }
    /// <summary>Sets the panel RML for a tab, appending one if needed.</summary>
    public RmlElement SetTabPanel(int index, string rml)
    {
        return ControlSet(16, index, text: RmlUi.Text(rml));
    }
    /// <summary>Sets a tab title from a detached element, transferring its ownership.</summary>
    /// <param name="index">Tab index, or an out-of-range value to append.</param>
    /// <param name="tab">A detached root from the same document.</param>
    /// <returns>This tab set.</returns>
    public RmlElement SetTab(int index, RmlElement tab) => SetTabElement(index, tab, false);

    /// <summary>Sets a tab panel from a detached element, transferring its ownership.</summary>
    /// <param name="index">Tab index, or an out-of-range value to append.</param>
    /// <param name="panel">A detached root from the same document.</param>
    /// <returns>This tab set.</returns>
    public RmlElement SetTabPanel(int index, RmlElement panel) => SetTabElement(index, panel, true);

    private RmlElement SetTabElement(int index, RmlElement element, bool panel)
    {
        ArgumentNullException.ThrowIfNull(element);
        Ui.Check(Native.ControlSetTabElement(Id, index, element.Id, panel));
        Ui.DispatchEvents();
        return this;
    }
    /// <summary>Removes a tab and its panel if present.</summary>
    public RmlElement RemoveTab(int index) => ControlSet(17, index);

    /// <summary>Runs this tab set's native default click action for the supplied target.</summary>
    /// <param name="target">This tab set or one of its descendants. A target inside a tab title activates that tab.</param>
    /// <returns>This tab set.</returns>
    /// <remarks>The action can emit a <c>tabchange</c> event and bypasses click listeners.</remarks>
    /// <exception cref="RmlException">This element is not a tab set or the target is outside its subtree.</exception>
    public RmlElement ProcessTabClick(RmlElement target)
    {
        ArgumentNullException.ThrowIfNull(target);
        Ui.Check(Native.ControlProcessTabClick(Id, target.Id));
        Ui.DispatchEvents();
        return this;
    }
}
