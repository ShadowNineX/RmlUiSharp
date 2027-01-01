using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ComputedStyleTests
{
    [Fact]
    public void RemovingLocalStylesRestoresInheritedValuesAndNonInheritedDefaults()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-copy", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="parent" style="color: #2468ac; background-color: #f00; image-color: #0f0">
              <div id="child" style="color: #c08040; background-color: #80c040; image-color: #4080c0"/>
            </div></body></rml>
            """).Show();
        context.Update();

        var child = document["child"];
        var authored = child.GetComputedStyle();
        Assert.Equal(new RmlColor(192, 128, 64), authored.Color);
        Assert.Equal(new RmlColor(128, 192, 64), authored.BackgroundColor);
        Assert.Equal(new RmlColor(64, 128, 192), authored.GetColor("image-color"));

        child.RemoveStyle("color").RemoveStyle("background-color").RemoveStyle("image-color");
        context.Update();

        var restored = child.GetComputedStyle();
        Assert.Equal(new RmlColor(36, 104, 172), restored.Color);
        Assert.Equal(new RmlColor(0, 0, 0, 0), restored.BackgroundColor);
        Assert.Equal(new RmlColor(255, 255, 255), restored.GetColor("image-color"));

        document["parent"].SetStyle("color", "#e08624");
        context.Update();
        Assert.Equal(new RmlColor(224, 134, 36), child.GetComputedStyle().Color);
        Assert.Equal(new RmlColor(36, 104, 172), restored.Color);
    }

    [Fact]
    public void NativeSnapshotResolvesInheritedAndRelativeValuesButPreservesPercentages()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed", 200, 200).SetScale(2);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>body{margin:0;font-size:10px;font-family:Demo;color:red;}
            #parent{display:block;width:120px;} #child{display:flex;position:relative;width:50%;height:auto;
              margin-left:2dp;padding-top:1em;font-size:2em;line-height:1.5;opacity:0.5;background-color:blue;
              flex-direction:column;justify-content:center;row-gap:3px;letter-spacing:1dp;transform:translate(1px,2px);filter:opacity(0.5);}
            </style></head><body><div id="parent"><div id="child"></div></div></body></rml>
            """).Show();
        context.Update();
        var element = doc["child"];
        var style = element.GetComputedStyle();
        Assert.Equal(RmlDisplay.Flex, style.Display);
        Assert.Equal(RmlPosition.Relative, style.Position);
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Percentage, 50), style.Width);
        Assert.Equal(60, style.Width.Resolve(120));
        Assert.Equal(9, style.Width.Resolve(-1, 9));
        Assert.Equal(RmlComputedLengthUnit.Auto, style.Height.Unit);
        Assert.Equal(15, style.Height.Resolve(120, 15));
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Pixels, 4), style.GetLength("margin-left"));
        Assert.Equal(4, style.GetLength("margin-left").Resolve(120));
        Assert.Equal(20, style.FontSize);
        Assert.Equal(30, style.LineHeight);
        Assert.Equal(20, style.GetNumber("padding-top"));
        Assert.Equal(2, style.GetNumber("letter-spacing"));
        Assert.Equal(3, style.GetNumber("row-gap"));
        Assert.Equal(0.5f, style.Opacity);
        Assert.Equal(new RmlColor(255, 0, 0), style.Color);
        Assert.Equal(new RmlColor(0, 0, 255), style.BackgroundColor);
        Assert.Equal("demo", style.GetString("font-family"));
        Assert.Equal("column", style["flex-direction"].Text);
        Assert.Equal("center", style["justify-content"].Text);
        Assert.True(style.HasFilter);
        Assert.True(style.HasLocalTransform);
        Assert.False(style.HasBackdropFilter);
        Assert.False(style.HasDecorator);
        Assert.False(style.HasFontEffect);
        Assert.False(style.HasLocalPerspective);
        Assert.False(style.HasMaskImage);
        Assert.False(style.HasBoxShadow);
        Assert.Null(style["font-size"].Source);
        Assert.Equal(new RmlNumericValue(2, RmlUnit.Em), element.GetStyleProperty("font-size")!.NumericValue);
        element.SetStyle("font-size", "16px").SetStyle("width", "24px");
        context.Update();
        var updated = element.GetComputedStyle();
        Assert.Equal(16, updated.FontSize);
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Pixels, 24), updated.Width);
        Assert.Equal(20, style.FontSize);
        Assert.Equal(RmlComputedLengthUnit.Percentage, style.Width.Unit);
    }

    [Theory]
    [InlineData("150%", 15, 1.5f, RmlUnit.Number)]
    [InlineData("1.5em", 30, 30f, RmlUnit.Px)]
    public void ComputedLineHeightRetainsTheNativeInheritanceUnit(string declaration, float inheritedHeight,
        float inheritanceValue, RmlUnit inheritanceUnit)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-line-height", 200, 200);
        using var document = context.LoadDocumentFromMemory($$"""
            <rml><head><style>
            body { font-size: 20px; }
            #number { line-height: 1.5; }
            #relative { line-height: {{declaration}}; }
            span { font-size: 10px; }
            </style></head><body>
            <div id="number"><span id="number-child">a</span></div>
            <div id="relative"><span id="relative-child">b</span></div>
            </body></rml>
            """).Show();
        context.Update();

        var number = document["number"].GetComputedStyle();
        var relative = document["relative"].GetComputedStyle();
        var numberChild = document["number-child"].GetComputedStyle();
        var relativeChild = document["relative-child"].GetComputedStyle();
        document.Dispose();

        Assert.Equal(30, number.LineHeight);
        Assert.Equal(30, relative.LineHeight);
        Assert.Equal(15, numberChild.LineHeight);
        Assert.Equal(inheritedHeight, relativeChild.LineHeight);
        Assert.Equal(new RmlNumericValue(1.5f, RmlUnit.Number), number.LineHeightInheritance);
        Assert.Equal(number.LineHeightInheritance, numberChild.LineHeightInheritance);
        Assert.Equal(new RmlNumericValue(inheritanceValue, inheritanceUnit), relative.LineHeightInheritance);
        Assert.Equal(relative.LineHeightInheritance, relativeChild.LineHeightInheritance);
    }

    [Fact]
    public void InheritedVariableUpdatesRecomputeFontMetricsBeforeRelativeDependents()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("variable-font", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            #parent {display:block;font-size:10px;}
            #child {display:block;font-size:var(--text-size);line-height:var(--leading);padding-top:1em;vertical-align:50%;}
            #descendant {display:block;font-size:50%;}
            </style></head><body>
              <div id="parent" style="--base-size:2em;--text-size:var(--base-size);--leading:1.5">
                <div id="child"><div id="descendant"/></div>
              </div>
            </body></rml>
            """).Show();
        var parent = document["parent"];
        var child = document["child"];
        var descendant = document["descendant"];

        void CheckMetrics(float fontSize, float lineHeight, float inheritedLineHeight)
        {
            context.Update();
            var style = child.GetComputedStyle();
            Assert.Equal(fontSize, style.FontSize);
            Assert.Equal(lineHeight, style.LineHeight);
            Assert.Equal(fontSize, style.GetNumber("padding-top"));
            Assert.Equal(lineHeight / 2, style.GetNumber("vertical-align"));
            var inheritedStyle = descendant.GetComputedStyle();
            Assert.Equal(fontSize / 2, inheritedStyle.FontSize);
            Assert.Equal(inheritedLineHeight, inheritedStyle.LineHeight);
        }

        CheckMetrics(20, 30, 15);
        parent.SetStyle("--leading", "2");
        CheckMetrics(20, 40, 20);

        using var declarations = ui.CreatePropertyDictionary();
        Assert.True(declarations.TryParseDeclaration("--base-size", "3em"));
        Assert.True(declarations.TryParseDeclaration("--leading", "1.5em"));
        parent.SetStyles(declarations);
        CheckMetrics(30, 45, 45);

        parent.RemoveStyle("--base-size");
        CheckMetrics(10, 15, 15);
        parent.SetStyle("--base-size", "2em");
        CheckMetrics(20, 30, 30);
    }

    [Fact]
    public void RemovingAndRestoringAnInheritedFontShorthandUpdatesRelativeLengths()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("variable-font-shorthand", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            #parent {display:block;font-size:10px;font-weight:normal;}
            #child {display:block;font:var(--spec);padding-top:1em;}
            </style></head><body>
              <div id="parent" style="--spec:italic bold 2em demo"><div id="child"></div></div>
            </body></rml>
            """).Show();
        var parent = document["parent"];
        var child = document["child"];

        void CheckMetrics(float fontSize, float fontWeight)
        {
            context.Update();
            var style = child.GetComputedStyle();
            Assert.Equal(fontSize, style.FontSize);
            Assert.Equal(fontSize, style.GetNumber("padding-top"));
            Assert.Equal(fontWeight, style.GetNumber("font-weight"));
        }

        CheckMetrics(20, 700);
        parent.RemoveStyle("--spec");
        CheckMetrics(10, 400);

        using var declarations = ui.CreatePropertyDictionary();
        Assert.True(declarations.TryParseDeclaration("--spec", "normal bold 3em restored"));
        parent.SetStyles(declarations);
        CheckMetrics(30, 700);
    }

    [Fact]
    public void ComputedSnapshotAccessorsRejectIncompatibleKindsAndUnknownNames()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed", 100, 100);
        using var doc = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        context.Update();
        var values = doc["box"].GetComputedStyle();
        Assert.Throws<InvalidOperationException>(() => values.GetLength("color"));
        Assert.Throws<InvalidOperationException>(() => values.GetNumber("display"));
        Assert.Throws<InvalidOperationException>(() => values.GetColor("width"));
        Assert.Throws<InvalidOperationException>(() => values.GetKeyword<RmlDisplay>("width"));
        Assert.Throws<InvalidOperationException>(() => values.GetString("font-size"));
        Assert.Throws<KeyNotFoundException>(() => values["not-a-property"]);
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlComputedLength((RmlComputedLengthUnit)99, 0).Resolve(100));
    }

    [Fact]
    public void ComputedAnimationsAndTransitionsAreOwnedSnapshotsOfNativeDeclarations()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-motion", 100, 100);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
                @keyframes fade { from { opacity: 0.1; } to { opacity: 1; } }
                @keyframes pulse { from { top: 3px; } to { top: 4px; } }
                #box {
                    --schedule: fade 2s -0.5s infinite alternate paused quadratic-in-out, pulse 1s 2;
                    animation: var(--schedule);
                    transition: opacity 0.4s 0.1s 0.25 sine-in, margin 2s;
                    transform: translate(20%, 2dp) rotate(90deg) scale(2);
                }
                #all { transition: all 0.25s linear-out; }
            </style></head><body><div id="box"></div><div id="all"></div><div id="plain"></div></body></rml>
            """).Show();
        context.Update();
        var plain = doc["plain"].GetComputedStyle();
        Assert.Empty(plain.Animations);
        Assert.Equal(RmlComputedTransitionMode.None, plain.Transitions.Mode);
        Assert.Empty(plain.Transitions.Entries);
        Assert.Empty(plain.Transform);

        var all = doc["all"].GetComputedStyle().Transitions;
        Assert.Equal(RmlComputedTransitionMode.All, all.Mode);
        Assert.Equal(new RmlComputedTransition(RmlPropertyId.Invalid, .25f, 0, new("linear-out", new RmlTween()), 0), Assert.Single(all.Entries));

        var box = doc["box"];
        var before = box.GetComputedStyle();
        box.SetStyle("animation", "none").SetStyle("transition", "none").SetStyle("transform", "none");
        context.Update();
        var after = box.GetComputedStyle();
        Assert.Empty(after.Animations);
        Assert.Equal(RmlComputedTransitionMode.None, after.Transitions.Mode);
        Assert.Empty(after.Transitions.Entries);
        Assert.Empty(after.Transform);
        Assert.Equal(RmlUnit.Transform, box.GetStyleProperty("transform")!.Unit);
        Assert.Null(box.GetStyleProperty("transform")!.Value);
        doc.Dispose();
        Assert.Throws<ObjectDisposedException>(() => box.GetComputedStyle());

        Assert.Equal(new RmlComputedAnimation("fade", 2, -.5f,
            new("quadratic-in-out", new RmlTween(RmlTweenCurve.Quadratic, RmlTweenDirection.InOut)), -1, true, true), before.Animations[0]);
        Assert.Equal(new RmlComputedAnimation("pulse", 1, 0, new("linear-out", new RmlTween()), 2, false, false), before.Animations[1]);
        Assert.Equal(2, before.Animations.Count);
        Assert.Equal(RmlComputedTransitionMode.ListedProperties, before.Transitions.Mode);
        Assert.Equal(new RmlComputedTransition(RmlPropertyId.Opacity, .4f, .1f,
            new("sine-in", new RmlTween(RmlTweenCurve.Sine, RmlTweenDirection.In)), .25f), before.Transitions.Entries[0]);
        Assert.Equal([RmlPropertyId.MarginTop, RmlPropertyId.MarginRight, RmlPropertyId.MarginBottom, RmlPropertyId.MarginLeft],
            before.Transitions.Entries.Skip(1).Select(entry => entry.PropertyId));
        Assert.All(before.Transitions.Entries.Skip(1), entry => Assert.Equal(2, entry.DurationSeconds));
        Assert.Equal([RmlTransformPrimitiveKind.Translate2D, RmlTransformPrimitiveKind.Rotate2D, RmlTransformPrimitiveKind.Scale2D],
            before.Transform.Select(operation => operation.Kind));
        Assert.Equal([new RmlNumericValue(20, RmlUnit.Percent), new RmlNumericValue(2, RmlUnit.Dp)], before.Transform[0].Operands);
        Assert.Equal(new RmlNumericValue(MathF.PI / 2, RmlUnit.Rad), Assert.Single(before.Transform[1].Operands));
        Assert.Equal([new RmlNumericValue(2, RmlUnit.Number), new RmlNumericValue(2, RmlUnit.Number)], before.Transform[2].Operands);
    }

    [Fact]
    public void ConstructedTransitionsUseNormalStyleApplicationAndNativeFormatting()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("constructed-transitions", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'></div></body></rml>").Show();
        var box = document["box"];
        var mixed = new RmlTween(RmlTweenCurve.Quadratic, RmlTweenCurve.Sine);
        var entries = new[]
        {
            new RmlTransition(RmlPropertyId.Opacity, .5f, -.25f, mixed, .5f),
            new RmlTransition(RmlPropertyId.Width, 2, .5f, new RmlTween()),
        };
        using var property = ui.CreateTransitionProperty(RmlComputedTransitionMode.ListedProperties, entries);
        entries[0] = default;

        Assert.Equal(RmlPropertyId.Transition, property.Id);
        Assert.Equal(RmlUnit.Transition, property.Value.Unit);
        Assert.Equal(("opacity quadratic-in-sine-out 0.5s 0.5, width linear-out 2s 0.5s", true),
            property.GetDefinitionValue());
        box.SetStyle(property);
        property.Dispose();

        var copied = Assert.IsType<RmlComputedTransitionList>(box.GetLocalStyleProperty("transition")?.Value);
        Assert.Equal(RmlComputedTransitionMode.ListedProperties, copied.Mode);
        Assert.Equal(new RmlComputedTransition(RmlPropertyId.Opacity, .5f, -.25f,
            new("quadratic-in-sine-out", mixed), .5f), copied.Entries[0]);
        Assert.Equal(new RmlComputedTransition(RmlPropertyId.Width, 2, .5f,
            new("linear-out", new RmlTween()), 0), copied.Entries[1]);
        Assert.Throws<ObjectDisposedException>(() => box.SetStyle(property));

        using var all = ui.CreateTransitionProperty(RmlComputedTransitionMode.All,
            [new(RmlPropertyId.Invalid, 1, 0, new RmlTween())]);
        box.SetStyle(all);
        var allSnapshot = Assert.IsType<RmlComputedTransitionList>(box.GetLocalStyleProperty("transition")?.Value);
        Assert.Equal(RmlComputedTransitionMode.All, allSnapshot.Mode);
        Assert.Equal(RmlPropertyId.Invalid, Assert.Single(allSnapshot.Entries).PropertyId);

        using var none = ui.CreateTransitionProperty(RmlComputedTransitionMode.None, []);
        box.SetStyle(none);
        var noneSnapshot = Assert.IsType<RmlComputedTransitionList>(box.GetLocalStyleProperty("transition")?.Value);
        Assert.Equal(RmlComputedTransitionMode.None, noneSnapshot.Mode);
        Assert.Empty(noneSnapshot.Entries);
        Assert.Equal(("none", true), none.GetDefinitionValue());
    }

    [Fact]
    public void TransitionContentComparisonUsesCopiedModeAndOrderedEntries()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("compare-transitions", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'></div></body></rml>").Show();
        var box = document["box"];
        box.SetStyle("transition", "opacity 0.4s -0.1s 0.25 sine-in, width 2s");
        context.Update();

        var local = Assert.IsType<RmlComputedTransitionList>(box.GetLocalStyleProperty("transition")?.Value);
        var computed = box.GetComputedStyle().Transitions;
        var opacity = new RmlTransition(RmlPropertyId.Opacity, .4f, -.1f, new(RmlTweenCurve.Sine, RmlTweenDirection.In), .25f);
        var width = new RmlTransition(RmlPropertyId.Width, 2, 0, new RmlTween());
        var identical = Snapshot(opacity, width);
        var reordered = Snapshot(width, opacity);
        var shorter = Snapshot(opacity);
        var otherProperty = Snapshot(opacity with { PropertyId = RmlPropertyId.Height }, width);
        var otherDuration = Snapshot(opacity with { DurationSeconds = 1 }, width);
        var otherDelay = Snapshot(opacity with { DelaySeconds = 0 }, width);
        var otherTween = Snapshot(opacity with { Tween = new RmlTween() }, width);
        var otherReversal = Snapshot(opacity with { ReverseAdjustmentFactor = 0 }, width);
        box.SetStyle("transition", "none");
        context.Update();
        var none = box.GetComputedStyle().Transitions;
        document.Dispose();
        context.Dispose();
        ui.Dispose();

        Assert.True(local.ContentEquals(computed));
        Assert.True(local.ContentEquals(identical));
        Assert.False(local.Equals(identical));
        Assert.False(local.ContentEquals(null));
        foreach (var other in new[] { reordered, shorter, otherProperty, otherDuration, otherDelay, otherTween, otherReversal, none })
            Assert.False(local.ContentEquals(other));

        RmlComputedTransitionList Snapshot(params RmlTransition[] entries)
        {
            using var property = ui.CreateTransitionProperty(RmlComputedTransitionMode.ListedProperties, entries);
            return Assert.IsType<RmlComputedTransitionList>(property.Value.Value);
        }
    }

    [Fact]
    public void TransitionConstructionRejectsInvalidNativeInputs()
    {
        using var ui = RmlUi.Create();
        var valid = new RmlTransition(RmlPropertyId.Opacity, 1, 0, new RmlTween());
        var callbackInvoked = false;
        var callback = new RmlTween(t => { callbackInvoked = true; return t; });

        Assert.Throws<RmlException>(() => ui.CreateTransitionProperty(
            RmlComputedTransitionMode.ListedProperties, [valid with { Tween = callback, DurationSeconds = 0 }]));
        Assert.False(callbackInvoked);
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.CreateTransitionProperty((RmlComputedTransitionMode)99, []));
        Assert.Throws<RmlException>(() => ui.CreateTransitionProperty(RmlComputedTransitionMode.None, [valid]));
        Assert.Throws<RmlException>(() => ui.CreateTransitionProperty(RmlComputedTransitionMode.All, []));
        Assert.Throws<RmlException>(() => ui.CreateTransitionProperty(RmlComputedTransitionMode.All, [valid]));
        Assert.Throws<RmlException>(() => ui.CreateTransitionProperty(RmlComputedTransitionMode.ListedProperties, []));
        Assert.Throws<RmlException>(() => ui.CreateTransitionProperty(RmlComputedTransitionMode.ListedProperties,
            [valid with { PropertyId = (RmlPropertyId)255 }]));
        Assert.Throws<RmlException>(() => ui.CreateTransitionProperty(RmlComputedTransitionMode.ListedProperties,
            [valid with { DurationSeconds = float.NaN }]));
        Assert.Throws<RmlException>(() => ui.CreateTransitionProperty(RmlComputedTransitionMode.ListedProperties,
            [valid with { DelaySeconds = float.PositiveInfinity }]));
        Assert.Throws<RmlException>(() => ui.CreateTransitionProperty(RmlComputedTransitionMode.ListedProperties,
            [valid with { ReverseAdjustmentFactor = 1.01f }]));

        using var property = ui.CreateTransitionProperty(RmlComputedTransitionMode.ListedProperties, [valid]);
        Assert.Equal(RmlPropertyId.Transition, property.Id);
    }

    [Fact]
    public void AuthoredTransitionVariantsKeepExpandedSettingsAfterReplacementAndShutdown()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParsePropertyDeclaration("transition", "opacity 0.4s -0.1s 0.25 sine-in, margin 2s", out var declarations));
        var parsed = Assert.Single(declarations);
        Assert.Equal(RmlUnit.Transition, parsed.Unit);
        var listed = Assert.IsType<RmlComputedTransitionList>(parsed.Value);

        using var context = ui.CreateContext("authored-transitions", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'></div></body></rml>").Show();
        var box = document["box"];
        box.SetStyle("transition", "all 0.25s linear-out");
        var all = Assert.IsType<RmlComputedTransitionList>(box.GetLocalStyleProperty("transition")?.Value);
        box.SetStyle("transition", "none");
        var none = Assert.IsType<RmlComputedTransitionList>(box.GetLocalStyleProperty("transition")?.Value);

        document.Dispose();
        context.Dispose();
        ui.Dispose();

        Assert.Equal(RmlComputedTransitionMode.ListedProperties, listed.Mode);
        Assert.Equal(new RmlComputedTransition(RmlPropertyId.Opacity, .4f, -.1f,
            new("sine-in", new RmlTween(RmlTweenCurve.Sine, RmlTweenDirection.In)), .25f), listed.Entries[0]);
        Assert.Equal([RmlPropertyId.MarginTop, RmlPropertyId.MarginRight, RmlPropertyId.MarginBottom, RmlPropertyId.MarginLeft],
            listed.Entries.Skip(1).Select(entry => entry.PropertyId));
        Assert.All(listed.Entries.Skip(1), entry => Assert.Equal(2, entry.DurationSeconds));

        Assert.Equal(RmlComputedTransitionMode.All, all.Mode);
        Assert.Equal(new RmlComputedTransition(RmlPropertyId.Invalid, .25f, 0,
            new("linear-out", new RmlTween()), 0), Assert.Single(all.Entries));
        Assert.Equal(RmlComputedTransitionMode.None, none.Mode);
        Assert.Empty(none.Entries);
    }

    [Fact]
    public void ConstructedAnimationsUseNormalStyleApplicationAndRetainPlaybackSettings()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("constructed-animations", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'></div></body></rml>").Show();
        var box = document["box"];
        var mixed = new RmlTween(RmlTweenCurve.Quadratic, RmlTweenCurve.Sine);
        var entries = new[]
        {
            new RmlAnimation("Pulse_1", 2, -.5f, mixed, -1, Alternate: true, Paused: true),
            new RmlAnimation("SecondAnimation-2", 1, .25f, new RmlTween(), int.MaxValue),
        };
        using var property = ui.CreateAnimationProperty(entries);
        entries[0] = default;

        Assert.Equal(RmlPropertyId.Animation, property.Id);
        Assert.Equal(RmlUnit.Animation, property.Value.Unit);
        Assert.Equal(("2s quadratic-in-sine-out alternate paused infinite Pulse_1, 1s linear-out 0.25s 2147483647 SecondAnimation-2", true),
            property.GetDefinitionValue());
        box.SetStyle(property);
        property.Dispose();

        var copied = Assert.IsAssignableFrom<IReadOnlyList<RmlComputedAnimation>>(box.GetLocalStyleProperty("animation")?.Value);
        Assert.Equal(2, copied.Count);
        Assert.Equal(new RmlComputedAnimation("Pulse_1", 2, -.5f, new("quadratic-in-sine-out", mixed), -1, true, true), copied[0]);
        Assert.Equal(new RmlComputedAnimation("SecondAnimation-2", 1, .25f, new("linear-out", new RmlTween()), int.MaxValue, false, false), copied[1]);
        Assert.Throws<ObjectDisposedException>(() => box.SetStyle(property));

        using var empty = ui.CreateAnimationProperty([]);
        box.SetStyle(empty);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<RmlComputedAnimation>>(box.GetLocalStyleProperty("animation")?.Value));
        Assert.Equal("Pulse_1", copied[0].Name);
    }

    [Fact]
    public void AnimationConstructionRejectsInvalidPlaybackSettings()
    {
        using var ui = RmlUi.Create();
        var valid = new RmlAnimation("Pulse", 1, 0, new RmlTween());
        var callbackInvoked = false;
        var callback = new RmlTween(t => { callbackInvoked = true; return t; });

        Assert.Throws<RmlException>(() => ui.CreateAnimationProperty([valid with { Tween = callback, Iterations = 0 }]));
        Assert.False(callbackInvoked);
        Assert.Throws<RmlException>(() => ui.CreateAnimationProperty([valid with { DurationSeconds = 0 }]));
        Assert.Throws<RmlException>(() => ui.CreateAnimationProperty([valid with { DurationSeconds = float.NaN }]));
        Assert.Throws<RmlException>(() => ui.CreateAnimationProperty([valid with { DelaySeconds = float.NegativeInfinity }]));
        Assert.Throws<RmlException>(() => ui.CreateAnimationProperty([valid with { Iterations = 0 }]));
        Assert.Throws<RmlException>(() => ui.CreateAnimationProperty([valid with { Iterations = -2 }]));

        using var property = ui.CreateAnimationProperty([valid]);
        Assert.Equal(RmlPropertyId.Animation, property.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("two,words")]
    [InlineData("name\0tail")]
    [InlineData("航路")]
    public void AnimationConstructionRejectsNamesOutsideThePinnedKeyframeAlphabet(string? name)
    {
        using var ui = RmlUi.Create();
        Assert.Throws<ArgumentException>(() => ui.CreateAnimationProperty([new(name!, 1, 0, new RmlTween())]));
    }

    [Fact]
    public void AuthoredAnimationVariantsOwnNamesAndPlaybackSettings()
    {
        using var ui = RmlUi.Create();
        var name = "LongAnimation" + new string('x', 96) + "航路";
        Assert.True(ui.TryParsePropertyDeclaration("animation",
            $"{name} 2s -0.5s infinite alternate paused quadratic-in-out, Pulse 1s 2", out var declarations));
        var parsed = Assert.Single(declarations);
        Assert.Equal(RmlUnit.Animation, parsed.Unit);
        var authored = Assert.IsAssignableFrom<IReadOnlyList<RmlComputedAnimation>>(parsed.Value);

        using var context = ui.CreateContext("authored-animations", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'></div></body></rml>").Show();
        var box = document["box"];
        box.SetStyle("animation", "LocalFade 3s 1s bounce-out");
        var local = Assert.IsAssignableFrom<IReadOnlyList<RmlComputedAnimation>>(box.GetLocalStyleProperty("animation")?.Value);
        box.SetStyle("animation", "none");
        var none = Assert.IsAssignableFrom<IReadOnlyList<RmlComputedAnimation>>(box.GetLocalStyleProperty("animation")?.Value);

        document.Dispose();
        context.Dispose();
        ui.Dispose();

        Assert.Equal(2, authored.Count);
        Assert.Equal(new RmlComputedAnimation(name, 2, -.5f,
            new("quadratic-in-out", new RmlTween(RmlTweenCurve.Quadratic, RmlTweenDirection.InOut)), -1, true, true), authored[0]);
        Assert.Equal(new RmlComputedAnimation("Pulse", 1, 0,
            new("linear-out", new RmlTween()), 2, false, false), authored[1]);
        Assert.Equal(new RmlComputedAnimation("LocalFade", 3, 1,
            new("bounce-out", new RmlTween(RmlTweenCurve.Bounce, RmlTweenDirection.Out)), 1, false, false), Assert.Single(local));
        Assert.Empty(none);
    }

    [Theory]
    [InlineData("2.49", 2)]
    [InlineData("2.5", 3)]
    [InlineData("8388609", 8388610)]
    [InlineData("2147483520", 2147483520)]
    public void AuthoredAnimationIterationsPreserveDefinedNativeFloatRounding(string token, int expected)
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParsePropertyDeclaration("animation", $"pulse 1s {token}", out var properties));
        var animations = Assert.IsAssignableFrom<IReadOnlyList<RmlComputedAnimation>>(Assert.Single(properties).Value);
        Assert.Equal(expected, Assert.Single(animations).Iterations);
    }

    [Theory]
    [InlineData("inf")]
    [InlineData("-inf")]
    [InlineData("nan")]
    [InlineData("2147483648")]
    [InlineData("-2147483904")]
    public void AuthoredAnimationIterationsRejectNonFiniteAndOutOfRangeValues(string token)
    {
        using var ui = RmlUi.Create();
        Assert.False(ui.TryParsePropertyDeclaration("animation", $"pulse 1s {token}", out var properties));
        Assert.Empty(properties);
    }

    [Theory]
    [InlineData("matrix(1,0,0,1,7,9)", RmlTransformPrimitiveKind.Matrix2D, 6, 9, RmlUnit.Number)]
    [InlineData("matrix3d(1,0,0,0,0,1,0,0,0,0,1,0,7,9,11,1)", RmlTransformPrimitiveKind.Matrix3D, 16, 1, RmlUnit.Number)]
    [InlineData("translateX(12%)", RmlTransformPrimitiveKind.TranslateX, 1, 12, RmlUnit.Percent)]
    [InlineData("translateY(3em)", RmlTransformPrimitiveKind.TranslateY, 1, 3, RmlUnit.Em)]
    [InlineData("translateZ(4px)", RmlTransformPrimitiveKind.TranslateZ, 1, 4, RmlUnit.Px)]
    [InlineData("translate3d(2px,3%,4dp)", RmlTransformPrimitiveKind.Translate3D, 3, 4, RmlUnit.Dp)]
    [InlineData("scaleX(3)", RmlTransformPrimitiveKind.ScaleX, 1, 3, RmlUnit.Number)]
    [InlineData("scaleY(4)", RmlTransformPrimitiveKind.ScaleY, 1, 4, RmlUnit.Number)]
    [InlineData("scaleZ(5)", RmlTransformPrimitiveKind.ScaleZ, 1, 5, RmlUnit.Number)]
    [InlineData("scale3d(3,4,5)", RmlTransformPrimitiveKind.Scale3D, 3, 5, RmlUnit.Number)]
    [InlineData("rotateX(0.5rad)", RmlTransformPrimitiveKind.RotateX, 1, .5f, RmlUnit.Rad)]
    [InlineData("rotateY(0.5rad)", RmlTransformPrimitiveKind.RotateY, 1, .5f, RmlUnit.Rad)]
    [InlineData("rotateZ(0.5rad)", RmlTransformPrimitiveKind.RotateZ, 1, .5f, RmlUnit.Rad)]
    [InlineData("rotate3d(0,0,1,0.5rad)", RmlTransformPrimitiveKind.Rotate3D, 4, .5f, RmlUnit.Rad)]
    [InlineData("skewX(0.5rad)", RmlTransformPrimitiveKind.SkewX, 1, .5f, RmlUnit.Rad)]
    [InlineData("skewY(0.5rad)", RmlTransformPrimitiveKind.SkewY, 1, .5f, RmlUnit.Rad)]
    [InlineData("skew(0.25rad,0.5rad)", RmlTransformPrimitiveKind.Skew2D, 2, .5f, RmlUnit.Rad)]
    [InlineData("translate(20%,2dp)", RmlTransformPrimitiveKind.Translate2D, 2, 2, RmlUnit.Dp)]
    [InlineData("scale(2,3)", RmlTransformPrimitiveKind.Scale2D, 2, 3, RmlUnit.Number)]
    [InlineData("rotate(0.5rad)", RmlTransformPrimitiveKind.Rotate2D, 1, .5f, RmlUnit.Rad)]
    [InlineData("perspective(100px)", RmlTransformPrimitiveKind.Perspective, 1, 100, RmlUnit.Px)]
    public void ComputedTransformPreservesNativePrimitiveArguments(string css, RmlTransformPrimitiveKind kind,
        int operandCount, float finalNumber, RmlUnit finalUnit)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-primitive", 100, 100);
        using var doc = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        var box = doc["box"].SetStyle("transform", css);
        context.Update();
        var primitive = Assert.Single(box.GetComputedStyle().Transform);
        Assert.Equal(kind, primitive.Kind);
        Assert.Equal(operandCount, primitive.Operands.Count);
        Assert.Equal(new RmlNumericValue(finalNumber, finalUnit), primitive.Operands[^1]);
        using var property = new RmlTransformBuilder().Add(primitive).Build(ui);
        box.SetStyle(property);
        context.Update();
        var regenerated = Assert.Single(box.GetComputedStyle().Transform);
        Assert.Equal(primitive.Kind, regenerated.Kind);
        Assert.Equal<RmlNumericValue>(primitive.Operands, regenerated.Operands);
        Assert.Null(primitive.Decomposed);
    }

    [Fact]
    public void ComputedTransformCopiesInterpolatedMatrixComponents()
    {
        var clock = new Clock();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("computed-interpolation", 100, 100);
        using var doc = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        context.Update();
        var box = doc["box"];
        Assert.True(box.Animate("transform", "matrix(1,0,0,1,20,10)", TimeSpan.FromSeconds(1), start: "matrix(1,0,0,1,0,0)"));
        for (int step = 0; step < 10; ++step)
        {
            clock.Time += .05;
            context.Update();
        }

        var primitive = Assert.Single(box.GetComputedStyle().Transform);
        Assert.Equal(RmlTransformPrimitiveKind.DecomposedMatrix4, primitive.Kind);
        Assert.Throws<NotSupportedException>(() => new RmlTransformBuilder().Add(primitive));
        Assert.Empty(primitive.Operands);
        var matrix = Assert.IsType<RmlDecomposedTransform>(primitive.Decomposed);
        Assert.Equal(new Vector4(0, 0, 0, 1), matrix.Perspective);
        Assert.Equal(Quaternion.Identity, matrix.Rotation);
        Assert.Equal(Vector3.One, matrix.Scale);
        Assert.Equal(Vector3.Zero, matrix.Skew);
        Assert.Equal(10, matrix.Translation.X, tolerance: .01);
        Assert.Equal(5, matrix.Translation.Y, tolerance: .01);
        Assert.Equal(0, matrix.Translation.Z);
    }

    private sealed class Clock : IRmlSystemInterface
    {
        public double Time { get; set; }
        public double? GetElapsedTime() => Time;
    }
}
