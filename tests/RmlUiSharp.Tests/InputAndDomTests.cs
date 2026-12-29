namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class InputAndDomTests
{
    [Fact]
    public void KeyValuesCoverPinnedRmlUiIdentifiers()
    {
        var values = Enum.GetValues<RmlKey>().Select(value => (int)value).ToArray();
        Assert.Equal(Enumerable.Range(0, 178).Append(250), values);
        Assert.Equal(38, (int)RmlKey.Oem1);
        Assert.Equal(50, (int)RmlKey.Oem102);
        Assert.Equal(68, (int)RmlKey.OemNecEqual);
        Assert.Equal(81, (int)RmlKey.Escape);
        Assert.Equal(101, (int)RmlKey.LeftWindows);
        Assert.Equal(130, (int)RmlKey.F24);
        Assert.Equal(144, (int)RmlKey.BrowserBack);
        Assert.Equal(174, (int)RmlKey.OemClear);
        Assert.Equal(175, (int)RmlKey.LeftMeta);
        Assert.Equal(250, (int)RmlKey.LastCustomKey);
    }

    [Fact]
    public void ContextRejectsInvalidSizesScalesUpdatesAndTouchCoordinates()
    {
        using var ui = RmlUi.Create();
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.CreateContext("invalid", 0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.CreateContext("invalid", 10, -1));
        using var context = ui.CreateContext("input-validation", 120, 80);
        Assert.Throws<ArgumentOutOfRangeException>(() => context.Resize(0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.Resize(10, -1));
        foreach (var ratio in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            Assert.Throws<ArgumentOutOfRangeException>(() => context.SetScale(ratio));
        foreach (var delay in new[] { -1d, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            Assert.Throws<ArgumentOutOfRangeException>(() => context.RequestNextUpdate(delay));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.TouchStart([new(1, float.PositiveInfinity, 0)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.TouchMove([new(1, 0, float.NaN)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.TouchEnd([new(1, 0, float.NegativeInfinity)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.TouchCancel([new(1, float.NaN, 0)]));
        Assert.Throws<InvalidOperationException>(() => context.Render());
        Assert.Same(context, context.Resize(180, 90).SetScale(2).RequestNextUpdate(0).EnableMouseCursor().SetTheme("高コントラスト"));
        Assert.Equal((180, 90), context.Dimensions);
        Assert.Equal(2, context.Scale);
        Assert.Equal(0, context.NextUpdateDelay);
        Assert.True(context.IsThemeActive("高コントラスト"));
        context.SetTheme("高コントラスト", false).EnableMouseCursor(false);
        Assert.False(context.IsThemeActive("高コントラスト"));
        context.Dispose();
        Assert.True(context.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => context.KeyDown(RmlKey.Enter));
        Assert.Throws<ObjectDisposedException>(() => context.TouchStart([]));
        Assert.Throws<ObjectDisposedException>(() => context.RequestNextUpdate(0));
    }

    [Fact]
    public void TextInputsStylePlaceholdersWithoutChangingTheControlValue()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("placeholders", 300, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
                input:placeholder-shown, textarea:placeholder-shown { opacity: 0.5; }
            </style></head><body>
                <input id="field" type="text" placeholder="Find"/>
                <textarea id="notes" placeholder="Write"></textarea>
            </body></rml>
            """).Show();

        foreach (var field in new[] { document["field"], document["notes"] })
        {
            AssertField(field, "", true);
            field.SetValue("content");
            AssertField(field, "content", false);
            field.SetValue("");
            AssertField(field, "", true);
            field.RemoveAttribute("placeholder");
            AssertField(field, "", false);
            field.SetAttribute("placeholder", "New hint");
            AssertField(field, "", true);
        }

        void AssertField(RmlElement field, string value, bool showing)
        {
            context.Update();
            Assert.Equal(value, field.Value);
            Assert.Equal(showing, field.HasPseudoClass("placeholder-shown"));
            Assert.Equal(showing, field.Matches(":placeholder-shown"));
            Assert.Equal(showing ? 0.5f : 1f, field.GetComputedStyle().Opacity);
        }
    }

    [Fact]
    public void KeyboardPointerAndTouchReachFocusedElementsAndEventsCanBeUnsubscribed()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("inputs", 200, 120);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><input id="field" type="text" style="display:block;width:100px;height:30px" />
            <div id="hit" style="display:block;width:100px;height:40px"></div></body></rml>
            """).Show();
        var field = document["field"];
        var hit = document["hit"];
        var keys = new List<RmlEvent>();
        var clicks = new List<RmlEvent>();
        int persistentClicks = 0;
        using var keySubscription = field.Subscribe("keydown", keys.Add);
        var clickSubscription = hit.Subscribe("click", clicks.Add);
        Assert.Same(hit, hit.On("click", _ => persistentClicks++));
        context.Update();
        field.Focus();
        context.KeyDown(RmlKey.A, RmlModifiers.Shift);
        context.KeyUp(RmlKey.A, RmlModifiers.Shift);
        context.TextInput("hé界🦊");
        Assert.Equal("hé界🦊", field.Value);
        Assert.Equal("keydown", Assert.Single(keys).Type);
        Assert.Throws<ArgumentException>(() => context.TextInput("x\0y"));
        field.Blur();
        context.MouseMove(10, 45, RmlModifiers.Control);
        context.MouseDown(RmlMouseButton.Left, RmlModifiers.Control);
        context.MouseUp(RmlMouseButton.Left, RmlModifiers.Control);
        Assert.Equal("hit", Assert.Single(clicks).TargetId);
        context.MouseWheel(1, -1, RmlModifiers.Shift);
        context.MouseLeave();
        context.TouchStart([new(9, 10, 45)]);
        context.TouchMove([new(9, 11, 45)]);
        context.TouchEnd([new(9, 11, 45)]);
        context.TouchStart([new(10, 10, 45)]);
        context.TouchCancel([new(10, 10, 45)]);
        clickSubscription.Dispose();
        int count = clicks.Count;
        hit.Click();
        Assert.Equal(count, clicks.Count);
        Assert.True(persistentClicks > count);
    }

    [Fact]
    public void EscapedSelectorsMatchLiteralPunctuationInRulesAndDomQueries()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("selector-escapes", 200, 120);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              .badge\,primary, #other { width:37px; }
            </style></head><body>
              <div id="card#1" class="badge,primary hover:state dot.value w-[37px]" data-label="a]b"/>
              <div id="other"/>
              <div id="decoy" class="badge dot value"/>
            </body></rml>
            """).Show();
        context.Update();

        var card = Assert.IsType<RmlElement>(document.Query(@"#card\#1"));
        Assert.Equal("card#1", card.ElementId);
        Assert.True(card.Matches(@".hover\:state"));
        Assert.True(card.Matches(@"[class~=w-\[37px\]]"));
        Assert.Equal("card#1", document.Query(@"[data-label='a\]b']")?.ElementId);
        Assert.Equal(["card#1"], document.QueryAll(@".dot\.value").Select(element => element.ElementId));
        Assert.Equal(["card#1", "other"], document.QueryAll(@".badge\,primary, #other").Select(element => element.ElementId));

        var width = Assert.IsType<RmlStyleProperty>(card.GetLocalStyleProperty(RmlPropertyId.Width));
        Assert.Equal(new RmlNumericValue(37, RmlUnit.Px), width.NumericValue);
        Assert.Equal(".badge,primary", width.Source?.RuleName);
        Assert.Equal("#other", document["other"].GetLocalStyleProperty(RmlPropertyId.Width)?.Source?.RuleName);
        Assert.Null(document["decoy"].GetLocalStyleProperty(RmlPropertyId.Width));
    }

    [Fact]
    public void ElementsSupportUnicodeMutationQueriesNavigationAndStyleRemoval()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("dom", 200, 120);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="container" class="group"><div id="first" class="item"></div><div id="second" class="item"></div></div></body></rml>
            """).Show();
        var container = document["container"];
        var first = document["first"];
        var second = document["second"];
        Assert.Equal(2, container.ChildCount);
        Assert.Equal("first", container.Query(".item")?.ElementId);
        Assert.Equal(2, container.QueryAll(".item").Count);
        Assert.Null(container.GetById("absent"));
        Assert.True(first.Matches(".item"));
        Assert.Equal("container", second.Closest(".group")?.ElementId);
        Assert.Null(first.PreviousSibling);
        Assert.Null(second.NextSibling);
        Assert.Equal("second", first.NextSibling?.ElementId);
        Assert.Equal("first", second.PreviousSibling?.ElementId);
        Assert.Equal("container", first.Parent?.ElementId);
        Assert.Null(container.GetChild(-1));
        Assert.Null(container.GetChild(2));
        Assert.Same(first, first.SetAttribute("data-label", "こんにちは🦊").SetClass("active").SetPseudoClass("checked"));
        Assert.Equal("こんにちは🦊", first.GetAttribute("data-label"));
        Assert.True(first.HasAttribute("data-label"));
        Assert.True(first.HasClass("active"));
        Assert.True(first.HasPseudoClass("checked"));
        first.RemoveAttribute("data-label").SetClass("active", false).SetPseudoClass("checked", false);
        Assert.False(first.HasAttribute("data-label"));
        Assert.False(first.HasClass("active"));
        Assert.False(first.HasPseudoClass("checked"));
        first.SetStyle("width", "42px");
        Assert.Equal("42px", first.GetStyle("width"));
        first.RemoveStyle("width");
        Assert.NotEqual("42px", first.GetStyle("width"));
        Assert.Throws<ArgumentException>(() => first.SetAttribute("data-x", "bad\0value"));
        Assert.Throws<ArgumentException>(() => first.SetStyle("", "1px"));
        Assert.Throws<ArgumentOutOfRangeException>(() => first.SetScroll(0, float.PositiveInfinity));
        first.SetText("<b>海 🦊</b>");
        Assert.Null(first.Query("b"));
        Assert.Contains("海 🦊", first.InnerRml);
        first.SetInnerRml("<span id='child'>星</span>");
        var child = Assert.IsType<RmlElement>(first.GetById("child"));
        Assert.Equal("span", child.TagName);
        first.SetInnerRml("<i>replacement</i>");
        Assert.Throws<RmlException>(() => child.Focus());
    }

    [Fact]
    public void ScrollOffsetsTrackLayoutAndClampToContent()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scroll", 160, 120);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="viewport" style="display:block;width:40px;height:30px;overflow:scroll">
            <div style="display:block;width:100px;height:90px"></div></div></body></rml>
            """).Show();
        context.Update();
        var viewport = document["viewport"];
        Assert.Same(viewport, viewport.SetScroll(15, 20));
        Assert.Equal((15f, 20f), viewport.ScrollOffset);
        viewport.SetScroll(-1, -1);
        Assert.Equal((0f, 0f), viewport.ScrollOffset);
        viewport.SetScroll(10_000, 10_000);
        var clamped = viewport.ScrollOffset;
        Assert.True(clamped.Left > 0 && clamped.Left < 10_000);
        Assert.True(clamped.Top > 0 && clamped.Top < 10_000);
    }
}
