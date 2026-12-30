using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class FontMeasurementTests
{
    [Fact]
    public void FreeTypeDistinguishesMissingFacesFromEmptyRunsAndRemeasuresAfterRelease()
    {
        using var ui = RmlUi.Create();
        Assert.False(ui.TryMeasureText("AV", "Deck", 24, out var missing));
        Assert.Equal(default(RmlTextMeasurement), missing);
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.TryMeasureText("AV", "Deck", 4097, out _));
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "Deck");
        Assert.False(ui.TryMeasureText("AV", "Deck", 24, out _, RmlFontStyle.Italic));
        Assert.True(ui.TryMeasureText("", "DECK", 24, out var empty));
        Assert.Equal(0, empty.Advance);
        Assert.Equal(24, empty.Metrics.Size);
        Assert.True(empty.Metrics.Ascent > 0);
        Assert.True(empty.Metrics.LineSpacing > 0);

        Assert.True(ui.TryMeasureText("AV", "Deck", 24, out var pair));
        Assert.True(pair.Advance > 0);
        Assert.Equal(empty.Metrics, pair.Metrics);
        Assert.True(ui.TryMeasureText("A", "Deck", 24, out var first));
        Assert.True(ui.TryMeasureText("V", "Deck", 24, out var last, previousCharacter: new Rune('A')));
        Assert.Equal(pair.Advance, first.Advance + last.Advance);
        Assert.True(ui.TryMeasureText("AV", "Deck", 24, out var spaced, shaping: new(LetterSpacing: 2.5f)));
        Assert.Equal(pair.Advance + 4, spaced.Advance);

        ui.ReleaseFontResources();
        Assert.True(ui.TryMeasureText("AV", "deck", 24, out var repeated));
        Assert.Equal(pair, repeated);
        Assert.Equal(0, ui.ContextCount);
    }

    [Fact]
    public void ElementMetricsUseTheInheritedResolvedFaceWithoutMeasuringText()
    {
        var engine = new ResolvedFaceProbe();
        RmlFontMetrics first;
        RmlFontMetrics second;
        using (var ui = RmlUi.CreateBuilder().WithFontEngine(engine).Build())
        using (var context = ui.CreateContext("resolved-font-metrics", 120, 80))
        using (var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="parent" style="font-family: deck; font-size: 13px">
                <div id="child"/><div id="missing" style="font-family: missing"/>
            </div></body></rml>
            """).Show())
        {
            context.Update();
            var child = document["child"];
            var measureCalls = engine.MeasureCalls;
            var metricsCalls = engine.MetricsCalls;
            var resolveCalls = engine.ResolveCalls;
            Assert.False(document["missing"].TryGetFontMetrics(out var missing));
            Assert.Equal(default(RmlFontMetrics), missing);
            Assert.Equal(metricsCalls, engine.MetricsCalls);
            Assert.Equal(resolveCalls, engine.ResolveCalls);
            Assert.True(child.TryGetFontMetrics(out first));
            Assert.Equal((nuint)71, engine.LastMetricsFace);
            Assert.Equal(measureCalls, engine.MeasureCalls);

            document["parent"].SetStyle("font-size", "19px");
            context.Update();
            measureCalls = engine.MeasureCalls;
            Assert.True(child.TryGetFontMetrics(out second));
            Assert.Equal((nuint)72, engine.LastMetricsFace);
            Assert.Equal(measureCalls, engine.MeasureCalls);
        }

        Assert.Equal(new RmlFontMetrics(13, 9.5f, 3, 15, 5, 2, 1, false), first);
        Assert.Equal(new RmlFontMetrics(19, 13, 4, 22, 7, 3, 1.5f, true), second);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReleaseClearsDetachedFontFacesUntilTheReattachedTreeUpdates(bool releaseRenderManagers)
    {
        var engine = new ResolvedFaceProbe();
        using var ui = RmlUi.CreateBuilder().WithFontEngine(engine).Build();
        using var context = ui.CreateContext("font-metrics-release", 120, 80);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="font-family: deck; font-size: 13px">
                <div id="parent"><div id="child"/></div>
            </body></rml>
            """).Show();
        context.Update();
        var parent = document["parent"];
        var child = document["child"];
        var nonDomChild = parent.AppendChild(document.CreateElement("div"), dom: false);
        context.Update();
        Assert.True(child.TryGetFontMetrics(out var initial));
        Assert.Equal((nuint)71, engine.LastMetricsFace);
        Assert.True(nonDomChild.TryGetFontMetrics(out _));
        document.Root.RemoveChild(parent);

        if (releaseRenderManagers)
            ui.ReleaseRenderManagers();
        else
            ui.ReleaseFontResources();

        var measureCalls = engine.MeasureCalls;
        var metricsCalls = engine.MetricsCalls;
        var resolveCalls = engine.ResolveCalls;
        Assert.False(parent.TryGetFontMetrics(out var detachedParent));
        Assert.Equal(default(RmlFontMetrics), detachedParent);
        Assert.False(child.TryGetFontMetrics(out var detachedChild));
        Assert.Equal(default(RmlFontMetrics), detachedChild);
        Assert.False(nonDomChild.TryGetFontMetrics(out var detachedNonDomChild));
        Assert.Equal(default(RmlFontMetrics), detachedNonDomChild);
        Assert.Equal(0, child.MeasureText("stale face"));
        Assert.Equal(metricsCalls, engine.MetricsCalls);
        Assert.Equal(measureCalls, engine.MeasureCalls);
        Assert.Equal(resolveCalls, engine.ResolveCalls);
        document.Root.AppendChild(parent);
        resolveCalls = engine.ResolveCalls;
        Assert.False(child.TryGetFontMetrics(out var reattached));
        Assert.Equal(default(RmlFontMetrics), reattached);
        Assert.Equal(metricsCalls, engine.MetricsCalls);
        Assert.Equal(measureCalls, engine.MeasureCalls);
        Assert.Equal(resolveCalls, engine.ResolveCalls);

        context.Update();
        Assert.True(child.TryGetFontMetrics(out var updated));
        Assert.Equal((nuint)171, engine.LastMetricsFace);
        Assert.Equal(initial with { Ascent = initial.Ascent + 1 }, updated);
        Assert.True(parent.TryGetFontMetrics(out var updatedParent));
        Assert.Equal(updated, updatedParent);
        Assert.True(nonDomChild.TryGetFontMetrics(out var updatedNonDomChild));
        Assert.Equal(updated, updatedNonDomChild);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FreeTypeFallbackSuppliesOnlyMissingGlyphsAndSurvivesResourceRelease(bool fallback)
    {
        using var ui = RmlUi.Create();
        const int size = 48;
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "deck");
        Assert.True(ui.TryMeasureText("\uFFFD", "deck", size, out var replacement));
        Assert.True(ui.TryMeasureText("🚀", "deck", size, out var missingGlyph));
        Assert.Equal(replacement, missingGlyph);

        // Only Noto Emoji maps U+1F680 in the two pinned sample fonts.
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "NotoEmoji-Regular.ttf"));
        ui.LoadFont(bytes.AsSpan(), "emoji", fallback: fallback);
        Array.Clear(bytes);
        Assert.True(ui.TryMeasureText("🚀", "emoji", size, out var emoji));
        Assert.NotEqual(replacement.Advance, emoji.Advance);
        Assert.False(ui.TryMeasureText("🚀", "unregistered", size, out _));

        Assert.True(ui.TryMeasureText("🚀", "deck", size, out var selected));
        Assert.Equal(fallback ? emoji.Advance : replacement.Advance, selected.Advance);
        Assert.Equal(replacement.Metrics, selected.Metrics);

        var shaping = new RmlTextShapingContext(Kerning: RmlKerning.None, LetterSpacing: 2);
        Assert.True(ui.TryMeasureText("AB", "deck", size, out var latin, shaping: shaping));
        Assert.True(ui.TryMeasureText("A🚀B", "deck", size, out var mixed, shaping: shaping));
        Assert.Equal(latin.Advance + selected.Advance + 2, mixed.Advance);
        Assert.Equal(latin.Metrics, mixed.Metrics);

        ui.ReleaseFontResources();
        Assert.True(ui.TryMeasureText("A🚀B", "deck", size, out var repeated, shaping: shaping));
        Assert.Equal(mixed, repeated);
    }

    [Fact]
    public void FreeTypeBoundsExtremeAdvancesAfterAddingGlyphWidths()
    {
        using var ui = RmlUi.Create();
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "deck");
        const float spacing = 2_147_483_520f;
        Assert.True(ui.TryMeasureText("W", "deck", 256, out var glyph, weight: RmlFontWeight.Auto));
        Assert.True(glyph.Advance > int.MaxValue - (int)spacing);
        Assert.True(ui.TryMeasureText("W", "deck", 256, out var wide, shaping: new(LetterSpacing: spacing)));
        Assert.Equal(int.MaxValue, wide.Advance);
        Assert.True(ui.TryMeasureText("W", "deck", 256, out var clamped, shaping: new(LetterSpacing: float.MaxValue)));
        Assert.Equal(int.MaxValue, clamped.Advance);
        Assert.True(ui.TryMeasureText("WW", "deck", 256, out var narrow, shaping: new(LetterSpacing: -spacing)));
        Assert.Equal(0, narrow.Advance);
    }

    [Fact]
    public void CustomEngineReceivesFaceAndShapingInputsAndReturnsCopiedMetrics()
    {
        var engine = new Probe();
        using var ui = RmlUi.CreateBuilder().WithFontEngine(engine).Build();
        Assert.False(ui.TryMeasureText("x", "missing", 13, out var missing));
        Assert.Equal(default(RmlTextMeasurement), missing);
        Assert.Equal(0, engine.MetricsCalls);
        Assert.Equal(0, engine.MeasureCalls);

        var shaping = new RmlTextShapingContext("ar-EG", RmlDirection.RightToLeft, RmlKerning.None, -0.75f);
        Assert.True(ui.TryMeasureText("ب🚀", "Deck", 17, out var result, RmlFontStyle.Italic,
            (RmlFontWeight)625, shaping, new Rune(0x1f680)));
        Assert.Equal(("deck", RmlFontStyle.Italic, (RmlFontWeight)625, 17), engine.Request);
        Assert.Equal(new RmlTextRun(71, "ب🚀", "ar-EG", RmlDirection.RightToLeft, RmlKerning.None, -0.75f), engine.Run);
        Assert.Equal(0x1f680, engine.Previous);
        Assert.Equal(1, engine.MetricsCalls);
        Assert.Equal(1, engine.MeasureCalls);

        Assert.True(ui.TryMeasureText("", "deck", 18, out var empty));
        Assert.Equal(("deck", RmlFontStyle.Normal, RmlFontWeight.Normal, 18), engine.Request);
        Assert.Equal(new RmlTextRun(71, "", "", RmlDirection.Auto, RmlKerning.Auto, 0), engine.Run);
        Assert.Equal(0, engine.Previous);
        Assert.Equal(0, empty.Advance);
        Assert.Equal(18, empty.Metrics.Size);
        Assert.True(ui.TryMeasureText("x", "deck", 8192, out _, weight: RmlFontWeight.Auto,
            shaping: new(LetterSpacing: float.MaxValue)));
        Assert.Equal(RmlFontWeight.Auto, engine.Request.Weight);
        Assert.Equal(8192, engine.Request.Size);
        Assert.Equal(float.MaxValue, engine.Run.LetterSpacing);
        Assert.Equal(new RmlTextMeasurement(new(17, 12.5f, 4, 20, 7, -2, 1.25f, true), 42), result);
        Assert.Equal(0, ui.ContextCount);
    }

    [Theory]
    [InlineData(nameof(IRmlFontEngine.ResolveFace))]
    [InlineData(nameof(IRmlFontEngine.GetMetrics))]
    [InlineData(nameof(IRmlFontEngine.MeasureText))]
    public void CallbackFailuresPropagateAndLeaveTheNextMeasurementUsable(string callback)
    {
        var engine = new Probe { FailAt = callback };
        using var ui = RmlUi.CreateBuilder().WithFontEngine(engine).Build();
        var error = Assert.Throws<InvalidOperationException>(() => ui.TryMeasureText("abc", "deck", 17, out _));
        Assert.Same(engine.Error, error);
        engine.FailAt = null;
        Assert.True(ui.TryMeasureText("abc", "deck", 17, out var result));
        Assert.Equal(42, result.Advance);
    }

    [Fact]
    public void NonFiniteCustomMetricsFailAndLeaveTheNextMeasurementUsable()
    {
        var engine = new Probe();
        using var ui = RmlUi.CreateBuilder().WithFontEngine(engine).Build();
        Assert.True(ui.TryMeasureText("abc", "deck", 17, out var expected));

        foreach (var metrics in new[]
        {
            expected.Metrics with { Ascent = float.NaN },
            expected.Metrics with { Descent = float.PositiveInfinity },
            expected.Metrics with { LineSpacing = float.NegativeInfinity },
            expected.Metrics with { XHeight = float.NaN },
            expected.Metrics with { UnderlinePosition = float.PositiveInfinity },
            expected.Metrics with { UnderlineThickness = float.NegativeInfinity }
        })
        {
            engine.OverrideMetrics = metrics;
            var error = Assert.Throws<InvalidOperationException>(() => ui.TryMeasureText("abc", "deck", 17, out _));
            Assert.Equal("The font engine returned non-finite metrics.", error.Message);
        }

        engine.OverrideMetrics = null;
        Assert.True(ui.TryMeasureText("abc", "deck", 17, out var recovered));
        Assert.Equal(expected, recovered);
    }

    [Fact]
    public void InvalidRequestsFailBeforeFaceLookup()
    {
        var engine = new Probe();
        using var ui = RmlUi.CreateBuilder().WithFontEngine(engine).Build();
        Assert.Throws<ArgumentNullException>(() => ui.TryMeasureText(null!, "deck", 16, out _));
        Assert.Throws<ArgumentException>(() => ui.TryMeasureText("a\0b", "deck", 16, out _));
        Assert.Throws<ArgumentException>(() => ui.TryMeasureText("x", " ", 16, out _));
        Assert.Throws<ArgumentException>(() => ui.TryMeasureText("x", "d\0k", 16, out _));
        Assert.Throws<ArgumentException>(() => ui.TryMeasureText("x", "deck", 16, out _, shaping: new("e\0n")));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.TryMeasureText("x", "deck", 0, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.TryMeasureText("x", "deck", -1, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.TryMeasureText("x", "deck", 16, out _, (RmlFontStyle)2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.TryMeasureText("x", "deck", 16, out _, weight: (RmlFontWeight)(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.TryMeasureText("x", "deck", 16, out _, weight: (RmlFontWeight)1001));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.TryMeasureText("x", "deck", 16, out _, shaping: new(Direction: (RmlDirection)3)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.TryMeasureText("x", "deck", 16, out _, shaping: new(Kerning: (RmlKerning)3)));
        foreach (float spacing in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            Assert.Throws<ArgumentOutOfRangeException>(() => ui.TryMeasureText("x", "deck", 16, out _, shaping: new(LetterSpacing: spacing)));
        Assert.Equal(0, engine.ResolveCalls);
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => ui.TryMeasureText("x", "deck", 16, out _));
    }

    private sealed class ResolvedFaceProbe : IRmlFontEngine
    {
        private int _generation;
        public int MeasureCalls, MetricsCalls, ResolveCalls;
        public nuint LastMetricsFace;

        public void ReleaseFontResources() => _generation++;

        public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size)
        {
            ResolveCalls++;
            return (family, size) switch
            {
                ("deck", 13) => (nuint)(71 + 100 * _generation),
                ("deck", 19) => (nuint)(72 + 100 * _generation),
                _ => 0
            };
        }

        public RmlFontMetrics GetMetrics(nuint face)
        {
            MetricsCalls++;
            LastMetricsFace = face;
            return (face - (nuint)(100 * _generation)) switch
            {
                71 => new(13, 9.5f + _generation, 3, 15, 5, 2, 1, false),
                72 => new(19, 13 + _generation, 4, 22, 7, 3, 1.5f, true),
                _ => throw new InvalidOperationException("The font face is no longer live.")
            };
        }

        public int MeasureText(in RmlTextRun run, int previousCharacter)
        {
            MeasureCalls++;
            return 0;
        }

        public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes) => 0;
    }

    private sealed class Probe : IRmlFontEngine
    {
        public string? FailAt;
        public RmlFontMetrics? OverrideMetrics;
        public readonly InvalidOperationException Error = new("Measurement failed.");
        public (string Family, RmlFontStyle Style, RmlFontWeight Weight, int Size) Request;
        public RmlTextRun Run;
        public int Previous, ResolveCalls, MetricsCalls, MeasureCalls;

        public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size)
        {
            ResolveCalls++;
            if (FailAt == nameof(ResolveFace)) throw Error;
            Request = (family, style, weight, size);
            return family == "missing" ? 0u : 71u;
        }

        public RmlFontMetrics GetMetrics(nuint face)
        {
            MetricsCalls++;
            if (FailAt == nameof(GetMetrics)) throw Error;
            if (face != 71) throw new InvalidOperationException("Unexpected face.");
            return OverrideMetrics ?? new(Request.Size, 12.5f, 4, 20, 7, -2, 1.25f, true);
        }

        public int MeasureText(in RmlTextRun run, int previousCharacter)
        {
            MeasureCalls++;
            if (FailAt == nameof(MeasureText)) throw Error;
            Run = run;
            Previous = previousCharacter;
            return run.Text.Length == 0 ? 0 : 42;
        }

        public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes) =>
            throw new InvalidOperationException("Measuring a run must not draw it.");
    }
}
