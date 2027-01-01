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
        Assert.Throws<EncoderFallbackException>(() => context.TextInput("x\uD800"));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.TextInput((byte)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.TextInput(default(Rune)));
        Assert.Equal(["A", "é", "🦊", "日本語"], delivered);
    }

    [Fact]
    public void InvalidCommittedTextLeavesSelectionIntactAndDispatchesNoEvent()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("invalid-text-selection", 200, 80);
        using var document = context.LoadDocumentFromMemory("<rml><body><input id='field' type='text' value='OK'/></body></rml>").Show();
        var field = document["field"];
        context.Update();
        field.Focus().SelectAllText();
        var selection = field.TextSelection;
        Assert.Equal("OK", selection.Text);
        var delivered = new List<string>();
        using var listener = field.Subscribe("textinput", e => delivered.Add(Assert.IsType<string>(e.Parameters["text"])));

        Assert.Throws<EncoderFallbackException>(() => context.TextInput("\uD800"));
        Assert.Throws<EncoderFallbackException>(() => field.SetValue("x\uD800"));
        Assert.Equal("OK", field.Value);
        Assert.Equal(selection, field.TextSelection);
        Assert.Empty(delivered);

        context.TextInput("\U0001F680\uFFFD");
        Assert.Equal("\U0001F680\uFFFD", field.Value);
        Assert.Equal(["\U0001F680\uFFFD"], delivered);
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

    [Fact]
    public void TouchBatchDispatchesOrderedPointerEventsAndReleasesBothIdentifiers()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("touch-batch", 240, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0">
              <div id="first" style="position:absolute;left:0;top:0;width:60px;height:60px"></div>
              <div id="second" style="position:absolute;left:100px;top:0;width:60px;height:60px"></div>
            </body></rml>
            """).Show();
        context.Update();

        var events = new List<(string Type, string? Target, int Button, int X, int Y, int Shift, int Control)>();
        void Record(RmlEvent e) => events.Add((e.Type, e.TargetId,
            Assert.IsType<int>(e.Parameters["button"]), Assert.IsType<int>(e.Parameters["mouse_x"]),
            Assert.IsType<int>(e.Parameters["mouse_y"]), Assert.IsType<int>(e.Parameters["shift_key"]),
            Assert.IsType<int>(e.Parameters["ctrl_key"])));
        using var down = context.Subscribe("mousedown", Record);
        using var up = context.Subscribe("mouseup", Record);

        var first = new RmlTouch(17, 15.75f, 20.25f);
        var second = new RmlTouch(nuint.MaxValue, 115.25f, 25.75f);
        Assert.False(context.TouchStart([first, second], RmlModifiers.Shift));
        Assert.False(context.TouchEnd([first], RmlModifiers.Control));
        Assert.False(context.TouchCancel([second]));
        Assert.Equal([
            ("mousedown", "first", 0, 15, 20, 1, 0),
            ("mousedown", "second", 0, 115, 25, 1, 0),
            ("mouseup", "first", 0, 15, 20, 0, 1),
            // Cancel releases the shared mouse button at its current position with no modifiers.
            ("mouseup", "first", 0, 15, 20, 0, 0),
        ], events);

        Assert.True(context.TouchMove([first, second]));
        Assert.True(context.TouchEnd([first, second]));
        Assert.False(context.TouchCancel([first, second]));
        Assert.Equal(4, events.Count);
        Assert.False(context.TouchStart([first, second]));
        Assert.Equal(6, events.Count);
        Assert.False(context.TouchCancel([first, second]));
    }

    [Fact]
    public void TouchCoordinatesAreValidatedAcrossTheWholeBatchBeforeDispatch()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("touch-limits", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0">
              <div id="hit" style="position:absolute;left:0;top:0;width:80px;height:60px"></div>
            </body></rml>
            """).Show();
        context.Update();
        var events = new List<RmlEvent>();
        using var down = context.Subscribe("mousedown", events.Add);
        var normal = new RmlTouch(1, 15, 20);
        var highOverflow = (float)int.MaxValue;
        var lowOverflow = float.BitDecrement(int.MinValue);
        var acceptedEdges = new RmlTouch(2, float.BitDecrement(highOverflow), int.MinValue);

        // The rejected second point proves that both endpoints passed validation without
        // forwarding the extreme coordinates to native hit testing.
        var tooHigh = Assert.Throws<ArgumentOutOfRangeException>("touches",
            () => context.TouchStart([acceptedEdges, new(3, highOverflow, 0)]));
        Assert.Equal(highOverflow, Assert.IsType<float>(tooHigh.ActualValue));
        var tooLow = Assert.Throws<ArgumentOutOfRangeException>("touches",
            () => context.TouchStart([normal, new(3, 0, lowOverflow)]));
        Assert.Equal(lowOverflow, Assert.IsType<float>(tooLow.ActualValue));
        Assert.Throws<ArgumentOutOfRangeException>("touches", () => context.TouchMove([new(1, highOverflow, 0)]));
        Assert.Throws<ArgumentOutOfRangeException>("touches", () => context.TouchEnd([new(1, 0, lowOverflow)]));
        Assert.Throws<ArgumentOutOfRangeException>("touches", () => context.TouchCancel([new(1, 0, lowOverflow)]));
        Assert.Empty(events);

        Assert.False(context.TouchStart([normal]));
        Assert.Equal("hit", Assert.Single(events).TargetId);
        Assert.False(context.TouchCancel([normal]));
    }
}
