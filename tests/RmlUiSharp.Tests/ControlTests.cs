namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ControlTests
{
    [Fact]
    public void TextAreaUsesItsNativeLengthFallbackForInvalidFloatingAttributes()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("controls-floating-length", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><textarea id='area' maxlength='4'/></body></rml>");
        var area = document["area"];
        Assert.Equal(4, area.TextAreaMaxLength);

        area.SetAttribute("maxlength", 2.75f);
        Assert.Equal(2, area.TextAreaMaxLength);
        area.SetAttribute("maxlength", (double)int.MaxValue + 1);
        Assert.Equal(-1, area.TextAreaMaxLength);
        area.SetAttribute("maxlength", float.NaN);
        Assert.Equal(-1, area.TextAreaMaxLength);
        area.SetAttribute("maxlength", double.NegativeInfinity);
        Assert.Equal(-1, area.TextAreaMaxLength);
    }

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
    public void TextAreaClampsDimensionsAndSelectsAndTruncatesByUnicodeScalar()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("controls-textarea-unicode", 400, 300);
        using var document = context.LoadDocumentFromMemory("<rml><body><textarea id='area'/></body></rml>").Show();
        context.Update();

        var area = document["area"];
        Assert.Equal(20, area.TextAreaColumns);
        Assert.Equal(2, area.TextAreaRows);
        Assert.Equal(-1, area.TextAreaMaxLength);
        Assert.True(area.TextAreaWordWrap);
        area.SetTextAreaColumns(0).SetTextAreaRows(-3);
        Assert.Equal(1, area.TextAreaColumns);
        Assert.Equal(1, area.TextAreaRows);

        area.SetValue("a🦊éz");
        area.SetTextSelection(1, 3);
        Assert.Equal("", area.TextSelection.Text);
        area.Focus().SetTextSelection(3, 1);
        Assert.Equal(new RmlTextSelection(1, 3, "🦊é"), area.TextSelection);
        area.SelectAllText();
        Assert.Equal(new RmlTextSelection(0, 4, "a🦊éz"), area.TextSelection);
        area.SetTextAreaMaxLength(2);
        Assert.Equal(2, area.TextAreaMaxLength);
        Assert.Equal("a🦊", area.Value);
    }

    [Fact]
    public void TextAreaIntrinsicSizeUsesGlyphWidthAndRoundedLineHeight()
    {
        using var ui = RmlUi.Create();
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "deck");
        using var context = ui.CreateContext("textarea-intrinsics", 400, 300);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              textarea { font-family:deck; font-size:16px; line-height:18.6px; }
            </style></head><body><textarea id="area" cols="5" rows="3"/></body></rml>
            """).Show();
        context.Update();
        var area = document["area"];

        Assert.True(ui.TryMeasureText("m", "deck", 16, out var glyph));
        Assert.True(glyph.Advance > 0);
        Assert.True(area.TryGetIntrinsicDimensions(out var size, out var ratio));
        Assert.Equal(5f * glyph.Advance, size.X);
        Assert.Equal(3f * 19, size.Y);
        Assert.Equal(0f, ratio);

        area.SetTextAreaColumns(8).SetTextAreaRows(2).SetStyle("line-height", "24px");
        context.Update();
        Assert.True(area.TryGetIntrinsicDimensions(out var resized, out var resizedRatio));
        Assert.Equal(8f * glyph.Advance, resized.X);
        Assert.Equal(2f * 24, resized.Y);
        Assert.Equal(0f, resizedRatio);
    }

    [Fact]
    public void TextAreaWordWrapSwitchesTheNativeOverflowAxisWhileFocused()
    {
        using var ui = RmlUi.Create();
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "deck");
        using var context = ui.CreateContext("textarea-wrap", 320, 200);
        const string text = "alpha bravo charlie delta echo foxtrot golf hotel india juliet";
        using var document = context.LoadDocumentFromMemory($$"""
            <rml><head><style>
              textarea { display:block; width:80px; height:55px; font-family:deck; font-size:16px; line-height:18px; }
              scrollbarvertical { width:9px; }
              scrollbarhorizontal { height:11px; }
            </style></head><body><textarea id="area">{{text}}</textarea></body></rml>
            """).Show();
        context.Update();
        var area = document["area"];
        area.Focus().SetTextSelection(0, 5);
        context.Update();
        Assert.Equal(0f, area.GetScrollbarSize(RmlScrollbarOrientation.Horizontal));
        Assert.Equal(9f, area.GetScrollbarSize(RmlScrollbarOrientation.Vertical));

        Assert.Same(area, area.SetTextAreaWordWrap(false));
        context.Update();
        Assert.Equal(11f, area.GetScrollbarSize(RmlScrollbarOrientation.Horizontal));
        Assert.Equal(0f, area.GetScrollbarSize(RmlScrollbarOrientation.Vertical));
        Assert.Equal("area", context.FocusElement?.ElementId);
        Assert.Equal(new RmlTextSelection(0, 5, "alpha"), area.TextSelection);

        area.SetTextAreaWordWrap(true);
        context.Update();
        Assert.Equal(0f, area.GetScrollbarSize(RmlScrollbarOrientation.Horizontal));
        Assert.Equal(9f, area.GetScrollbarSize(RmlScrollbarOrientation.Vertical));
        Assert.Equal("area", context.FocusElement?.ElementId);
        Assert.Equal(new RmlTextSelection(0, 5, "alpha"), area.TextSelection);
        Assert.Equal(text, area.Value);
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
    public void CancelingSelectBoxRestoresItsOpeningValueThroughOptionLookup()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("controls-select-cancel", 400, 300);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><select id="select">
              <option value="same">First</option>
              <option value="different">Second</option>
              <option value="same" selected="">Third</option>
            </select></body></rml>
            """).Show();
        context.Update();

        var select = document["select"];
        Assert.Equal(2, select.SelectedOptionIndex);
        Assert.Equal("same", select.Value);

        select.SetSelectBoxVisible().SetSelectedOption(1).SetSelectBoxVisible();
        Assert.True(select.IsSelectBoxVisible);
        Assert.Equal("different", select.Value);
        select.CancelSelectBox();
        Assert.False(select.IsSelectBoxVisible);
        Assert.Equal(0, select.SelectedOptionIndex);
        Assert.Equal("same", select.Value);
        Assert.True(select.GetOption(0)!.HasPseudoClass("checked"));
        Assert.False(select.GetOption(1)!.HasPseudoClass("checked"));
        Assert.False(select.GetOption(2)!.HasPseudoClass("checked"));

        select.SetSelectBoxVisible().SetSelectedOption(1).SetSelectBoxVisible(false);
        select.CancelSelectBox();
        Assert.Equal("different", select.Value);
        Assert.Equal(1, select.SelectedOptionIndex);
    }

    [Fact]
    public void SelectMarkupOptionsHonorDisabledClicksAndReleaseRemovedHandles()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("select-mutation", 320, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><select id='choice'/></body></rml>").Show();
        var select = document["choice"];
        Assert.Equal(0, select.AddOption("<span>First</span>", "first"));
        Assert.Equal(1, select.AddOption("<span>Last</span>", "last", before: 99));
        Assert.Equal(1, select.AddOption("<span>Unavailable</span>", "disabled", before: 1, selectable: false));
        context.Update();

        var first = Assert.IsType<RmlElement>(select.GetOption(0));
        var disabled = Assert.IsType<RmlElement>(select.GetOption(1));
        var last = Assert.IsType<RmlElement>(select.GetOption(2));
        Assert.Equal("span", disabled.FirstChild?.TagName);
        Assert.Equal("Unavailable", disabled.TextContent);
        Assert.True(disabled.HasAttribute("disabled"));
        Assert.True(first.HasPseudoClass("checked"));

        select.Focus().SetSelectBoxVisible();
        context.Update();
        disabled.Click();
        Assert.True(select.IsSelectBoxVisible);
        Assert.Equal("first", select.Value);

        Assert.Same(select, select.SetValue("last"));
        Assert.Equal("last", select.Value);
        Assert.Equal(2, select.SelectedOptionIndex);
        Assert.True(last.HasPseudoClass("checked"));
        Assert.False(first.HasPseudoClass("checked"));

        select.RemoveOption(-1).RemoveOption(99);
        Assert.Equal(3, select.OptionCount);
        Assert.Same(select, select.RemoveOption(2));
        Assert.Throws<RmlException>(() => last.TagName);
        Assert.Equal(-1, select.SelectedOptionIndex);
        Assert.Equal("", select.Value);
        Assert.Same(select, select.ClearOptions());
        Assert.Equal(0, select.OptionCount);
        Assert.Throws<RmlException>(() => first.TagName);
        Assert.Throws<RmlException>(() => disabled.TagName);
    }

    [Fact]
    public void SelectDataValueSynchronizesTheModelAndSelectedOption()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("controls-select-binding", 400, 300);
        using var model = context.CreateDataModel("model").Bind("mode", "fast");
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><select id="select" data-value="mode">
              <option value="normal">Normal</option>
              <option value="fast">Fast</option>
            </select><p id="output">{{mode}}</p></body></rml>
            """).Show();
        context.Update();

        var select = document["select"];
        Assert.Equal("fast", select.Value);
        Assert.Equal(1, select.SelectedOptionIndex);
        model.Set("mode", "normal");
        context.Update();
        Assert.Equal("normal", select.Value);
        Assert.Equal(0, select.SelectedOptionIndex);

        select.SetSelectedOption(1);
        Assert.Equal("fast", model.GetString("mode"));
        context.Update();
        Assert.Equal("fast", document["output"].TextContent);
    }

    [Fact]
    public void ProgressIntrinsicDimensionsFollowContextScaleAndComputedLineHeight()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("progress-intrinsic-size", 400, 300);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><progress id="progress" style="line-height: 20px;"/></body></rml>
            """).Show();
        context.Update();
        var progress = document["progress"];

        Assert.True(progress.TryGetIntrinsicDimensions(out var dimensions, out var ratio));
        Assert.Equal(new System.Numerics.Vector2(256, 20), dimensions);
        Assert.Equal(0f, ratio);

        context.SetScale(2);
        progress.SetStyle("line-height", "32px");
        context.Update();

        Assert.True(progress.TryGetIntrinsicDimensions(out dimensions, out ratio));
        Assert.Equal(new System.Numerics.Vector2(512, 32), dimensions);
        Assert.Equal(0f, ratio);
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
        tabs.SetTab(-1, "Appended").SetTabPanel(-1, "Appended panel");
        Assert.Equal(2, tabs.TabCount);
        Assert.Throws<RmlException>(() => progress.SetActiveTab(0));
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => tabs.TabCount);
    }

    [Fact]
    public void OptionElementTransferPreservesOwnedReferencesAndRejectsInvalidOwnership()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("controls-option-transfer", 400, 300);
        using var document = context.LoadDocumentFromMemory("<rml><body><select id='select'/><div id='attached'/></body></rml>").Show();
        using var other = context.LoadDocumentFromMemory("<rml><body/></rml>");
        context.Update();
        var select = document["select"];
        var option = document.CreateElement("option").SetAttribute("value", "first").SetText("First");
        var child = option.Append("span").SetText(" child");
        Assert.Equal(0, select.AddOption(option));
        Assert.False(option.IsDetached);
        Assert.Equal("First child", option.TextContent);
        Assert.Equal(" child", child.TextContent);
        Assert.Equal(0, select.AddOption(document.CreateElement("option").SetText("Inserted"), 0));
        Assert.Equal(2, select.AddOption(document.CreateElement("option").SetText("Appended"), 99));
        Assert.Equal("First child", select.GetOption(1)!.TextContent);
        var foreign = other.CreateElement("option");
        Assert.Throws<RmlException>(() => select.AddOption(foreign));
        Assert.True(foreign.IsDetached);
        var attached = document["attached"];
        Assert.Throws<RmlException>(() => select.AddOption(attached));
        Assert.False(attached.IsDetached);
        var wrongControlOption = document.CreateElement("option");
        Assert.Throws<RmlException>(() => attached.AddOption(wrongControlOption));
        Assert.True(wrongControlOption.IsDetached);
        Assert.Throws<ArgumentNullException>(() => select.AddOption(null!));
        var invalid = document.CreateElement("div");
        var invalidChild = invalid.Append("span");
        Assert.Equal(-1, select.AddOption(invalid));
        Assert.Throws<RmlException>(() => invalid.TagName);
        Assert.Throws<RmlException>(() => invalidChild.TagName);
        select.RemoveOption(1);
        Assert.Throws<RmlException>(() => option.TagName);
        Assert.Throws<RmlException>(() => child.TagName);
    }

    [Fact]
    public void TabElementTransferReplacesAndInvalidatesPreviousSubtrees()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("controls-tab-transfer", 400, 300);
        using var document = context.LoadDocumentFromMemory("<rml><body><tabset id='tabs'/><div id='attached'/></body></rml>").Show();
        using var other = context.LoadDocumentFromMemory("<rml><body/></rml>");
        context.Update();
        var tabs = document["tabs"];
        var title = document.CreateElement("tab").SetText("Title");
        var child = title.Append("span").SetText(" child");
        var panel = document.CreateElement("panel").SetText("Panel");
        Assert.Same(tabs, tabs.SetTab(-1, title).SetTabPanel(-1, panel));
        Assert.Equal(1, tabs.TabCount);
        Assert.False(title.IsDetached);
        Assert.Equal("Title child", title.TextContent);
        Assert.Equal("Panel", panel.TextContent);
        var replacement = document.CreateElement("tab").SetText("Replacement");
        tabs.SetTab(0, replacement);
        Assert.Throws<RmlException>(() => title.TagName);
        Assert.Throws<RmlException>(() => child.TagName);
        Assert.False(replacement.IsDetached);
        var replacementPanel = document.CreateElement("panel");
        tabs.SetTabPanel(0, replacementPanel);
        Assert.Throws<RmlException>(() => panel.TagName);
        tabs.SetTab(99, document.CreateElement("tab")).SetTabPanel(99, document.CreateElement("panel"));
        Assert.Equal(2, tabs.TabCount);
        var foreign = other.CreateElement("tab");
        Assert.Throws<RmlException>(() => tabs.SetTab(0, foreign));
        Assert.True(foreign.IsDetached);
        var attached = document["attached"];
        Assert.Throws<RmlException>(() => tabs.SetTabPanel(0, attached));
        Assert.False(attached.IsDetached);
        var wrongControlTitle = document.CreateElement("tab");
        Assert.Throws<RmlException>(() => attached.SetTab(0, wrongControlTitle));
        Assert.True(wrongControlTitle.IsDetached);
        Assert.Throws<ArgumentNullException>(() => tabs.SetTab(0, (RmlElement)null!));
        Assert.Throws<ArgumentNullException>(() => tabs.SetTabPanel(0, (RmlElement)null!));
    }
}
