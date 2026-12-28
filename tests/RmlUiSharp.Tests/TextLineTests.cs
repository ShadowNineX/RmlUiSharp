using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class TextLineTests
{
    [Fact]
    public void GenerationUsesUtf8OffsetsAndNativeFontWidths()
    {
        var font = new LineFont();
        using var ui = RmlUi.CreateBuilder().WithFontEngine(font).Build();
        using var context = ui.CreateContext("text-lines", 320, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var container = document["line"];
        var node = container.AppendChild(document.CreateTextNode("é 🚀 Z"));
        context.Update();

        Assert.False(container.IsTextNode);
        Assert.True(node.IsTextNode);
        var first = node.GenerateTextLine(maximumWidth: 8);
        Assert.Equal(new RmlGeneratedTextLine("é", 2, 8, false), first);
        var second = node.GenerateTextLine(first.ConsumedUtf8Bytes, maximumWidth: 8);
        Assert.Equal(new RmlGeneratedTextLine("🚀", 5, 8, false), second);
        var third = node.GenerateTextLine(first.ConsumedUtf8Bytes + second.ConsumedUtf8Bytes, maximumWidth: 8);
        Assert.Equal(new RmlGeneratedTextLine("Z", 2, 8, true), third);
        Assert.Equal(new RmlGeneratedTextLine("", 0, 0, true), node.GenerateTextLine(9));
        Assert.Equal(new RmlGeneratedTextLine("", 0, 0, false), node.GenerateTextLine(7, maximumWidth: 8, rightSpacing: 1, allowEmpty: true));
        Assert.Equal("é 🚀 Z", node.TextContent);
    }

    [Fact]
    public void GenerationUsesNativeEscapeAndWhitespaceOptionsWithoutChangingRawText()
    {
        using var ui = RmlUi.CreateBuilder().WithFontEngine(new LineFont()).Build();
        using var context = ui.CreateContext("text-escapes", 320, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var node = document["line"].AppendChild(document.CreateTextNode("  a &amp; b"));
        context.Update();

        Assert.Equal(new RmlGeneratedTextLine("a & b", 11, 40, true), node.GenerateTextLine());
        Assert.Equal(new RmlGeneratedTextLine(" a &amp; b", 11, 80, true),
            node.GenerateTextLine(trimLeadingWhitespace: false, decodeEscapes: false));
        Assert.Equal("  a &amp; b", node.TextContent);
    }

    [Fact]
    public void ManualLinesSurviveTextChangesAndRenderAtTheirStoredBaselines()
    {
        var font = new LineFont();
        var renderer = new LineRenderer();
        IReadOnlyList<RmlTextLine> snapshot;
        using (var ui = RmlUi.CreateBuilder().WithFontEngine(font).WithRenderer(renderer).Build())
        {
            using var context = ui.CreateContext("manual-lines", 320, 200);
            using var document = context.LoadDocumentFromMemory(Markup).Show();
            var container = document["line"];
            var node = container.AppendChild(document.CreateTextNode("original"));
            context.Update().Render();
            Assert.Equal(new RmlTextLine("original", Vector2.Zero, 64), Assert.Single(node.GetTextLines()));

            var manual = node.SuppressTextAutoLayout().SetText("changed").ClearTextLines();
            Assert.Same(node, manual);
            Assert.Empty(node.GetTextLines());
            node.AddTextLine("one", Vector2.Zero).AddTextLine("🦊", new(2, 20));
            Assert.Equal(new RmlTextLine[] { new("one", Vector2.Zero, 0), new("🦊", new(2, 20), 0) }, node.GetTextLines());
            font.Generated.Clear();
            renderer.DrawCount = 0;
            context.Update().Render();
            Assert.Equal("changed", node.TextContent);
            Assert.Equal(new[] { ("one", Vector2.Zero), ("🦊", new Vector2(2, 20)) }, font.Generated);
            Assert.True(renderer.DrawCount > 0);
            snapshot = node.GetTextLines();

            context.Resize(200, 150).Update().Render();
            Assert.Equal("changed", Assert.Single(node.GetTextLines()).Text);
        }

        Assert.Equal(new RmlTextLine[] { new("one", Vector2.Zero, 24), new("🦊", new(2, 20), 8) }, snapshot);
    }

    [Fact]
    public void InvalidReceiversOffsetsAndWidthsFailWithoutChangingLayout()
    {
        using var ui = RmlUi.CreateBuilder().WithFontEngine(new LineFont()).Build();
        using var context = ui.CreateContext("invalid-lines", 320, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var container = document["line"];
        var node = container.AppendChild(document.CreateTextNode("é"));
        context.Update();

        Assert.Throws<RmlException>(() => container.GetTextLines());
        Assert.Throws<RmlException>(() => container.ClearTextLines());
        Assert.Throws<RmlException>(() => container.AddTextLine("text", Vector2.Zero));
        Assert.Throws<RmlException>(() => container.SuppressTextAutoLayout());
        Assert.Throws<RmlException>(() => container.GenerateTextLine());
        Assert.Throws<RmlException>(() => node.GenerateTextLine(1));
        Assert.Throws<RmlException>(() => node.GenerateTextLine(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => node.GenerateTextLine(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => node.GenerateTextLine(maximumWidth: float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => node.GenerateTextLine(rightSpacing: float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => node.AddTextLine("text", new(float.NaN, 0)));
        Assert.Equal("é", Assert.Single(node.GetTextLines()).Text);
    }

    private const string Markup = """
        <rml><head><style>body{font-family:line-probe;font-size:16px;}</style></head>
        <body><div id="line" /></body></rml>
        """;

    private sealed class LineFont : IRmlFontEngine
    {
        public List<(string Text, Vector2 Position)> Generated { get; } = [];
        public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size) =>
            family == "line-probe" ? 1u : 0u;
        public RmlFontMetrics GetMetrics(nuint face) => new(16, 12, 4, 16, 8, 2, 1);

        public int MeasureText(in RmlTextRun run, int previousCharacter)
        {
            int width = 0;
            foreach (var _ in run.Text.EnumerateRunes()) width += 8;
            return width;
        }

        public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes)
        {
            Generated.Add((run.Text, style.Baseline));
            var point = style.Baseline;
            meshes.Add([new(point, style.Color), new(point + new Vector2(8, 0), style.Color),
                new(point - new Vector2(0, 8), style.Color)], [0, 1, 2]);
            return MeasureText(in run, 0);
        }
    }

    private sealed class LineRenderer : IRmlRenderer
    {
        public int DrawCount { get; set; }
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) => DrawCount++;
    }
}
