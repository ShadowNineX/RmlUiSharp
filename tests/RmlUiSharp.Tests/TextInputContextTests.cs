namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class TextInputContextTests
{
    private const string Markup = """
        <rml><body><input id="first" type="text" value="A🦊éZ" style="width: 120px; height: 24px" />
        <input id="second" type="text" value="second" style="width: 120px; height: 24px" /></body></rml>
        """;

    [Fact]
    public void FocusReusesInputContextAndDocumentCloseDestroysIt()
    {
        var handler = new RecordingHandler();
        using var ui = RmlUi.CreateBuilder().WithTextInputHandler(handler).Build();
        using var context = ui.CreateContext("ime-lifetime", 320, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Same(handler, ui.TextInputHandler);
        Assert.Same(handler, context.TextInputHandler);

        document["first"].Focus();
        var first = Assert.Single(handler.Activated);
        Assert.True(first.IsActive);
        Assert.False(first.IsDestroyed);
        Assert.NotNull(first.BoundingBox);

        document["second"].Focus();
        Assert.Same(first, Assert.Single(handler.Deactivated));
        Assert.False(first.IsActive);
        var second = handler.Activated[1];
        Assert.NotSame(first, second);
        Assert.True(second.IsActive);
        document["first"].Focus();
        Assert.Same(first, handler.Activated[2]);
        Assert.Same(second, handler.Deactivated[1]);

        document.Close();
        context.Update();
        Assert.Contains(first, handler.Destroyed);
        Assert.Contains(second, handler.Destroyed);
        Assert.Equal(2, handler.Destroyed.Count);
        Assert.True(first.IsDestroyed);
        Assert.False(first.IsActive);
        Assert.Throws<ObjectDisposedException>(() => first.SelectionRange);
        Assert.Throws<ObjectDisposedException>(() => first.BoundingBox);
        Assert.Throws<ObjectDisposedException>(() => first.SetSelectionRange(0, 0));
        Assert.Throws<ObjectDisposedException>(() => first.SetCursorPosition(0));
        Assert.Throws<ObjectDisposedException>(() => first.SetText("x", 0, 0));
        Assert.Throws<ObjectDisposedException>(() => first.SetCompositionRange(0, 0));
        Assert.Throws<ObjectDisposedException>(() => first.CommitComposition("x"));
    }

    [Fact]
    public void ContextHandlerOverridesSessionAndNullFallsBack()
    {
        var global = new RecordingHandler();
        var local = new RecordingHandler();
        using var ui = RmlUi.CreateBuilder().WithTextInputHandler(global).Build();
        using var overridden = ui.CreateContext("ime-local", 320, 160, textInputHandler: local);
        using var fallback = ui.CreateContext("ime-global", 320, 160, textInputHandler: null);
        using var localDocument = overridden.LoadDocumentFromMemory(Markup).Show();
        using var globalDocument = fallback.LoadDocumentFromMemory(Markup).Show();
        overridden.Update();
        fallback.Update();
        Assert.Same(local, overridden.TextInputHandler);
        Assert.Same(global, fallback.TextInputHandler);
        localDocument["first"].Focus();
        globalDocument["first"].Focus();
        var localInput = Assert.Single(local.Activated);
        var globalInput = Assert.Single(global.Activated);
        Assert.NotSame(localInput, globalInput);
        Assert.Empty(local.Destroyed);
        localDocument.Close();
        overridden.Update();
        Assert.Same(localInput, Assert.Single(local.Destroyed));
        Assert.False(globalInput.IsDestroyed);
        Assert.Empty(global.Destroyed);
    }

    [Fact]
    public void ContextOnlyHandlerSurvivesDetachmentUntilContextDisposal()
    {
        var handler = new RecordingHandler();
        using var ui = RmlUi.Create();
        var context = ui.CreateContext("ime-detached", 320, 160, textInputHandler: handler);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='host'><input id='field' type='text'/></div></body></rml>").Show();
        context.Update();
        Assert.Null(ui.TextInputHandler);
        Assert.Same(handler, context.TextInputHandler);
        var field = document["field"];
        field.Focus();
        var input = Assert.Single(handler.Activated);
        var detached = document["host"].RemoveChild(field);
        Assert.True(detached.IsDetached);
        Assert.False(input.IsDestroyed);
        context.Dispose();
        Assert.True(input.IsDestroyed);
        Assert.Same(input, Assert.Single(handler.Destroyed));
        Assert.Throws<ObjectDisposedException>(() => input.SetCursorPosition(0));
    }

    [Fact]
    public void SessionShutdownDestroysAnActiveEditor()
    {
        var handler = new RecordingHandler();
        var ui = RmlUi.CreateBuilder().WithTextInputHandler(handler).Build();
        var context = ui.CreateContext("ime-shutdown", 320, 160);
        var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        document["first"].Focus();
        var input = Assert.Single(handler.Activated);
        Assert.True(input.IsActive);
        ui.Dispose();
        Assert.True(input.IsDestroyed);
        Assert.False(input.IsActive);
        Assert.Same(input, Assert.Single(handler.Destroyed));
        Assert.Throws<ObjectDisposedException>(() => input.SetCursorPosition(0));
    }

    [Fact]
    public void EditsUseUnicodeScalarOffsetsAndCompositionRange()
    {
        var handler = new RecordingHandler();
        using var ui = RmlUi.CreateBuilder().WithTextInputHandler(handler).Build();
        using var context = ui.CreateContext("ime-unicode", 320, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        var element = document["first"];
        element.Focus();
        var input = Assert.Single(handler.Activated);

        Assert.Same(input, input.SetSelectionRange(1, 3));
        Assert.Equal((1, 3), input.SelectionRange);
        Assert.Same(input, input.SetCursorPosition(2));
        Assert.Equal((2, 2), input.SelectionRange);
        Assert.Same(input, input.SetText("新🦊", 1, 3));
        Assert.Equal("A新🦊Z", element.Value);
        Assert.Same(input, input.SetCompositionRange(0, 0));
        Assert.Same(input, input.CommitComposition("ignored"));
        Assert.Equal("A新🦊Z", element.Value);
        Assert.Same(input, input.SetCompositionRange(1, 3));
        Assert.Same(input, input.CommitComposition("界"));
        Assert.Equal("A界Z", element.Value);
    }

    [Fact]
    public void InvalidRangesAndEmbeddedNulAreRejected()
    {
        var handler = new RecordingHandler();
        using var ui = RmlUi.CreateBuilder().WithTextInputHandler(handler).Build();
        using var context = ui.CreateContext("ime-validation", 320, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        document["first"].Focus();
        var input = Assert.Single(handler.Activated);

        Assert.Throws<ArgumentOutOfRangeException>(() => input.SetSelectionRange(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => input.SetSelectionRange(2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => input.SetCursorPosition(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => input.SetText("x", -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => input.SetText("x", 2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => input.SetCompositionRange(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => input.SetCompositionRange(2, 1));
        Assert.Throws<ArgumentException>(() => input.SetText("x\0y", 0, 0));
        Assert.Throws<ArgumentException>(() => input.CommitComposition("x\0y"));
        Assert.Equal("A🦊éZ", document["first"].Value);
    }

    [Fact]
    public void HandlerExceptionIsPropagatedAndSessionRemainsUsable()
    {
        var handler = new RecordingHandler();
        var expected = new InvalidOperationException("IME activation failed");
        handler.Activating = _ => throw expected;
        using var ui = RmlUi.CreateBuilder().WithTextInputHandler(handler).Build();
        using var context = ui.CreateContext("ime-exception", 320, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => document["first"].Focus()));
        handler.Activating = null;
        document["first"].Blur();
        document["first"].Focus();
        Assert.Same(handler.Activated[0], handler.Activated[1]);
    }

    [Fact]
    public void HandlerCannotReenterTheNativeSession()
    {
        var handler = new RecordingHandler();
        using var ui = RmlUi.CreateBuilder().WithTextInputHandler(handler).Build();
        using var context = ui.CreateContext("ime-reentry", 320, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        handler.Activating = _ => context.Update();
        var error = Assert.Throws<InvalidOperationException>(() => document["first"].Focus());
        Assert.Contains("re-enter", error.Message, StringComparison.OrdinalIgnoreCase);
        handler.Activating = null;
        context.Update();
    }

    private sealed class RecordingHandler : IRmlTextInputHandler
    {
        public List<RmlTextInputContext> Activated { get; } = [];
        public List<RmlTextInputContext> Deactivated { get; } = [];
        public List<RmlTextInputContext> Destroyed { get; } = [];
        public Action<RmlTextInputContext>? Activating { get; set; }

        public void OnActivate(RmlTextInputContext input)
        {
            Activated.Add(input);
            Activating?.Invoke(input);
        }

        public void OnDeactivate(RmlTextInputContext input) => Deactivated.Add(input);
        public void OnDestroy(RmlTextInputContext input) => Destroyed.Add(input);
    }
}
