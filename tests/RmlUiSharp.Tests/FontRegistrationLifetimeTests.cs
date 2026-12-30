namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class FontRegistrationLifetimeTests
{
    [Fact]
    public void VirtualPathAndCopiedMemoryFontsSurviveResourceRelease()
    {
        const string path = "virtual/fonts/lato.ttf";
        const string text = "AV";
        const int size = 24;
        var source = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"));
        var opened = new List<MemoryStream>();
        using var ui = RmlUi.CreateBuilder().WithFileInterface(request =>
        {
            Assert.Equal(path, request);
            var file = new MemoryStream(source, writable: false);
            opened.Add(file);
            return file;
        }).Build();

        Assert.Throws<RmlException>(() => ui.LoadFont(path, faceIndex: 1));
        Assert.False(Assert.Single(opened).CanRead);
        Assert.False(ui.TryMeasureText(text, "LatoLatin", size, out _));
        Assert.Same(ui, ui.LoadFont(path, weight: RmlFontWeight.Bold));
        Assert.Equal(2, opened.Count);
        Assert.All(opened, file => Assert.False(file.CanRead));
        Assert.True(ui.TryMeasureText(text, "LatoLatin", size, out var fromFile, weight: RmlFontWeight.Bold));

        const RmlFontWeight weight = (RmlFontWeight)625;
        Assert.Same(ui, ui.LoadFont(source.AsSpan(), "memory-labels", RmlFontStyle.Italic, weight, fallback: true));
        Array.Clear(source);
        Assert.True(ui.TryMeasureText(text, "memory-labels", size, out var fromMemory, RmlFontStyle.Italic, weight));
        Assert.Equal(fromFile, fromMemory);
        Assert.True(fromMemory.Advance > 0);

        ui.ReleaseFontResources();
        Assert.True(ui.TryMeasureText(text, "LatoLatin", size, out var fileAgain, weight: RmlFontWeight.Bold));
        Assert.True(ui.TryMeasureText(text, "memory-labels", size, out var memoryAgain, RmlFontStyle.Italic, weight));
        Assert.Equal(fromFile, fileAgain);
        Assert.Equal(fromMemory, memoryAgain);
        Assert.Equal(2, opened.Count);
    }
}
