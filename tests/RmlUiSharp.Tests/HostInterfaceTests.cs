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

    private sealed class InputServices : IRmlSystemInterface
    {
        public string? Copied { get; private set; }
        public string? Paste { get; set; }
        public int PasteCalls { get; private set; }
        public int KeyboardActivations { get; private set; }
        public int KeyboardDeactivations { get; private set; }
        public List<string> Cursors { get; } = [];
        public void SetClipboardText(string text) => Copied = text;
        public string? GetClipboardText() { PasteCalls++; return Paste; }
        public void ActivateKeyboard(Vector2 caret, float lineHeight) => KeyboardActivations++;
        public void DeactivateKeyboard() => KeyboardDeactivations++;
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
