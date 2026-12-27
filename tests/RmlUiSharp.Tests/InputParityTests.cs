using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class InputParityTests
{
    [Fact]
    public void TextInputDispatchesAsciiScalarsAndStringsWithoutSplittingSurrogatePairs()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("text-overloads", 100, 100);
        var delivered = new List<string>();
        using var listener = context.Subscribe("textinput", e => delivered.Add(Assert.IsType<string>(e.Parameters["text"])));
        context.TextInput((byte)'A');
        Assert.False(context.TextInput((byte)255));
        context.TextInput('é');
        context.TextInput(new Rune(0x1F98A));
        context.TextInput("日本語");
        Assert.Equal(["A", "é", "🦊", "日本語"], delivered);
        Assert.Throws<ArgumentOutOfRangeException>(() => context.TextInput('\uD800'));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.TextInput((byte)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.TextInput(default(Rune)));
    }

    [Fact]
    public void KeyValuesCoverTheUpstreamRangeAndCustomBoundary()
    {
        var values = Enum.GetValues<RmlKey>().Select(value => (int)value);
        Assert.Equal(Enumerable.Range(0, 178).Append(250), values);
        Assert.Equal(38, (int)RmlKey.Oem1);
        Assert.Equal(50, (int)RmlKey.Oem102);
        Assert.Equal(61, (int)RmlKey.NumPadEnter);
        Assert.Equal(68, (int)RmlKey.OemNecEqual);
        Assert.Equal(75, (int)RmlKey.Kana);
        Assert.Equal(85, (int)RmlKey.ModeChange);
        Assert.Equal(101, (int)RmlKey.LeftWindows);
        Assert.Equal(106, (int)RmlKey.Wake);
        Assert.Equal(130, (int)RmlKey.F24);
        Assert.Equal(137, (int)RmlKey.OemFjRoya);
        Assert.Equal(143, (int)RmlKey.RightAlt);
        Assert.Equal(161, (int)RmlKey.LaunchApp2);
        Assert.Equal(174, (int)RmlKey.OemClear);
        Assert.Equal(175, (int)RmlKey.LeftMeta);
        Assert.Equal(176, (int)RmlKey.RightMeta);
        Assert.Equal(177, (int)RmlKey.FirstCustomKey);
    }

    [Fact]
    public void ModifierAndMouseValuesMatchTheNativeContract()
    {
        Assert.Equal(1, (int)RmlModifiers.Control);
        Assert.Equal(2, (int)RmlModifiers.Shift);
        Assert.Equal(4, (int)RmlModifiers.Alt);
        Assert.Equal(8, (int)RmlModifiers.Meta);
        Assert.Equal(16, (int)RmlModifiers.CapsLock);
        Assert.Equal(32, (int)RmlModifiers.NumLock);
        Assert.Equal(64, (int)RmlModifiers.ScrollLock);
        Assert.Equal(0, (int)RmlMouseButton.Left);
        Assert.Equal(1, (int)RmlMouseButton.Right);
        Assert.Equal(2, (int)RmlMouseButton.Middle);
        Assert.Equal(3, (int)RmlMouseButton.Extra1);
        Assert.Equal(4, (int)RmlMouseButton.Extra2);
    }

    [Fact]
    public void CustomKeyAndButtonIndicesReachTheContext()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("input-parity", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><input id='field' style='width:80px;height:40px'/></body></rml>").Show();
        context.Update();
        document["field"].Focus();
        var keys = new List<RmlEvent>();
        var buttons = new List<RmlEvent>();
        document["field"].On("keydown", keys.Add).On("mousedown", buttons.Add);
        context.KeyDown((RmlKey)200, RmlModifiers.ScrollLock);
        context.KeyUp((RmlKey)200, RmlModifiers.ScrollLock);
        context.MouseMove(10, 10);
        context.MouseDown(17);
        context.MouseUp(17);
        Assert.Equal(200, Assert.Single(keys).Parameters["key_identifier"]);
        Assert.Equal(1, keys[0].Parameters["scroll_lock_key"]);
        Assert.Equal(17, Assert.Single(buttons).Parameters["button"]);
    }
}
