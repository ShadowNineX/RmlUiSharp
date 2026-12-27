namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ControlTests
{
    [Fact]
    public void InputAndTextareaSelectionAndFormProperties()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("controls-text", 400, 300);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><form id="form"><input id="input" type="text" name="old" value="hello"/><textarea id="area">world</textarea></form></body></rml>
            """).Show();
        context.Update();
        var input = document["input"];
        Assert.Equal("old", input.ControlName);
        input.SetControlName("new").SetDisabled();
        Assert.Equal("new", input.ControlName);
        Assert.True(input.IsDisabled);
        input.SetDisabled(false);
        Assert.False(input.IsDisabled);
        Assert.True(input.IsSubmitted);
        input.Focus();
        input.SetTextSelection(1, 4);
        Assert.Equal(new RmlTextSelection(1, 4, "ell"), input.TextSelection);
        input.SelectAllText();
        Assert.Equal("hello", input.TextSelection.Text);
        input.SetCompositionRange(0, 2);

        var area = document["area"];
        area.SetTextAreaColumns(33).SetTextAreaRows(4).SetTextAreaMaxLength(25).SetTextAreaWordWrap(false);
        Assert.Equal(33, area.TextAreaColumns);
        Assert.Equal(4, area.TextAreaRows);
        Assert.Equal(25, area.TextAreaMaxLength);
        Assert.False(area.TextAreaWordWrap);
        area.SetTextAreaWordWrap(true).SetValue("world");
        Assert.True(area.TextAreaWordWrap);
        area.Focus();
        area.SetTextSelection(1, 4);
        Assert.Equal(new RmlTextSelection(1, 4, "orl"), area.TextSelection);
        area.SelectAllText().SetCompositionRange(0, 2);
        Assert.Equal("world", area.TextSelection.Text);
        area.SetTextAreaMaxLength(-1);
        Assert.Equal(-1, area.TextAreaMaxLength);
        Assert.Throws<RmlException>(() => document["form"].SelectAllText());

        var submitted = 0;
        using var listener = document["form"].Subscribe("submit", _ => submitted++);
        document["form"].SubmitForm("button", "send");
        Assert.Equal(1, submitted);
        Assert.Throws<RmlException>(() => input.SubmitForm());
    }

    [Fact]
    public void SelectOptionsAreDocumentOwnedAndInvalidatedOnRemoval()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("controls-select", 400, 300);
        using var document = context.LoadDocumentFromMemory("<rml><body><select id='select'></select></body></rml>").Show();
        context.Update();
        var select = document["select"];
        Assert.Equal(0, select.OptionCount);
        Assert.Equal(0, select.AddOption("First", "a"));
        Assert.Equal(1, select.AddOption("Second", "b"));
        Assert.Equal(2, select.OptionCount);
        Assert.Equal(1, select.AddOption("Disabled", "c", before: 1, selectable: false));
        Assert.Equal(3, select.OptionCount);
        var first = select.GetOption(0)!;
        Assert.Equal("option", first.TagName);
        Assert.Null(select.GetOption(100));
        select.SetSelectedOption(2);
        Assert.Equal(2, select.SelectedOptionIndex);
        Assert.Equal("b", select.Value);
        select.SetSelectedOption(100);
        Assert.Equal(-1, select.SelectedOptionIndex);
        select.SetSelectedOption(2);
        select.SetSelectBoxVisible();
        Assert.True(select.IsSelectBoxVisible);
        select.CancelSelectBox();
        Assert.False(select.IsSelectBoxVisible);
        select.SetSelectBoxVisible().SetSelectBoxVisible(false);
        Assert.False(select.IsSelectBoxVisible);
        select.RemoveOption(0);
        Assert.Equal(2, select.OptionCount);
        Assert.Throws<RmlException>(() => first.TagName);
        select.ClearOptions();
        Assert.Equal(0, select.OptionCount);
        Assert.Throws<RmlException>(() => document.Root.GetOption(0));
    }

    [Fact]
    public void ProgressAndTabsExposeTheirNativeValues()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("controls-other", 400, 300);
        using var document = context.LoadDocumentFromMemory("<rml><body><progress id='progress'/><tabset id='tabs'/></body></rml>").Show();
        context.Update();
        var progress = document["progress"];
        progress.SetProgressMaximum(10).SetProgressValue(4);
        Assert.Equal(10, progress.ProgressMaximum);
        Assert.Equal(4, progress.ProgressValue);
        progress.SetProgressValue(20);
        Assert.Equal(10, progress.ProgressValue);
        Assert.Throws<ArgumentOutOfRangeException>(() => progress.SetProgressValue(float.NaN));
        var tabs = document["tabs"];
        tabs.SetTab(0, "One").SetTabPanel(0, "First").SetTab(1, "Two").SetTabPanel(1, "Second");
        Assert.Equal(2, tabs.TabCount);
        var changes = 0;
        using var listener = tabs.Subscribe("tabchange", _ => changes++);
        tabs.SetActiveTab(1);
        Assert.Equal(1, tabs.ActiveTabIndex);
        Assert.Equal(1, changes);
        tabs.RemoveTab(0);
        Assert.Equal(1, tabs.TabCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => tabs.SetTab(-1, "bad"));
        Assert.Throws<RmlException>(() => progress.SetActiveTab(0));
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => tabs.TabCount);
    }
}
