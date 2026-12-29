namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DataModelTests
{
    [Fact]
    public void ScalarBindingsUpdateRmlAndEnforceTypes()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("data", 320, 240);
        using var model = context.CreateDataModel("view")
            .Bind("title", "Tails")
            .Bind("score", 12.5)
            .Bind("enabled", true);
        Assert.Equal("view", model.Name);
        Assert.Throws<RmlException>(() => context.CreateDataModel("view"));
        Assert.Throws<RmlException>(() => model.Bind("title", "duplicate"));
        Assert.Throws<RmlException>(() => model.GetNumber("title"));
        Assert.Throws<RmlException>(() => model.Set("unknown", false));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Set("score", double.NaN));
        Assert.Throws<ArgumentException>(() => model.Bind("bad\0name", "value"));
        Exception? threadError = null;
        var thread = new Thread(() => threadError = Record.Exception(() => model.GetString("title")));
        thread.Start();
        thread.Join();
        Assert.IsType<InvalidOperationException>(threadError);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="view"><p id="output">{{title}} {{score}}</p><div id="conditional" data-if="enabled">yes</div></body></rml>
            """).Show();
        context.Update();
        Assert.Contains("Tails", document["output"].InnerRml);
        Assert.Contains("12.5", document["output"].InnerRml);
        Assert.NotNull(document.GetById("conditional"));
        model.Set("title", "Miles").Set("score", 42).Set("enabled", false);
        Assert.True(model.IsDirty("title"));
        context.Update();
        Assert.Contains("Miles", document["output"].InnerRml);
        Assert.Contains("42", document["output"].InnerRml);
        Assert.False(document["conditional"].IsVisible);
        Assert.Equal("Miles", model.GetString("title"));
        Assert.Equal(42, model.GetNumber("score"));
        Assert.False(model.GetBoolean("enabled"));
        model.DirtyAll();
        Assert.True(model.IsDirty("title"));
        context.Update();
        Assert.False(model.IsDirty("title"));
    }

    [Fact]
    public void OptInReadsMissingVariablesSilentlyAndRefreshesAfterBindingAndDirtying()
    {
        var logger = new RecordingLogger();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        using var context = ui.CreateContext("data", 320, 240);
        using var registrar = context.CreateDataModel("registrar")
            .RegisterTransform("decorate", values => $"[{values[0]}]");
        using var model = context.CreateDataModel("late", allowMissingVariables: true).Bind("known", "ready");

        Assert.Same(model, context.GetDataModel("late"));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="late">
                <p id="known">{{known | decorate}}</p>
                <p id="output">{{late_value}}</p>
            </body></rml>
            """).Show();
        context.Update();

        Assert.Equal("[ready]", document["known"].TextContent);
        Assert.Equal("", document["output"].TextContent);
        Assert.DoesNotContain(logger.Messages, entry =>
            entry.Type == RmlLogType.Warning && entry.Message.Contains("late_value", StringComparison.Ordinal));

        model.Bind("late_value", "resolved");
        context.Update();
        Assert.Equal("", document["output"].TextContent);

        model.DirtyVariable("late_value");
        context.Update();
        Assert.Equal("resolved", document["output"].TextContent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultAndExplicitFalseWarnAndDoNotRefreshRejectedViews(bool useExplicitOption)
    {
        var logger = new RecordingLogger();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        using var context = ui.CreateContext("data", 320, 240);
        using var model = useExplicitOption
            ? context.CreateDataModel("late", allowMissingVariables: false)
            : context.CreateDataModel("late");
        using var document = context.LoadDocumentFromMemory(LateBindingDocument).Show();
        context.Update();

        Assert.Contains((RmlLogType.Warning, "Could not find variable name 'late_value' in data model."), logger.Messages);
        model.Bind("late_value", "resolved").DirtyVariable("late_value");
        context.Update();
        Assert.DoesNotContain("resolved", document["output"].TextContent);

        using var reloaded = context.LoadDocumentFromMemory(LateBindingDocument).Show();
        context.Update();
        Assert.Equal("resolved", reloaded["output"].TextContent);
    }

    [Fact]
    public void OptInStillRequiresCreatingTheModelBeforeLoadingTheDocument()
    {
        var logger = new RecordingLogger();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        using var context = ui.CreateContext("data", 320, 240);
        using var document = context.LoadDocumentFromMemory(LateBindingDocument).Show();

        Assert.Contains(logger.Messages, entry =>
            entry.Type == RmlLogType.Error &&
            entry.Message.StartsWith("Could not locate data model 'late' in element ", StringComparison.Ordinal));

        using var model = context.CreateDataModel("late", allowMissingVariables: true)
            .Bind("late_value", "resolved").DirtyVariable("late_value");
        context.Update();
        Assert.DoesNotContain("resolved", document["output"].TextContent);
    }

    private const string LateBindingDocument = "<rml><body data-model='late'><p id='output'>{{late_value}}</p></body></rml>";

    private sealed class RecordingLogger : IRmlSystemInterface
    {
        public List<(RmlLogType Type, string Message)> Messages { get; } = [];

        public bool? LogMessage(RmlLogType type, string message)
        {
            Messages.Add((type, message));
            return true;
        }
    }

    [Fact]
    public void ControlInputUpdatesBoundValueAndRemovalInvalidatesOwner()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("two-way", 320, 240);
        var model = context.CreateDataModel("form").Bind("text", "a");
        using var doc = context.LoadDocumentFromMemory("<rml><body data-model='form'><input id='field' type='text' data-value='text'/></body></rml>").Show();
        context.Update();
        doc["field"].Focus();
        context.TextInput("b");
        Assert.Contains("b", model.GetString("text"));
        model.Dispose();
        Assert.True(model.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => model.GetString("text"));
        model.Dispose();
        using var replacement = context.CreateDataModel("form").Bind("text", "fresh");
        Assert.Equal("fresh", replacement.GetString("text"));
        context.Dispose();
        Assert.True(replacement.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => replacement.GetString("text"));
    }
}
