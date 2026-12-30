using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class HostInterfaceTests
{
    [Fact]
    public void FocusClipboardAndKeyboardCallbacksRoundTripUnicode()
    {
        var services = new InputServices();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(services).Build();
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "demo");
        using var context = ui.CreateContext("host-input", 320, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>body { font-family: demo; font-size: 16px; }</style></head>
            <body><input id="field" type="text" value="hello" /></body></rml>
            """).Show();
        context.Update();
        var input = document["field"];
        input.Focus().SelectAllText();
        context.KeyDown(RmlKey.C, RmlModifiers.Control);
        context.KeyUp(RmlKey.C, RmlModifiers.Control);
        Assert.Equal("hello", services.Copied);
        services.Paste = "飛行🦊";
        context.KeyDown(RmlKey.V, RmlModifiers.Control);
        context.KeyUp(RmlKey.V, RmlModifiers.Control);
        Assert.Equal("飛行🦊", input.Value);
        Assert.True(services.PasteCalls > 0);
        Assert.True(services.KeyboardActivations > 0);
        input.Blur();
        Assert.True(services.KeyboardDeactivations > 0);
    }

    [Fact]
    public void NullClipboardReturnFallsBackToTheLastCopiedValue()
    {
        var services = new InputServices();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(services).Build();
        using var context = ui.CreateContext("clipboard-fallback", 320, 160);
        using var document = context.LoadDocumentFromMemory("<rml><body><input id='field' type='text' value='copy me'/></body></rml>").Show();
        context.Update();
        var input = document["field"];
        input.Focus().SelectAllText();
        context.KeyDown(RmlKey.C, RmlModifiers.Control);
        context.KeyUp(RmlKey.C, RmlModifiers.Control);
        Assert.Equal("copy me", services.Copied);
        services.Paste = null;
        context.KeyDown(RmlKey.V, RmlModifiers.Control);
        context.KeyUp(RmlKey.V, RmlModifiers.Control);
        Assert.Equal("copy me", input.Value);
        Assert.True(services.PasteCalls > 0);
    }

    [Fact]
    public void ClipboardCutAndPasteDistinguishEmptyHostTextFromFallback()
    {
        var services = new InputServices();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(services).Build();
        using var context = ui.CreateContext("clipboard-cut", 320, 160);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><input id='field' type='text' value='L飛🦊éR'/></body></rml>").Show();
        context.Update();
        var input = document["field"];
        input.Focus().SetTextSelection(1, 4);

        context.KeyDown(RmlKey.X, RmlModifiers.Control);
        context.KeyUp(RmlKey.X, RmlModifiers.Control);
        Assert.Equal("飛🦊é", services.Copied);
        Assert.Equal("LR", input.Value);

        input.SetTextSelection(1, 1);
        services.Paste = "";
        context.KeyDown(RmlKey.V, RmlModifiers.Control);
        context.KeyUp(RmlKey.V, RmlModifiers.Control);
        Assert.Equal(1, services.PasteCalls);
        Assert.Equal("LR", input.Value);

        services.Paste = null;
        context.KeyDown(RmlKey.V, RmlModifiers.Control);
        context.KeyUp(RmlKey.V, RmlModifiers.Control);
        Assert.Equal(2, services.PasteCalls);
        Assert.Equal("L飛🦊éR", input.Value);
    }

    [Fact]
    public void KeyboardFocusTransferReportsAbsoluteCaretsAndDeactivatesInOrder()
    {
        var services = new InputServices();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(services).Build();
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "demo");
        using var context = ui.CreateContext("keyboard-focus", 320, 180);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
                body { margin: 0; font-family: demo; font-size: 16px; }
                input { position: absolute; width: 100px; height: 28px; line-height: 24px; }
                #first { left: 30px; top: 20px; }
                #second { left: 110px; top: 60px; }
            </style></head>
            <body><input id="first" type="text"/><input id="second" type="text"/></body></rml>
            """).Show();
        context.Update();
        Assert.Empty(services.KeyboardChanges);

        Assert.True(document["first"].TryFocus());
        var first = Assert.NotNull(Assert.Single(services.KeyboardChanges));
        Assert.InRange(first.Caret.X, 30f, 130f);
        Assert.InRange(first.Caret.Y, 20f, 48f);
        Assert.Equal(24f, first.LineHeight);

        var secondInput = document["second"];
        Assert.True(secondInput.TryFocus());
        Assert.Equal(3, services.KeyboardChanges.Count);
        Assert.Null(services.KeyboardChanges[1]);
        var second = Assert.NotNull(services.KeyboardChanges[2]);
        Assert.Equal(new Vector2(80, 40), second.Caret - first.Caret);
        Assert.Equal(first.LineHeight, second.LineHeight);

        secondInput.Blur();
        Assert.Equal(4, services.KeyboardChanges.Count);
        Assert.Null(services.KeyboardChanges[3]);
    }

    [Fact]
    public void TranslationExceptionIsPreservedAndLaterDocumentsStillLoad()
    {
        var services = new TranslationServices();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(services).Build();
        using var context = ui.CreateContext("translation-error", 320, 160);
        var error = Assert.Throws<InvalidOperationException>(() => context.LoadDocumentFromMemory("<rml><body>explode</body></rml>"));
        Assert.Same(services.Error, error);
        Assert.Equal(0, context.DocumentCount);
        using var next = context.LoadDocumentFromMemory("<rml><body><p id='ok'>ready</p></body></rml>");
        Assert.Equal("p", next["ok"].TagName);
    }

    [Fact]
    public void CallbackCannotReenterTheSessionAndTheOriginalErrorIsReported()
    {
        var services = new ReentrantServices();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(services).Build();
        services.Ui = ui;
        using var context = ui.CreateContext("callback-reentry", 320, 160);
        var error = Assert.Throws<InvalidOperationException>(() => context.LoadDocumentFromMemory("<rml><body>reenter</body></rml>"));
        Assert.Contains("re-enter", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, context.DocumentCount);
        using var next = context.LoadDocumentFromMemory("<rml><body><p id='ok'/></body></rml>");
        Assert.Equal("p", next["ok"].TagName);
    }

    [Fact]
    public void VirtualFileStreamsAreDisposedAfterReadFailureAndSessionRecovers()
    {
        var broken = new BrokenStream();
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path => path == "broken.rml" ? broken : null).Build();
        using var context = ui.CreateContext("file-error", 320, 160);
        var error = Assert.Throws<IOException>(() => context.LoadDocument("broken.rml"));
        Assert.Same(broken.Error, error);
        Assert.True(broken.Disposed);
        Assert.Equal(0, context.DocumentCount);
        using var next = context.LoadDocumentFromMemory("<rml><body><p id='ok'/></body></rml>");
        Assert.Equal("p", next["ok"].TagName);
    }

    [Fact]
    public void ForwardOnlyVirtualFileFailureDisposesOwnedStream()
    {
        var broken = new BrokenForwardStream();
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path => path == "forward.rml" ? broken : null).Build();
        using var context = ui.CreateContext("forward-file-error", 320, 160);
        Assert.Same(broken.Error, Assert.Throws<IOException>(() => context.LoadDocument("forward.rml")));
        Assert.True(broken.Disposed);
        Assert.Equal(0, context.DocumentCount);
    }

    [Fact]
    public void MouseMovementRequestsTheStyledCursor()
    {
        var services = new InputServices();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(services).Build();
        using var context = ui.CreateContext("host-cursor", 200, 120).EnableMouseCursor();
        using var doc = context.LoadDocumentFromMemory("<rml><body style='margin:0'><div style='display:block;width:100px;height:80px;cursor:pointer'/></body></rml>").Show();
        context.Update();
        context.MouseMove(20, 20);
        Assert.Contains("pointer", services.Cursors);
    }

    [Fact]
    public void MouseCursorToggleSuppressesNotificationsAndResumesAtTheCurrentHover()
    {
        var services = new InputServices();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(services).Build();
        using var context = ui.CreateContext("カーソル", 200, 120);
        var indexedContext = ui.GetContext(0);
        Assert.Same(context, indexedContext);
        Assert.Same(context, indexedContext.EnableMouseCursor());
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin:0; }
              div { display:block; width:100px; height:40px; }
              #upper { cursor:pointer; }
              #lower { cursor:crosshair; }
            </style></head><body><div id="upper"/><div id="lower"/></body></rml>
            """).Show();
        context.Update();
        context.MouseMove(20, 20);
        Assert.Equal("upper", context.HoverElement?.ElementId);
        Assert.Equal("pointer", services.Cursors[^1]);
        services.Cursors.Clear();

        Assert.Same(context, context.EnableMouseCursor(false));
        context.MouseMove(20, 60);
        context.Update();
        Assert.Equal("lower", context.HoverElement?.ElementId);
        Assert.Empty(services.Cursors);

        Assert.Same(context, context.EnableMouseCursor());
        Assert.Empty(services.Cursors);
        context.Update();
        Assert.Equal("crosshair", Assert.Single(services.Cursors));
        context.MouseMove(21, 60);
        Assert.Single(services.Cursors);
        context.MouseMove(20, 20);
        Assert.Equal(["crosshair", "pointer"], services.Cursors);
    }

    private sealed class InputServices : IRmlSystemInterface
    {
        public string? Copied { get; private set; }
        public string? Paste { get; set; }
        public int PasteCalls { get; private set; }
        public int KeyboardActivations => KeyboardChanges.Count(change => change is not null);
        public int KeyboardDeactivations => KeyboardChanges.Count(change => change is null);
        public List<(Vector2 Caret, float LineHeight)?> KeyboardChanges { get; } = [];
        public List<string> Cursors { get; } = [];
        public void SetClipboardText(string text) => Copied = text;
        public string? GetClipboardText() { PasteCalls++; return Paste; }
        public void ActivateKeyboard(Vector2 caret, float lineHeight) => KeyboardChanges.Add((caret, lineHeight));
        public void DeactivateKeyboard() => KeyboardChanges.Add(null);
        public void SetMouseCursor(string name) => Cursors.Add(name);
    }

    private sealed class TranslationServices : IRmlSystemInterface
    {
        public InvalidOperationException Error { get; } = new("translation failed");
        public (string Text, int Count)? TranslateString(string input) => input == "explode" ? throw Error : null;
    }

    private sealed class ReentrantServices : IRmlSystemInterface
    {
        public RmlUi? Ui { get; set; }
        public (string Text, int Count)? TranslateString(string input)
        {
            if (input == "reenter") _ = Ui!.ContextCount;
            return null;
        }
    }

    private sealed class BrokenStream : MemoryStream
    {
        public IOException Error { get; } = new("archive read failure");
        public bool Disposed { get; private set; }
        public BrokenStream() : base(new byte[64]) { }
        public override int Read(Span<byte> buffer) => throw Error;
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
    }

    private sealed class BrokenForwardStream : Stream
    {
        public IOException Error { get; } = new("forward read failure");
        public bool Disposed { get; private set; }
        public override bool CanRead => !Disposed;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw Error;
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
    }
}
