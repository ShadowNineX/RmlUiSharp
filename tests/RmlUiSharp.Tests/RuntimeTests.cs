using System.Numerics;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RuntimeTests
{
    [Fact]
    public void QueryingAndRemovingContextsMaintainsSessionOwnership()
    {
        using var ui = RmlUi.Create();
        using var hud = ui.CreateContext("hud", 640, 480);
        using var menu = ui.CreateContext("menu", 640, 480);
        Assert.Equal(2, ui.ContextCount);
        Assert.Same(hud, ui.GetContext("hud"));
        Assert.Contains(menu, new[] { ui.GetContext(0), ui.GetContext(1) });
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.GetContext(2));
        using var doc = hud.CreateDocument();
        Assert.True(ui.RemoveContext("hud"));
        Assert.True(doc.IsDisposed);
        Assert.False(ui.RemoveContext("hud"));
        Assert.Null(ui.GetContext("hud"));
        Assert.Same(menu, ui.GetContext(0));
        Assert.NotSame(hud, ui.CreateContext("hud", 64, 64));
    }

    [Fact]
    public void MalformedUtf16CannotAliasAValidNativeContextName()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("\uFFFD", 64, 64);
        Assert.Throws<EncoderFallbackException>(() => ui.CreateContext("\uD800", 64, 64));
        Assert.Throws<EncoderFallbackException>(() => ui.GetContext("\uD800"));
        Assert.Same(context, ui.GetContext("\uFFFD"));
        Assert.Equal(1, ui.ContextCount);
    }

    [Fact]
    public void CustomEventsHonorRegistrationAndDeliverUnicodeValues()
    {
        using var ui = RmlUi.Create();
        var id = ui.RegisterEventType("selection", true, true, RmlDefaultActionPhase.TargetAndBubble);
        Assert.Equal(id, ui.RegisterEventType("selection", true, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.RegisterEventType("bad", true, true, (RmlDefaultActionPhase)8));
        using var context = ui.CreateContext("hud", 640, 480);
        using var doc = context.LoadDocumentFromMemory("<rml><body><div id='menu'><button id='launch'/></div></body></rml>");
        List<RmlEvent> values = [];
        using var subscription = doc["menu"].Subscribe("selection", values.Add);
        Assert.True(doc["launch"].DispatchEvent("selection", "飛行"));
        var selection = Assert.Single(values);
        Assert.Equal(("selection", "launch", "飛行"), (selection.Type, selection.TargetId, selection.Value));
        Assert.Equal(id, selection.Id);
        Assert.Equal("menu", selection.CurrentTargetId);
        Assert.Equal(RmlEventPhase.Bubble, selection.Phase);
        Assert.Equal("飛行", selection.Parameters["value"]);
        Assert.Single(doc.QueryAll("button"));
    }

    [Fact]
    public void ReleasingTexturesAndGeometryRegeneratesThemOnTheNextRender()
    {
        var renderer = new Textures();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using (var context = ui.CreateContext("hud", 100, 100))
        using (var doc = context.LoadDocumentFromMemory("""
            <rml><head><title>Textures</title></head>
            <body><img src="red.tga" width="32" height="32"/></body></rml>
            """, "hud.rml").Show())
        {
            context.Update().Render();
            Assert.Contains("red.tga", ui.GetTextureSourceList());
            Assert.False(ui.ReleaseTexture("missing"));
            Assert.True(ui.ReleaseTexture("red.tga"));
            Assert.Equal(1, renderer.Releases);
            ui.ReleaseCompiledGeometry();
            context.Render();
            Assert.Equal(2, renderer.Loads);
            Assert.Equal(2, renderer.Draws);
            ui.ReleaseTextures();
            Assert.Equal(2, renderer.Releases);
        }
        Assert.Same(ui, ui.ReleaseRenderManagers());
    }

    private sealed class Textures : IRmlRenderer
    {
        public int Loads { get; private set; }
        public int Releases { get; private set; }
        public int Draws { get; private set; }
        public RmlTexture LoadTexture(string source) => new((nuint)(++Loads), 1, 1);
        public void ReleaseTexture(nuint handle) => Releases++;
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            if (texture != 0) Draws++;
        }
    }
}
