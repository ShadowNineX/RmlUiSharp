using Microsoft.Xna.Framework.Input;
using RmlUiSharp.MonoGame;

namespace RmlUiSharp.MonoGame.Tests;

[Collection("RmlUi")]
public sealed class InputParityTests
{
    [Theory]
    [InlineData(Keys.F13, RmlKey.F13)]
    [InlineData(Keys.F24, RmlKey.F24)]
    [InlineData(Keys.OemSemicolon, RmlKey.Oem1)]
    [InlineData(Keys.OemTilde, RmlKey.Oem3)]
    [InlineData(Keys.OemBackslash, RmlKey.Oem102)]
    [InlineData(Keys.Multiply, RmlKey.Multiply)]
    [InlineData(Keys.Divide, RmlKey.Divide)]
    [InlineData(Keys.LeftWindows, RmlKey.LeftMeta)]
    [InlineData(Keys.RightWindows, RmlKey.RightMeta)]
    [InlineData(Keys.BrowserBack, RmlKey.BrowserBack)]
    [InlineData(Keys.VolumeUp, RmlKey.VolumeUp)]
    [InlineData(Keys.MediaPreviousTrack, RmlKey.MediaPreviousTrack)]
    [InlineData(Keys.SelectMedia, RmlKey.LaunchMediaSelect)]
    [InlineData(Keys.ImeConvert, RmlKey.Convert)]
    [InlineData(Keys.Kanji, RmlKey.Kanji)]
    [InlineData(Keys.OemClear, RmlKey.OemClear)]
    public void MapsSupportedKeys(Keys key, RmlKey expected) => Assert.Equal(expected, MonoGameInput.MapKey(key));

    [Fact]
    public void ReportsLockStatesAlongsidePressedModifiers()
    {
        var keyboard = new KeyboardState([Keys.LeftShift, Keys.RightWindows], true, true);
        Assert.Equal(RmlModifiers.Shift | RmlModifiers.Meta | RmlModifiers.CapsLock | RmlModifiers.NumLock,
            MonoGameInput.Modifiers(keyboard));
        Assert.Equal(RmlModifiers.Shift | RmlModifiers.Meta | RmlModifiers.CapsLock | RmlModifiers.NumLock | RmlModifiers.ScrollLock,
            MonoGameInput.Modifiers(keyboard, true));
    }

    [Fact]
    public void ForwardsBothExtraButtonTransitions()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("extra-buttons", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body style='margin:0'><div id='target' style='display:block;width:80px;height:80px'/></body></rml>").Show();
        context.Update();
        var down = new List<RmlEvent>();
        var up = new List<RmlEvent>();
        document["target"].On("mousedown", down.Add).On("mouseup", up.Add);
        var input = new MonoGameInput(context);
        input.Update(new MouseState(10, 10, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released), default);
        input.Update(new MouseState(10, 10, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Pressed, ButtonState.Pressed), default, true);
        input.Update(new MouseState(10, 10, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released), default);
        Assert.Equal([3, 4], down.Select(e => e.Parameters["button"]));
        Assert.Equal([3, 4], up.Select(e => e.Parameters["button"]));
        Assert.All(down, e => Assert.Equal(1, e.Parameters["scroll_lock_key"]));
        Assert.All(up, e => Assert.Equal(0, e.Parameters["scroll_lock_key"]));
    }
}
