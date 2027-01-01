namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DomImportTests
{
    private sealed class Behavior : IRmlCustomElement
    {
        public int Releases { get; private set; }
        public void OnRelease() => Releases++;
    }

    [Fact]
    public void ImportRetainsExactDomDataAcrossContextAndSourceDisposal()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("import-source", 100, 100);
        using var second = ui.CreateContext("import-destination", 100, 100);
        using var source = first.LoadDocumentFromMemory("<rml><body><div id='source'><span style='height: 20px' class='initial'/></div></body></rml>");
        using var destination = second.LoadDocumentFromMemory("<rml><body/></rml>");
        var original = source["source"];
        var originalChild = original.GetChild(0)!;
        originalChild.SetAttribute("level", 42).SetClass("initial", false).SetClass("active")
            .RemoveStyle("height").SetStyle("width", "17px").SetStyle("--dim", "29px")
            .SetStyle("margin", "var(--dim)");
        const string literal = "  \t<&>{value}\n  ";
        originalChild.AppendChild(source.CreateTextNode(literal));
        original.AppendChild(source.CreateElement("span").SetText("hidden"), dom: false);
        var clicks = 0;
        using var subscription = original.Subscribe("click", _ => clicks++);

        var imported = destination.ImportElement(original);
        var child = imported.GetChild(0)!;
        Assert.True(imported.IsDetached);
        Assert.Equal(1, imported.ChildCount);
        Assert.Equal(42, child.GetAttribute("level", 0));
        Assert.False(child.HasClass("initial"));
        Assert.True(child.HasClass("active"));
        Assert.Equal("initial", child.GetAttribute("class"));
        Assert.Equal("height: 20px", child.GetAttribute("style"));
        Assert.Equal(literal, child.TextContent);
        Assert.Throws<RmlException>(() => source.Root.AppendChild(imported));
        source.Close();

        destination.Root.AppendChild(imported);
        second.Update();
        Assert.False(imported.IsDetached);
        Assert.Equal("17px", child.GetStyle("width"));
        Assert.Equal("29px", child.GetStyle("margin-top"));
        Assert.NotEqual("20px", child.GetStyle("height"));
        imported.Click();
        second.Update();
        Assert.Equal(0, clicks);
    }

    [Fact]
    public void ImportUsesOriginalManagedFactoryAndReleasesARejectedPartialClone()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("import-factory", 100, 100);
        using var source = context.LoadDocumentFromMemory("<rml><body/></rml>");
        using var destination = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var created = new List<(RmlElementInstantiation Args, Behavior Behavior)>();
        bool rejectLast = false;
        ui.RegisterElementInstancer("import-behavior", args =>
        {
            if (rejectLast && args.Attributes.TryGetValue("id", out var id) && Equals(id, "last")) return null;
            var behavior = new Behavior();
            created.Add((args, behavior));
            return behavior;
        });
        var root = source.Root.InstanceElement("import-behavior", "alias-root");
        root.SetAttribute("id", "first").SetAttribute("level", 72);
        root.AppendChild(source.Root.InstanceElement("import-behavior", "alias-child").SetAttribute("id", "last"));

        var copy = destination.ImportElement(root);
        Assert.Equal("alias-root", copy.TagName);
        Assert.Equal("alias-child", copy.GetChild(0)!.TagName);
        Assert.Null(created[2].Args.ParentTag);
        Assert.Equal("alias-root", created[3].Args.ParentTag);
        Assert.Equal("first", created[3].Args.ParentId);
        Assert.Equal(72, created[2].Args.Attributes["level"]);
        copy.ReleaseDetached();
        Assert.Equal(1, created[2].Behavior.Releases);
        Assert.Equal(1, created[3].Behavior.Releases);
        Assert.Equal(0, created[0].Behavior.Releases);

        rejectLast = true;
        Assert.Throws<RmlException>(() => destination.ImportElement(root));
        Assert.Equal(1, created[4].Behavior.Releases);
        Assert.True(root.IsDetached);
        Assert.Equal(1, root.ChildCount);
    }

    [Theory]
    [InlineData("progress")]
    [InlineData("progressbar")]
    public void ImportRecreatesProgressFillAndPreservesRawWidgetState(string tag)
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("progress-source", 150, 100);
        using var second = ui.CreateContext("progress-destination", 200, 150);
        using var source = first.LoadDocumentFromMemory($"""
            <rml><body><{tag} id="meter" style="width:70px;height:12px;"
              direction="counter-clockwise" start-edge="left"><span id="label">Loading</span></{tag}></body></rml>
            """);
        using var destination = second.LoadDocumentFromMemory("<rml><body/></rml>").Show();
        var original = source["meter"].SetProgressMaximum(125).SetProgressValue(150);
        Assert.Equal(125f, original.ProgressValue);

        var imported = destination.ImportElement(original);
        Assert.True(imported.IsDetached);
        Assert.Equal(tag, imported.TagName);
        Assert.True(imported.MatchesNativeClassOf(original));
        Assert.Equal(125f, imported.ProgressMaximum);
        Assert.Equal(125f, imported.ProgressValue);
        Assert.Equal(150f, imported.GetAttribute("value", 0f));
        Assert.Equal("counter-clockwise", imported.GetAttribute("direction"));
        Assert.Equal("left", imported.GetAttribute("start-edge"));
        Assert.Equal(1, imported.ChildCount);
        Assert.Equal(2, imported.GetChildCount(includeNonDom: true));
        Assert.Equal(new RmlElementChildSnapshot("fill", "", false), imported.GetChildSnapshot(1, includeNonDom: true));

        original.SetProgressValue(10);
        source.Close();
        destination.Root.AppendChild(imported);
        second.Update();
        Assert.Equal("Loading", imported.GetChild(0)!.TextContent);
        Assert.Equal(70f, imported.Bounds.Width);
        imported.SetProgressMaximum(200);
        Assert.Equal(150f, imported.ProgressValue);
    }

    [Fact]
    public void ImportRejectsNonfiniteOrUnrepresentableProgressNumbers()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("import-progress-numeric", 100, 100);
        using var source = context.LoadDocumentFromMemory("<rml><body><progress id='meter'/></body></rml>");
        using var destination = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var progress = source["meter"];
        progress.SetAttribute("value", "1e1000");
        Assert.Contains("progress", Assert.Throws<RmlException>(() => destination.ImportElement(progress)).Message);
        progress.SetAttribute("value", "NaN");
        Assert.Throws<RmlException>(() => destination.ImportElement(progress));
        progress.SetAttribute("value", "12px").SetAttribute("max", double.MaxValue);
        Assert.Throws<RmlException>(() => destination.ImportElement(progress));

        progress.SetAttribute("max", "-1");
        var copy = destination.ImportElement(progress);
        Assert.Equal(1f, copy.ProgressMaximum);
        Assert.Equal(1f, copy.ProgressValue);
        Assert.Equal("12px", copy.GetAttribute("value"));
        copy.ReleaseDetached();
    }

    [Fact]
    public void ImportRecreatesCheckboxStateAndLeavesFocusWithTheSource()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("checkbox-source", 150, 100);
        using var second = ui.CreateContext("checkbox-destination", 150, 100);
        using var source = first.LoadDocumentFromMemory("""
            <rml><body><div id="options">
              <input id="enabled" type="checkbox" checked="checked"/>
              <input id="disabled" type="checkbox" disabled="disabled" value="keep"/>
            </div></body></rml>
            """).Show();
        using var destination = second.LoadDocumentFromMemory("<rml><body/></rml>").Show();
        first.Update();
        var original = source["enabled"];
        Assert.True(original.TryFocus());

        var imported = destination.ImportElement(source["options"]);
        Assert.True(imported.IsDetached);
        Assert.Equal("enabled", first.FocusElement?.ElementId);
        var enabled = imported.GetChild(0)!;
        var disabled = imported.GetChild(1)!;
        Assert.True(enabled.MatchesNativeClassOf(original));
        Assert.Equal("on", enabled.Value);
        Assert.True(enabled.IsSubmitted);
        Assert.True(enabled.HasPseudoClass("checked"));
        Assert.False(enabled.HasAttribute("value"));
        Assert.Equal("keep", disabled.Value);
        Assert.True(disabled.IsDisabled);
        Assert.True(disabled.HasPseudoClass("disabled"));
        Assert.False(disabled.IsSubmitted);

        destination.Root.AppendChild(imported);
        second.Update();
        Assert.Equal("enabled", first.FocusElement?.ElementId);
        Assert.NotEqual("enabled", second.FocusElement?.ElementId);
        enabled.Click();
        disabled.Click();

        Assert.False(enabled.IsSubmitted);
        Assert.False(enabled.HasAttribute("checked"));
        Assert.False(disabled.IsSubmitted);
        Assert.True(original.IsSubmitted);
    }

    [Fact]
    public void ImportRecreatesNativeFormSubmissionFromDestinationControls()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("form-import-source", 150, 100);
        using var second = ui.CreateContext("form-import-destination", 150, 100);
        using var source = first.LoadDocumentFromMemory("""
            <rml><body><form id="preferences">
              <div><input id="flight" type="checkbox" name="route" value="flight" checked="checked"/></div>
              <input type="checkbox" name="route" value="disabled" checked="checked" disabled="disabled"/>
              <input type="checkbox" name="route" value="ground"/>
            </form></body></rml>
            """);
        using var destination = second.LoadDocumentFromMemory("<rml><body><form id='other'/></body></rml>");
        var original = source["preferences"];
        var sourceSubmissions = 0;
        using var sourceListener = original.Subscribe("submit", _ => sourceSubmissions++);

        var imported = destination.ImportElement(original);
        var checkbox = destination.ImportElement(source["flight"]);
        Assert.True(imported.IsDetached);
        Assert.True(checkbox.IsDetached);
        Assert.True(imported.MatchesNativeClassOf(original));
        Assert.Equal(3, imported.ChildCount);
        Assert.Equal("send, flight", imported.GetFormSubmissionValues("route", "send")["route"]);
        imported.SubmitForm("route", "send");
        Assert.Equal(0, sourceSubmissions);

        source.Close();
        destination.Root.AppendChild(imported);
        var other = destination["other"];
        other.AppendChild(checkbox);
        var submitted = new List<RmlEvent>();
        using var listener = imported.Subscribe("submit", submitted.Add);
        imported.GetChild(2)!.SetAttribute("checked", "checked");
        imported.SubmitForm("route", "send");

        Assert.Equal("send, ground, flight", Assert.Single(Assert.Single(submitted).Parameters).Value);
        Assert.Equal("send, flight", other.GetFormSubmissionValues("route", "send")["route"]);
    }

    [Fact]
    public void ImportRestoresLiveRangeValueAndCreatesAnIndependentDestinationSlider()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("range-source", 300, 100);
        using var second = ui.CreateContext("range-destination", 300, 100);
        using var source = first.LoadDocumentFromMemory("""
            <rml><body><form id="ranges">
              <input id="throttle" type="range" name="power" min="2" max="10" step="2" value="4"/>
            </form></body></rml>
            """).Show();
        using var destination = second.LoadDocumentFromMemory("<rml><body/></rml>").Show();
        first.Update();

        var original = source["throttle"].Focus();
        first.KeyDown(RmlKey.Right);
        first.KeyUp(RmlKey.Right);
        Assert.Equal("6.000000", original.Value);
        Assert.Equal(6f, original.GetAttribute("value", -1f));

        original.SetAttribute("max", 2);
        first.KeyDown(RmlKey.Right);
        first.KeyUp(RmlKey.Right);
        var liveValue = original.Value;
        Assert.Equal("2.000000", liveValue);
        Assert.Equal(6f, original.GetAttribute("value", -1f));
        Assert.Equal(liveValue, source["ranges"].GetFormSubmissionValues()["power"]);
        var nativeChildCount = original.GetChildCount(includeNonDom: true);
        Assert.True(nativeChildCount > 0);

        var form = destination.ImportElement(source["ranges"]);
        var slider = Assert.IsType<RmlElement>(form.GetChild(0));
        Assert.True(form.IsDetached);
        Assert.Equal(liveValue, slider.Value);
        Assert.Equal(2f, slider.GetAttribute("value", -1f));
        Assert.Equal(0, slider.ChildCount);
        Assert.Equal(nativeChildCount, slider.GetChildCount(includeNonDom: true));

        destination.Root.AppendChild(form);
        slider.SetAttribute("max", 10);
        second.Update();
        slider.Focus();
        second.KeyDown(RmlKey.Right);
        second.KeyUp(RmlKey.Right);
        Assert.Equal("4.000000", slider.Value);
        Assert.Equal("4.000000", form.GetFormSubmissionValues()["power"]);
        Assert.Equal(liveValue, original.Value);
        Assert.Equal("throttle", first.FocusElement?.ElementId);
        source.Close();
        Assert.Equal("4.000000", slider.Value);
    }

    [Fact]
    public void ImportRejectsRangeStateThatTheFactoryCannotRestore()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("range-reject", 300, 100);
        using var source = context.LoadDocumentFromMemory("""
            <rml><body><input id="range" type="range" value="4"/></body></rml>
            """);
        using var destination = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var original = source["range"];

        original.SetAttribute("step", 0);
        Assert.Contains("range", Assert.Throws<RmlException>(() => destination.ImportElement(original)).Message);
        original.SetAttribute("step", 10);
        Assert.Equal("4.000000", original.Value);
        Assert.Contains("range", Assert.Throws<RmlException>(() => destination.ImportElement(original)).Message);
        Assert.Equal("4.000000", original.Value);
        Assert.Equal(0, destination.Root.ChildCount);
    }

    [Fact]
    public void ImportRecreatesInputLabelsAndSubmitsOnlyThroughDestinationSubmitInputs()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("submit-source", 150, 100);
        using var second = ui.CreateContext("submit-destination", 150, 100);
        using var source = first.LoadDocumentFromMemory("""
            <rml><body><form id="actions">
              <input id="route" type="checkbox" name="route" value="flight" checked="checked"/>
              <input id="preview" type="button" name="action" value="Preview"/>
              <input id="disabled" type="submit" name="action" value="Disabled" disabled="disabled"/>
              <input id="submit" type="submit" name="action" value="Launch"/>
              <input id="blank" type="button"/>
            </form></body></rml>
            """);
        using var destination = second.LoadDocumentFromMemory("<rml><body/></rml>");
        var sourceSubmissions = 0;
        using var sourceListener = source["actions"].Subscribe("submit", _ => sourceSubmissions++);

        var form = destination.ImportElement(source["actions"]);
        Assert.True(form.IsDetached);
        destination.Root.AppendChild(form);
        var submit = destination["submit"];
        Assert.Equal(1, submit.ChildCount);
        Assert.Equal("Launch", submit.GetChild(0)!.GetTextNodeText());
        Assert.Equal(0, destination["blank"].ChildCount);
        Assert.Equal("Preview", destination["preview"].GetChild(0)!.GetTextNodeText());
        submit.SetValue("Take off");
        Assert.Equal("Take off", submit.GetChild(0)!.GetTextNodeText());
        Assert.Equal("Launch", source["submit"].Value);

        var submitted = new List<RmlEvent>();
        using var listener = form.Subscribe("submit", submitted.Add);
        destination["preview"].Click();
        destination["disabled"].Click();
        Assert.Empty(submitted);
        submit.Click();

        var payload = Assert.Single(submitted).Parameters;
        Assert.Equal(2, payload.Count);
        Assert.Equal("Take off", payload["action"]);
        Assert.Equal("flight", payload["route"]);
        Assert.Equal(0, sourceSubmissions);
    }

    [Fact]
    public void ImportRejectsCheckboxOverridesAndOtherInputTypes()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("import-input-rejections", 100, 100);
        using var source = context.LoadDocumentFromMemory("""
            <rml><body>
              <input id="radio" type="radio" name="route" checked="checked"/>
              <input id="password" type="password"/>
              <input id="changed" type="button" value="Generated label"/>
              <input id="overridden" type="checkbox" checked="checked"/>
            </body></rml>
            """);
        using var destination = context.LoadDocumentFromMemory("""
            <rml><body><input id="peer" type="radio" name="route" checked="checked"/></body></rml>
            """);

        source["changed"].SetAttribute("type", "checkbox");
        Assert.NotEqual(0, source["changed"].ChildCount);
        source["overridden"].SetPseudoClass("checked", false);
        foreach (var id in new[] { "radio", "password" })
        {
            var input = source[id];
            Assert.Contains("supports only native", Assert.Throws<RmlException>(() => destination.ImportElement(input)).Message);
        }
        Assert.Contains("authored DOM children", Assert.Throws<RmlException>(() => destination.ImportElement(source["changed"])).Message);
        Assert.Contains("checked pseudo-class overrides", Assert.Throws<RmlException>(() => destination.ImportElement(source["overridden"])).Message);

        Assert.True(source["radio"].IsSubmitted);
        Assert.True(destination["peer"].IsSubmitted);
        Assert.Equal(1, destination.Root.ChildCount);
    }

    [Fact]
    public void ImportSelectPreservesLiveDuplicateValueSelectionAndRecreatesItsOptions()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("select-source", 400, 300);
        using var second = ui.CreateContext("select-destination", 400, 300);
        using var source = first.LoadDocumentFromMemory("""
            <rml><body><form id="form"><select id="target" name="route">
              <option value="same" selected="">First</option>
              <option value="same"><span class="label">Third &amp; final</span></option>
            </select></form></body></rml>
            """).Show();
        using var destination = second.LoadDocumentFromMemory("<rml><body/></rml>").Show();
        first.Update();

        var select = source["target"];
        Assert.Equal(1, select.AddOption("Unavailable", "disabled", before: 1, selectable: false));
        var third = Assert.IsType<RmlElement>(select.GetOption(2));
        third.SetStyle("display", "inline-block").SetStyle("padding-left", "7px").SetClass("live");
        var labelMarkup = third.InnerRml;
        Assert.Equal(0, select.SelectedOptionIndex);

        select.Focus().SetSelectBoxVisible();
        first.Update();
        first.KeyDown(RmlKey.Down);
        first.KeyUp(RmlKey.Down);
        Assert.Equal(2, select.SelectedOptionIndex);
        Assert.Equal("same", select.Value);
        select.Blur().SetSelectBoxVisible(false);
        Assert.Empty(select.ActivePseudoClasses);
        var sourcePopup = Assert.IsType<RmlElement>(third.Parent);
        Assert.Equal(0f, sourcePopup.ScrollTop);

        var form = destination.ImportElement(source["form"]);
        var copy = Assert.IsType<RmlElement>(form.GetChild(0));
        Assert.True(form.IsDetached);
        Assert.False(copy.IsSelectBoxVisible);
        Assert.Equal(3, copy.OptionCount);
        Assert.Equal(0, copy.ChildCount);
        Assert.Equal(2, copy.SelectedOptionIndex);
        Assert.Equal("same", form.GetFormSubmissionValues()["route"]);
        Assert.True(copy.GetOption(1)!.HasAttribute("disabled"));
        var copiedThird = Assert.IsType<RmlElement>(copy.GetOption(2));
        Assert.True(copiedThird.HasAttribute("selected"));
        Assert.True(copiedThird.HasPseudoClass("checked"));
        Assert.Equal(labelMarkup, copiedThird.InnerRml);
        Assert.True(copiedThird.HasClass("live"));
        Assert.Equal("inline-block", copiedThird.GetLocalStyle("display"));
        Assert.Equal("7px", copiedThird.GetLocalStyle("padding-left"));

        destination.Root.AppendChild(form);
        second.Update();
        Assert.Equal(2, copy.SelectedOptionIndex);
        copy.Focus().SetSelectBoxVisible();
        second.Update();
        second.KeyDown(RmlKey.Up);
        second.KeyUp(RmlKey.Up);
        Assert.Equal(0, copy.SelectedOptionIndex);
        Assert.Equal(2, select.SelectedOptionIndex);
        source.Close();
        Assert.Equal(labelMarkup, copiedThird.InnerRml);
        Assert.Equal("same", copy.Value);
    }

    [Fact]
    public void ImportRejectsLiveSelectStateThatCannotBeRecreated()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("select-reject", 400, 300);
        using var source = context.LoadDocumentFromMemory("""
            <rml><body><select id="select"><option value="a">First</option></select></body></rml>
            """).Show();
        using var destination = context.LoadDocumentFromMemory("<rml><body/></rml>");
        context.Update();
        var select = source["select"];
        var option = Assert.IsType<RmlElement>(select.GetOption(0));

        select.SetSelectBoxVisible();
        Assert.Contains("closed", Assert.Throws<RmlException>(() => destination.ImportElement(select)).Message);
        select.SetSelectBoxVisible(false).Focus();
        Assert.Contains("unfocused", Assert.Throws<RmlException>(() => destination.ImportElement(select)).Message);
        select.Blur();
        Assert.Contains("non-DOM", Assert.Throws<RmlException>(() => destination.ImportElement(option)).Message);

        select.SetValue("unmatched");
        Assert.Equal(0, select.SelectedOptionIndex);
        Assert.Contains("differs", Assert.Throws<RmlException>(() => destination.ImportElement(select)).Message);
        select.SetSelectedOption(0);
        option.SetInnerRml("<input type='checkbox'/>");
        Assert.Contains("plain markup", Assert.Throws<RmlException>(() => destination.ImportElement(select)).Message);
        Assert.Equal(1, select.OptionCount);
        Assert.Equal("a", select.Value);
        Assert.Equal(0, destination.Root.ChildCount);
    }

    [Fact]
    public void ImportRecreatesAnUnfocusedTextareaWithItsLiteralValueAndIndependentEditor()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("textarea-source", 320, 200);
        using var second = ui.CreateContext("textarea-destination", 320, 200);
        using var source = first.LoadDocumentFromMemory("""
            <rml><body><form id="form">
              <textarea id="notes" name="notes" cols="18" rows="4" maxlength="42" wrap="nowrap"
                class="field" placeholder="Write here" style="width: 200px; height: 85px;">Authored</textarea>
            </form></body></rml>
            """).Show();
        using var destination = second.LoadDocumentFromMemory("<rml><body/></rml>").Show();
        first.Update();
        var original = source["notes"];
        Assert.Equal("Authored", original.Value);
        const string literal = "A🦊é\n<&>{value}";
        original.SetValue(literal);

        var form = destination.ImportElement(source["form"]);
        var copy = Assert.IsType<RmlElement>(form.GetChild(0));
        Assert.True(form.IsDetached);
        Assert.Equal(literal, copy.Value);
        Assert.Equal(literal, copy.GetAttribute("value"));
        Assert.Equal("notes", copy.ControlName);
        Assert.Equal("Write here", copy.GetAttribute("placeholder"));
        Assert.True(copy.HasClass("field"));
        Assert.Equal(18, copy.TextAreaColumns);
        Assert.Equal(4, copy.TextAreaRows);
        Assert.Equal(42, copy.TextAreaMaxLength);
        Assert.False(copy.TextAreaWordWrap);
        Assert.Equal(0, copy.ChildCount);
        Assert.Equal(3, copy.GetChildCount(includeNonDom: true));
        Assert.Equal(literal, form.GetFormSubmissionValues()["notes"]);

        destination.Root.AppendChild(form);
        second.Update();
        Assert.Same(destination, copy.OwnerDocument);
        Assert.Equal(200f, copy.Layout.Client.Width);
        Assert.True(copy.TryFocus());
        copy.SetTextSelection(1, 2);
        Assert.Equal(new RmlTextSelection(1, 2, "🦊"), copy.TextSelection);
        copy.SetValue("Destination");
        Assert.Equal("Destination", form.GetFormSubmissionValues()["notes"]);
        Assert.Equal(literal, original.Value);
        Assert.NotEqual("notes", first.FocusElement?.ElementId);
        source.Close();
        Assert.Equal("Destination", copy.Value);
    }

    [Fact]
    public void ImportRejectsFocusedTextareaAndCompositionThatSurvivesBlur()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("textarea-import-state", 320, 200);
        using var source = context.LoadDocumentFromMemory("""
            <rml><body><textarea id="notes" style="width: 100px; height: 30px;">AかなZ</textarea></body></rml>
            """).Show();
        using var destination = context.LoadDocumentFromMemory("<rml><body/></rml>");
        context.Update();
        var original = source["notes"];
        Assert.True(original.TryFocus());
        Assert.Contains("unfocused", Assert.Throws<RmlException>(() => destination.ImportElement(original)).Message);

        original.SetCompositionRange(1, 3).Blur();
        Assert.NotEqual("notes", context.FocusElement?.ElementId);
        Assert.Equal(new RmlTextSelection(0, 0, ""), original.TextSelection);
        Assert.Contains("composition", Assert.Throws<RmlException>(() => destination.ImportElement(original)).Message);
        Assert.Equal("AかなZ", original.Value);
        Assert.Equal(0, destination.Root.ChildCount);

        original.SetCompositionRange(0, 0);
        var authored = original.AppendChild(source.CreateElement("span"), dom: false);
        Assert.Contains("non-DOM", Assert.Throws<RmlException>(() => destination.ImportElement(original)).Message);
        original.RemoveChild(authored).ReleaseDetached();

        var copy = destination.ImportElement(original);
        Assert.Equal(original.Value, copy.Value);
        Assert.True(copy.IsDetached);
        copy.ReleaseDetached();
    }

    [Theory]
    [InlineData("")]
    [InlineData("type='text'")]
    public void ImportRecreatesAnUnfocusedPlainTextInputWithItsLiteralValueAndIndependentEditor(string typeAttribute)
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("text-input-source", 320, 200);
        using var second = ui.CreateContext("text-input-destination", 320, 200);
        using var source = first.LoadDocumentFromMemory($"""
            <rml><body><form id="form">
              <input id="field" {typeAttribute} name="query" value="Authored" maxlength="24" size="16"
                class="field" placeholder="Type here" style="width: 200px;"/>
            </form></body></rml>
            """).Show();
        using var destination = second.LoadDocumentFromMemory("<rml><body/></rml>").Show();
        first.Update();
        var original = source["field"];
        Assert.Equal("Authored", original.Value);
        const string literal = "A🦊é<&>{value}";
        original.SetValue(literal);

        var form = destination.ImportElement(source["form"]);
        var copy = Assert.IsType<RmlElement>(form.GetChild(0));
        Assert.True(form.IsDetached);
        Assert.Equal(literal, copy.Value);
        Assert.Equal(literal, copy.GetAttribute("value"));
        Assert.Equal("query", copy.ControlName);
        Assert.Equal("Type here", copy.GetAttribute("placeholder"));
        Assert.Equal("24", copy.GetAttribute("maxlength"));
        Assert.Equal("16", copy.GetAttribute("size"));
        Assert.Equal(typeAttribute.Length != 0, copy.HasAttribute("type"));
        Assert.True(copy.HasClass("field"));
        Assert.Equal("200px", copy.GetLocalStyle("width"));
        Assert.Equal(0, copy.ChildCount);
        Assert.Equal(3, copy.GetChildCount(includeNonDom: true));
        Assert.Equal(literal, form.GetFormSubmissionValues()["query"]);

        destination.Root.AppendChild(form);
        second.Update();
        Assert.Same(destination, copy.OwnerDocument);
        Assert.True(copy.TryFocus());
        copy.SetTextSelection(1, 2);
        Assert.Equal(new RmlTextSelection(1, 2, "🦊"), copy.TextSelection);
        second.TextInput("新");
        Assert.Equal("A新é<&>{value}", form.GetFormSubmissionValues()["query"]);
        Assert.Equal(literal, original.Value);
        source.Close();
        Assert.Equal("A新é<&>{value}", copy.Value);
    }

    [Fact]
    public void ImportRejectsPlainTextInputWithFocusCompositionNonDefaultCaretOrExtraChildren()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("text-input-import-state", 320, 200);
        using var source = context.LoadDocumentFromMemory("""
            <rml><body>
              <input id="field" type="text" value="AかなZ"/>
              <input id="caret" type="text" value="AかなZ"/>
              <input id="children" type="text" value="AかなZ"/>
            </body></rml>
            """).Show();
        using var destination = context.LoadDocumentFromMemory("<rml><body/></rml>");
        context.Update();

        var original = source["field"];
        Assert.True(original.TryFocus());
        Assert.Contains("unfocused", Assert.Throws<RmlException>(() => destination.ImportElement(original)).Message);
        original.SetCompositionRange(1, 3).Blur();
        Assert.NotEqual("field", context.FocusElement?.ElementId);
        Assert.Equal(new RmlTextSelection(0, 0, ""), original.TextSelection);
        Assert.Contains("composition", Assert.Throws<RmlException>(() => destination.ImportElement(original)).Message);

        var caret = source["caret"];
        Assert.True(caret.TryFocus());
        caret.SetTextSelection(2, 2).Blur();
        Assert.Contains("caret", Assert.Throws<RmlException>(() => destination.ImportElement(caret)).Message);

        var parent = source["children"];
        var extra = parent.AppendChild(source.CreateElement("span"), dom: false);
        Assert.Contains("editor children", Assert.Throws<RmlException>(() => destination.ImportElement(parent)).Message);
        parent.RemoveChild(extra).ReleaseDetached();

        original.SetCompositionRange(0, 0);
        var copy = destination.ImportElement(original);
        Assert.Equal("AかなZ", original.Value);
        Assert.Equal(original.Value, copy.Value);
        Assert.True(copy.IsDetached);
        copy.ReleaseDetached();
        Assert.Equal(0, destination.Root.ChildCount);
    }

    [Fact]
    public void ImportRejectsCompoundWidgetsAndTheirGeneratedDomBeforeInstancingAnyCopy()
    {
        using var ui = RmlUi.Create();
        var factoryCalls = 0;
        ui.RegisterElementInstancer("import-wrapper", _ =>
        {
            factoryCalls++;
            return new Behavior();
        });
        using var context = ui.CreateContext("import-controls", 100, 100);
        using var source = context.LoadDocumentFromMemory("""
            <rml><body>
              <import-wrapper id="tab-wrapper"><tabset id="tabs"/></import-wrapper>
              <import-wrapper id="input-wrapper"><input id="button" type="submit" value="Launch"/></import-wrapper>
              <input id="password" type="password"/>
            </body></rml>
            """);
        using var destination = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var tabs = source["tabs"].SetTab(0, "Flight").SetTabPanel(0, "Panel");
        var generatedContainer = Assert.IsType<RmlElement>(tabs.GetChild(0));
        Assert.Equal("tabs", generatedContainer.TagName);
        var button = source["button"];
        var generatedLabel = Assert.IsType<RmlElement>(button.GetChild(0));
        Assert.Equal("Launch", generatedLabel.TextContent);
        generatedLabel.SetTextNodeText("Custom label");

        Assert.Contains("tabset", Assert.Throws<RmlException>(() => destination.ImportElement(source["tab-wrapper"])).Message);
        Assert.Contains("tabset", Assert.Throws<RmlException>(() => destination.ImportElement(generatedContainer)).Message);
        Assert.Contains("default label", Assert.Throws<RmlException>(() => destination.ImportElement(source["input-wrapper"])).Message);
        Assert.Contains("with its label", Assert.Throws<RmlException>(() => destination.ImportElement(generatedLabel)).Message);
        Assert.Contains("input", Assert.Throws<RmlException>(() => destination.ImportElement(source["password"])).Message);
        Assert.Equal(2, factoryCalls);
        Assert.Equal("Flight", generatedContainer.TextContent);
        Assert.Equal("Custom label", button.TextContent);
        Assert.Equal(0, destination.Root.ChildCount);
    }

    [Fact]
    public void ImportPreservesOrdinaryWildcardAliasesAndRejectsNativeSpecializedAliases()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("import-aliases", 100, 100);
        using var source = context.LoadDocumentFromMemory("<rml><body/></rml>");
        using var destination = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var ordinaryInput = source.Root.InstanceElement("*", "input").SetAttribute("type", "submit")
            .SetAttribute("value", "Ordinary");
        var nativeImage = source.Root.InstanceElement("img", "avatar");
        var copy = destination.ImportElement(ordinaryInput);
        Assert.Equal("input", copy.TagName);
        Assert.Equal("Ordinary", copy.GetAttribute("value"));
        Assert.Equal(0, copy.ChildCount);
        Assert.Throws<RmlException>(() => destination.ImportElement(nativeImage));
        copy.ReleaseDetached();
    }

    [Fact]
    public void ImportChecksAncestorEdgesAboveNestedDocuments()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("import-nested-document", 100, 100);
        using var source = context.LoadDocumentFromMemory("<rml><body/></rml>");
        using var destination = context.LoadDocumentFromMemory("<rml><body/></rml>");

        var ordinary = source.Root.Append("div").Append("body").Append("span").SetText("Ordinary");
        var nonDom = source.Root.AppendChild(source.CreateElement("div"), dom: false);
        var hidden = nonDom.Append("body").Append("span").SetText("Hidden");
        var tabset = source.Root.Append("tabset");
        var underControl = tabset.Append("body").Append("span").SetText("Control");

        var imported = destination.ImportElement(ordinary);
        Assert.Equal("Ordinary", imported.TextContent);
        Assert.Contains("non-DOM", Assert.Throws<RmlException>(() => destination.ImportElement(hidden)).Message);
        Assert.Contains("tabset", Assert.Throws<RmlException>(() => destination.ImportElement(underControl)).Message);
        imported.ReleaseDetached();
    }

    [Fact]
    public void ImportRejectsDocumentRootsInlineHandlersAndDirectNonDomSources()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("import-boundaries", 100, 100);
        using var source = context.LoadDocumentFromMemory("<rml><body><span id='scripted' onclick='custom()'/></body></rml>");
        using var destination = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var nonDom = source.Root.AppendChild(source.CreateElement("span"), dom: false);
        Assert.Throws<RmlException>(() => destination.ImportElement(source.Root));
        Assert.Throws<RmlException>(() => destination.ImportElement(source["scripted"]));
        Assert.Throws<RmlException>(() => destination.ImportElement(nonDom));
        Assert.Equal(0, destination.Root.ChildCount);
    }
}
