using System.Numerics;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementUtilitiesTests
{
    [Fact]
    public void TextMeasurementPassesPriorRuneAndDoesNotInterpretNegativeWidthAsAnError()
    {
        var fonts = new MeasurementFont();
        using var ui = RmlUi.CreateBuilder().WithFontEngine(fonts).Build();
        using var context = ui.CreateContext("measure", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>#probe { font-family: measure; letter-spacing: 2px; }</style></head>
            <body lang="he" dir="rtl"><div id="probe"/></body></rml>
            """).Show();
        context.Update();
        fonts.Measurements.Clear();

        Assert.Equal(-4, document["probe"].MeasureText("ﬂight", new Rune(0x1f680)));
        Assert.Equal(-4, document["probe"].MeasureText("control"));

        Assert.Collection(fonts.Measurements,
            run =>
            {
                Assert.Equal(0x1f680, run.Previous);
                Assert.Equal("ﬂight", run.Run.Text);
                Assert.Equal("he", run.Run.Language);
                Assert.Equal(RmlDirection.RightToLeft, run.Run.Direction);
                Assert.Equal(2, run.Run.LetterSpacing);
            },
            run => Assert.Equal(0, run.Previous));
    }

    [Fact]
    public void ProjectedBoundsMatchTheSelectedLayoutAreaAndAutomaticShadowOverflow()
    {
        using var ui = RmlUi.CreateBuilder().WithRenderer(new NullRenderer()).Build();
        using var context = ui.CreateContext("bounds", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin: 0; }
              #probe { position: absolute; left: 10px; top: 20px; width: 40px; height: 24px; padding: 2px;
                       box-shadow: #000 5px -2px 0px 3px; transform-origin: 0 0; transform: translate(8px, 4px); }
              #outside { position: absolute; width: 20px; height: 20px; transform: translateZ(10001px); }
            </style></head><body><div id="probe"/><div id="outside"/></body></rml>
            """).Show();
        context.Update().Render();

        var element = document["probe"];
        Assert.True(element.TryGetWindowBounds(RmlBoxArea.Border, out var border));
        AssertBounds(new(18, 24, 44, 28), border);
        Assert.True(element.TryGetWindowBounds(RmlBoxArea.Content, out var content));
        AssertBounds(new(20, 26, 40, 24), content);
        Assert.True(element.TryGetWindowBounds(out var automatic));
        AssertBounds(new(18, 19, 52, 34), automatic);
        Assert.False(document["outside"].TryGetWindowBounds(out var outside));
        Assert.Equal(default, outside);
        Assert.Throws<ArgumentOutOfRangeException>(() => element.TryGetWindowBounds((RmlBoxArea)4, out _));
    }

    [Fact]
    public void ScissorQueryReturnsTheAncestorRegionOrAnExplicitlyForcedSelfRegion()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scissor", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin: 0; }
              #ancestor { position: absolute; left: 12px; top: 7px; width: 24px; height: 18px; overflow: hidden; }
              #child { display: block; width: 50px; height: 40px; }
              #plain { position: absolute; left: 50px; top: 25px; width: 20px; height: 10px; }
            </style></head><body><div id="ancestor"><div id="child"/></div><div id="plain"/></body></rml>
            """).Show();
        context.Update();

        Assert.Equal(new RmlClip(12, 7, 24, 18), document["child"].GetScissorRegion());
        Assert.Null(document["plain"].GetScissorRegion());
        Assert.Equal(new RmlClip(50, 25, 20, 10), document["plain"].GetScissorRegion(forceClipSelf: true));
    }

    [Fact]
    public void ManualLayoutUsesTheSuppliedBlockAndPositionsInsideTheParentContent()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("manual-layout", 400, 300);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              #parent { display: block; width: 240px; height: 100px; padding: 6px; }
              #probe { display: block; width: 50%; height: 20px; margin: 3px; padding: 2px; }
            </style></head><body><div id="parent"><div id="probe"/></div></body></rml>
            """).Show();
        context.Update();
        var element = document["probe"];

        var computed = element.BuildLayoutBox(new(200, 80));
        Assert.Equal(new Vector2(100, 20), computed.Content);
        Assert.Equal(new RmlEdges(2, 2, 2, 2), computed.Padding);
        Assert.Equal(new Vector2(120, 20), element.GetBox().Content);
        Assert.Equal(new Vector2(-1, -1), element.BuildLayoutBox(new(200, 80), inline: true).Content);

        Assert.Same(element, element.FormatLayout(new(140, 80)));
        Assert.Equal(new Vector2(70, 20), element.GetBox().Content);
        Assert.True(element.TryPositionInParent(new(8, 9), RmlPositionAnchor.BottomRight));
        Assert.Equal(new Vector2(120, 20), element.GetBox().Content);
        Assert.Equal(new Vector2(111, 70), element.GetRelativeOffset(RmlBoxArea.Border));
        Assert.True(element.TryPositionInParent(new(8, 9)));
        Assert.Equal(new Vector2(17, 18), element.GetRelativeOffset(RmlBoxArea.Border));

        var unattached = document.CreateElement("div");
        Assert.False(unattached.TryPositionInParent(Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => element.BuildLayoutBox(new(-1, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => element.FormatLayout(new(0, float.NaN)));
        Assert.Throws<ArgumentOutOfRangeException>(() => element.TryPositionInParent(new(float.PositiveInfinity, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => element.TryPositionInParent(Vector2.Zero, (RmlPositionAnchor)16));
    }

    private static void AssertBounds(RmlBounds expected, RmlBounds actual)
    {
        Assert.Equal(expected.X, actual.X, 3);
        Assert.Equal(expected.Y, actual.Y, 3);
        Assert.Equal(expected.Width, actual.Width, 3);
        Assert.Equal(expected.Height, actual.Height, 3);
    }

    private sealed class MeasurementFont : IRmlFontEngine
    {
        public List<(RmlTextRun Run, int Previous)> Measurements { get; } = [];
        public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size) =>
            family == "measure" ? 1u : 0u;
        public RmlFontMetrics GetMetrics(nuint face) => new(16, 12, 4, 16, 8, 2, 1);
        public int MeasureText(in RmlTextRun run, int previousCharacter)
        {
            Measurements.Add((run, previousCharacter));
            return -4;
        }
        public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes) => 0;
    }

    private sealed class NullRenderer : IRmlRenderer
    {
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
