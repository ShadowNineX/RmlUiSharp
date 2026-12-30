using System.Numerics;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementLayoutTests
{
    private const string Markup = """
        <rml><head><style>
          body { margin:0; }
          #parent { display:block; position:relative; width:180px; height:120px; }
          #box { position:absolute; left:20px; top:15px; width:80px; height:40px;
                 padding:5px; border-width:2px; border-color:red; line-height:20px; z-index:7; overflow:hidden; }
          #content { display:block; width:160px; height:90px; }
          #moved { position:absolute; left:0; top:0; width:20px; height:20px;
                   transform-origin:0 0; transform:translate(10px, 15px); }
          #singular { position:absolute; left:0; top:0; width:20px; height:20px;
                      transform-origin:0 0; transform:scale(0); }
        </style></head><body><div id="parent"><div id="box"><div id="content"></div></div>
        <div id="moved"></div><div id="singular"></div><img id="image" src="test" /></div></body></rml>
        """;

    [Fact]
    public void LayoutReportsClientOffsetScrollAndComputedValues()
    {
        using var ui = RmlUi.CreateBuilder().WithRenderer(new ImageRenderer()).Build();
        using var context = ui.CreateContext("layout-snapshot", 240, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        var element = document["box"];
        var layout = element.Layout;
        Assert.Equal(60, Marshal.SizeOf<RmlElementLayout>());
        Assert.Equal(new RmlBounds(2, 2, 90, 50), layout.Client);
        Assert.Equal(new RmlBounds(20, 15, 94, 54), layout.Offset);
        Assert.True(layout.ScrollSize.X >= 160);
        Assert.True(layout.ScrollSize.Y >= 90);
        Assert.Equal(new Vector2(180, 120), layout.ContainingBlock);
        Assert.Equal(0, layout.Baseline);
        Assert.Equal(7, layout.ZIndex);
        Assert.Equal(20, layout.LineHeight);
        element.SetStyle("width", "60px");
        context.Update().Render();
        Assert.Equal(74, element.Layout.Offset.Width);
        Assert.Equal(94, layout.Offset.Width);
        var parent = document["parent"];
        var detached = parent.RemoveChild(element);
        Assert.Throws<RmlException>(() => detached.Layout);
        parent.AppendChild(detached);
        context.Update();
        Assert.Equal(74, detached.Layout.Offset.Width);
    }

    [Fact]
    public void LiveInspectionReadsDefaultAndUpdatedElementModesAndMetrics()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("layout-inspection", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="font-size:12px;line-height:1.5"><span id="probe"/></body></rml>
            """).Show();
        var element = document["probe"];
        context.Update();

        var initial = element.Layout;
        Assert.Equal((RmlDisplay.Inline, RmlFloat.None, RmlPosition.Static),
            (element.Display, element.Float, element.Position));
        Assert.Equal((18f, 0f), (initial.LineHeight, initial.ZIndex));

        element.SetStyle("display", "inline-flex").SetStyle("float", "right").SetStyle("position", "relative")
            .SetStyle("font-size", "20px").SetStyle("line-height", "1.25").SetStyle("z-index", "-3.5");
        context.Update();

        var updated = element.Layout;
        Assert.Equal((RmlDisplay.InlineFlex, RmlFloat.Right, RmlPosition.Relative),
            (element.Display, element.Float, element.Position));
        Assert.Equal((25f, -3.5f), (updated.LineHeight, updated.ZIndex));
        Assert.Equal((18f, 0f), (initial.LineHeight, initial.ZIndex));
    }

    [Fact]
    public void IntrinsicDimensionsAndProjectionFollowNativeElementBehavior()
    {
        using var ui = RmlUi.CreateBuilder().WithRenderer(new ImageRenderer()).Build();
        using var context = ui.CreateContext("layout-projection", 240, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        var box = document["box"];
        var image = document["image"];
        Assert.False(box.IsReplaced);
        Assert.False(box.TryGetIntrinsicDimensions(out var missing, out var missingRatio));
        Assert.Equal(Vector2.Zero, missing);
        Assert.Equal(0, missingRatio);
        Assert.True(image.IsReplaced);
        Assert.True(image.TryGetIntrinsicDimensions(out var size, out var ratio));
        Assert.Equal(new Vector2(24, 12), size);
        Assert.Equal(2, ratio);
        Assert.True(document["box"].TryProject(new Vector2(30, 25), out var unchanged));
        Assert.Equal(new Vector2(30, 25), unchanged);
        Assert.True(document["moved"].TryProject(new Vector2(30, 25), out var projected));
        Assert.Equal(20, projected.X, 3);
        Assert.Equal(10, projected.Y, 3);
        Assert.False(document["singular"].TryProject(new Vector2(30, 25), out var invalid));
        Assert.Equal(Vector2.Zero, invalid);
    }

    [Fact]
    public void LayoutOperationsRejectDisposedDocuments()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("layout-lifetime", 240, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var element = document["box"];
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => element.Layout);
        Assert.Throws<ObjectDisposedException>(() => element.TryGetIntrinsicDimensions(out _, out _));
        Assert.Throws<ObjectDisposedException>(() => element.TryProject(Vector2.Zero, out _));
    }

    private sealed class ImageRenderer : IRmlRenderer
    {
        public RmlTexture LoadTexture(string source) => new(1, 24, 12);
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
