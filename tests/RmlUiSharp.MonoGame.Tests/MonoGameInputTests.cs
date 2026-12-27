using Microsoft.Xna.Framework.Input;
using RmlUiSharp.MonoGame;

namespace RmlUiSharp.MonoGame.Tests;

public class MonoGameInputTests
{
    [Theory]
    [InlineData(Keys.A, RmlKey.A)]
    [InlineData(Keys.Z, RmlKey.Z)]
    [InlineData(Keys.D9, RmlKey.D9)]
    [InlineData(Keys.NumPad9, RmlKey.NumPad9)]
    [InlineData(Keys.F12, RmlKey.F12)]
    [InlineData(Keys.Left, RmlKey.Left)]
    [InlineData(Keys.Back, RmlKey.Backspace)]
    public void MapsSupportedKeys(Keys input, RmlKey expected) => Assert.Equal(expected, MonoGameInput.MapKey(input));

    [Fact]
    public void IgnoresUnmappedKeys() => Assert.Null(MonoGameInput.MapKey(Keys.ChatPadGreen));

    [Fact]
    public void MapsModifierState()
    {
        var state = new KeyboardState(Keys.LeftShift, Keys.RightControl, Keys.LeftAlt, Keys.RightWindows);
        Assert.Equal(RmlModifiers.Shift | RmlModifiers.Control | RmlModifiers.Alt | RmlModifiers.Meta, MonoGameInput.Modifiers(state));
    }

    [Fact]
    public void ForwardsInputToARealContext()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("input", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><input id='field' /></body></rml>").Show();
        context.Update();
        document["field"].Focus();
        var input = new MonoGameInput(context);
        input.Update(default, default);
        input.Update(default, new KeyboardState(Keys.A));
        input.Update(default, default);
        input.TextInput("a");
        Assert.Equal("a", document["field"].Value);
        input.MouseLeave();
    }
}
