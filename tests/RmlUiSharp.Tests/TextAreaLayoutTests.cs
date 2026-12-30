namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class TextAreaLayoutTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangingValueAfterLayoutRefreshesNativeOverflowOnRender(bool useValueAttribute)
    {
        using var ui = RmlUi.CreateBuilder().WithRenderer(new Renderer()).Build();
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "deck");
        using var context = ui.CreateContext("textarea-render", 320, 200);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              textarea { display:block; width:80px; height:55px; font-family:deck; font-size:16px; line-height:18px; }
              scrollbarvertical { width:9px; }
            </style></head><body><textarea id="area"/></body></rml>
            """).Show();
        context.Update().Render();
        var area = document["area"];
        const string text = "alpha bravo charlie delta echo foxtrot golf hotel india juliet";
        if (useValueAttribute)
            area.SetAttribute("value", text);
        else
            area.SetValue(text);

        context.Update();
        Assert.Equal(text, area.Value);
        Assert.Equal(0f, area.GetScrollbarSize(RmlScrollbarOrientation.Vertical));

        context.Render();
        Assert.Equal(9f, area.GetScrollbarSize(RmlScrollbarOrientation.Vertical));
    }

    private sealed class Renderer : IRmlRenderer
    {
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
            System.Numerics.Vector2 translation, nuint texture) { }
    }
}
