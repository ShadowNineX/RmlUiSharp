using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class PluginTests
{
    private const string Markup = "<rml><head><title>Plugin title</title></head><body><div id='box'>hello</div></body></rml>";

    [Fact]
    public void BuilderPluginReceivesNativeLifecycleSnapshots()
    {
        var plugin = new RecordingPlugin();
        using (var ui = RmlUi.CreateBuilder().WithPlugin(plugin)
            .WithFileInterface(path => path == "plugin.rml" ? new MemoryStream(Encoding.UTF8.GetBytes(Markup)) : null).Build())
        {
            Assert.Equal(1, plugin.Initializations);
            using (var context = ui.CreateContext("plugin-host", 100, 100))
            {
                Assert.Contains("plugin-host", plugin.ContextsCreated);
                using (var model = context.CreateDataModel("menu"))
                    Assert.Contains(("plugin-host", "menu"), plugin.ModelsCreated);
                Assert.Contains(("plugin-host", "menu"), plugin.ModelsDestroyed);
                using (var document = context.LoadDocument("plugin.rml").Show())
                {
                    context.Update();
                    Assert.Contains(("plugin-host", "plugin.rml"), plugin.DocumentsOpened);
                    var loaded = Assert.Single(plugin.DocumentsLoaded);
                    Assert.Equal("plugin-host", loaded.ContextName);
                    Assert.Equal("plugin.rml", loaded.SourceUrl);
                    Assert.Equal("Plugin title", loaded.Title);
                    Assert.Contains(plugin.ElementsCreated, e => e.TagName == "div");
                }
                context.Update();
                Assert.Contains(plugin.DocumentsUnloaded, d => d.ContextName == "plugin-host" && d.Title == "Plugin title");
                Assert.Contains(plugin.ElementsDestroyed, e => e.TagName == "div" && e.Id == "box");
            }
            Assert.Contains("plugin-host", plugin.ContextsDestroyed);
        }
        Assert.Equal(1, plugin.Shutdowns);
        Assert.Equal("Plugin title", Assert.Single(plugin.DocumentsLoaded).Title);
    }

    [Fact]
    public void EventClassFilterExcludesOtherNotificationsButExplicitLifecycleStillRuns()
    {
        var plugin = new RecordingPlugin { Events = RmlPluginEvents.Document };
        using var ui = RmlUi.Create();
        var registration = ui.RegisterPlugin(plugin);
        Assert.Equal(1, plugin.Initializations);
        using (var context = ui.CreateContext("document-only", 100, 100))
        using (var model = context.CreateDataModel("menu"))
        using (var document = context.LoadDocumentFromMemory(Markup).Show())
            context.Update();
        Assert.NotEmpty(plugin.DocumentsLoaded);
        Assert.Empty(plugin.ContextsCreated);
        Assert.Empty(plugin.ContextsDestroyed);
        Assert.Empty(plugin.ElementsCreated);
        Assert.Empty(plugin.ElementsDestroyed);
        Assert.Empty(plugin.ModelsCreated);
        Assert.Empty(plugin.ModelsDestroyed);
        registration.Dispose();
        Assert.Equal(1, plugin.Shutdowns);
    }

    [Fact]
    public void ShutdownNotifiesOnlyBasicSubscribers()
    {
        var basic = new RecordingPlugin { Events = RmlPluginEvents.Basic };
        var documentOnly = new RecordingPlugin { Events = RmlPluginEvents.Document };
        using (var ui = RmlUi.CreateBuilder().WithPlugin(basic).WithPlugin(documentOnly).Build())
        {
            Assert.Equal(1, basic.Initializations);
            Assert.Equal(1, documentOnly.Initializations);
        }
        Assert.Equal(1, basic.Shutdowns);
        Assert.Equal(0, documentOnly.Shutdowns);
    }

    [Fact]
    public void DuplicateRegistrationAndStaleTokensCannotRemoveReregisteredPlugin()
    {
        var plugin = new RecordingPlugin();
        using var ui = RmlUi.Create();
        var first = ui.RegisterPlugin(plugin);
        Assert.Throws<InvalidOperationException>(() => ui.RegisterPlugin(plugin));
        Assert.True(ui.UnregisterPlugin(plugin));
        Assert.False(ui.UnregisterPlugin(plugin));
        Assert.Equal(1, plugin.Shutdowns);
        using var second = ui.RegisterPlugin(plugin);
        first.Dispose();
        first.Dispose();
        using (var context = ui.CreateContext("still-registered", 100, 100))
            Assert.Contains("still-registered", plugin.ContextsCreated);
        Assert.Equal(2, plugin.Initializations);
        second.Dispose();
        Assert.Equal(2, plugin.Shutdowns);
        Assert.False(ui.UnregisterPlugin(plugin));
    }

    [Fact]
    public void InitializationFailureRollsBackRegistrationAndBuilderSession()
    {
        var plugin = new RecordingPlugin { Fail = "initialize" };
        Assert.Same(plugin.Error, Assert.Throws<InvalidOperationException>(() => RmlUi.CreateBuilder().WithPlugin(plugin).Build()));
        using var ui = RmlUi.Create();
        plugin.Fail = "initialize";
        Assert.Same(plugin.Error, Assert.Throws<InvalidOperationException>(() => ui.RegisterPlugin(plugin)));
        Assert.False(ui.UnregisterPlugin(plugin));
        using var registration = ui.RegisterPlugin(plugin);
        using var context = ui.CreateContext("after-init-error", 100, 100);
        Assert.Contains("after-init-error", plugin.ContextsCreated);
    }

    [Theory]
    [InlineData("context")]
    [InlineData("document")]
    [InlineData("model")]
    public void CreationCallbackFailureRollsBackAndSessionRemainsUsable(string failure)
    {
        var plugin = new RecordingPlugin();
        using var ui = RmlUi.CreateBuilder().WithPlugin(plugin).Build();
        if (failure == "context")
        {
            plugin.Fail = failure;
            Assert.Same(plugin.Error, Assert.Throws<InvalidOperationException>(() => ui.CreateContext("failed", 100, 100)));
            Assert.Null(ui.GetContext("failed"));
        }
        using var context = ui.CreateContext("healthy", 100, 100);
        if (failure == "document")
        {
            plugin.Fail = failure;
            Assert.Same(plugin.Error, Assert.Throws<InvalidOperationException>(() => context.LoadDocumentFromMemory(Markup)));
            Assert.Equal(0, context.DocumentCount);
        }
        if (failure == "model")
        {
            plugin.Fail = failure;
            Assert.Same(plugin.Error, Assert.Throws<InvalidOperationException>(() => context.CreateDataModel("failed")));
            using var retry = context.CreateDataModel("failed");
        }
        using var next = context.LoadDocumentFromMemory(Markup);
        Assert.Equal("div", next["box"].TagName);
    }

    [Fact]
    public void ShutdownExceptionPropagatesAndSessionCanRestart()
    {
        var plugin = new RecordingPlugin { Fail = "shutdown" };
        var ui = RmlUi.CreateBuilder().WithPlugin(plugin).Build();
        Assert.Same(plugin.Error, Assert.Throws<InvalidOperationException>(ui.Dispose));
        using var next = RmlUi.Create();
        using var context = next.CreateContext("after-shutdown-error", 100, 100);
    }

    [Fact]
    public void PluginCallbacksCannotReenterTheSession()
    {
        var plugin = new RecordingPlugin();
        using var ui = RmlUi.CreateBuilder().WithPlugin(plugin).Build();
        plugin.CreatingContext = () => ui.CreateContext("nested", 10, 10);
        var error = Assert.Throws<InvalidOperationException>(() => ui.CreateContext("outer", 100, 100));
        Assert.Contains("re-enter", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(ui.GetContext("outer"));
        plugin.CreatingContext = null;
        using var context = ui.CreateContext("recovered", 100, 100);
    }

    [Fact]
    public void RegistrationValidatesEventGroupsAndDoesNotKeepFailedRemovalsActive()
    {
        var plugin = new RecordingPlugin();
        var builder = RmlUi.CreateBuilder().WithPlugin(plugin);
        Assert.Throws<InvalidOperationException>(() => builder.WithPlugin(plugin));
        Assert.Throws<ArgumentNullException>(() => builder.WithPlugin(null!));
        using var ui = builder.Build();
        Assert.Throws<ArgumentNullException>(() => ui.RegisterPlugin(null!));
        Assert.Throws<ArgumentNullException>(() => ui.UnregisterPlugin(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.RegisterPlugin(new RecordingPlugin { Events = (RmlPluginEvents)16 }));
        plugin.Fail = "shutdown";
        Assert.Same(plugin.Error, Assert.Throws<InvalidOperationException>(() => ui.UnregisterPlugin(plugin)));
        Assert.False(ui.UnregisterPlugin(plugin));
        var empty = ui.RegisterPlugin(new EmptyPlugin());
        var registration = ui.RegisterPlugin(plugin);
        using (var context = ui.CreateContext("after-removal", 32, 32))
        using (var model = context.CreateDataModel("model"))
        using (var document = context.LoadDocumentFromMemory(Markup))
            context.Update();
        ui.Dispose();
        registration.Dispose();
        empty.Dispose();
        Assert.Equal(2, plugin.Shutdowns);
    }

    [Fact]
    public void OpenNotificationRequiresAnOpenedStreamAndBlankDocumentsSkipIt()
    {
        var plugin = new RecordingPlugin { Events = RmlPluginEvents.Document };
        using var ui = RmlUi.CreateBuilder().WithFileInterface(_ => null).WithPlugin(plugin).Build();
        using var context = ui.CreateContext("open", 32, 32);
        Assert.Throws<RmlException>(() => context.LoadDocument("missing.rml"));
        Assert.Empty(plugin.DocumentsOpened);
        plugin.Fail = "document";
        Assert.Same(plugin.Error, Assert.Throws<InvalidOperationException>(() => context.CreateDocument()));
        Assert.Equal(0, context.DocumentCount);
        Assert.Empty(plugin.DocumentsOpened);
        using var doc = context.LoadDocumentFromMemory(Markup, "memory.rml");
        Assert.Equal(("open", "memory.rml"), Assert.Single(plugin.DocumentsOpened));
    }

    [Fact]
    public void FailedElementCallbacksReleaseDetachedRootsAndRethrowTheOriginalError()
    {
        var plugin = new RecordingPlugin();
        using var ui = RmlUi.CreateBuilder().WithPlugin(plugin).Build();
        using var context = ui.CreateContext("factory-rollback", 64, 64);
        using var document = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var text = document.CreateTextNode("clone source");
        Func<RmlElement>[] factories =
        [
            () => document.Root.InstanceElement("div", "pilot"),
            () => document.CreateElement("p"),
            () => document.CreateTextNode("hello"),
            text.Clone
        ];
        foreach (var create in factories)
        {
            plugin.ElementsDestroyed.Clear();
            plugin.Fail = "element";
            Assert.Same(plugin.Error, Assert.Throws<InvalidOperationException>(() => create()));
            Assert.Equal(plugin.ElementsCreated[^1], Assert.Single(plugin.ElementsDestroyed));
        }

        text.ReleaseDetached();
        var healthy = document.CreateElement("span");
        Assert.True(healthy.IsDetached);
        healthy.ReleaseDetached();
    }

    [Fact]
    public void NativeModelRemovalCompletesBeforeReportingADestroyCallbackFailure()
    {
        var plugin = new RecordingPlugin { Events = RmlPluginEvents.DataModel };
        using var ui = RmlUi.CreateBuilder().WithPlugin(plugin).Build();
        using var context = ui.CreateContext("native-model-destroy-callback", 100, 50);
        using var previous = context.CreateDataModel("shared").Bind("title", "Previous");
        var previousVariable = previous.Variable("title");
        var failure = new FormatException("Model teardown failed");
        plugin.DestroyingModel = (contextName, name) =>
        {
            Assert.Equal(context.Name, contextName);
            Assert.Equal("shared", name);
            Assert.Throws<InvalidOperationException>(() => context.RemoveNativeDataModel(name));
            Assert.Throws<InvalidOperationException>(() => context.CreateDataModel(name));
            throw failure;
        };

        Assert.Same(failure, Assert.Throws<FormatException>(() => context.RemoveNativeDataModel("shared")));
        plugin.DestroyingModel = null;
        Assert.Equal((context.Name, "shared"), Assert.Single(plugin.ModelsDestroyed));
        Assert.True(previous.IsDisposed);
        Assert.Null(context.GetDataModel("shared"));
        Assert.Empty(context.GetDataModelNames());
        Assert.False(context.RemoveNativeDataModel("shared"));
        Assert.Throws<ObjectDisposedException>(() => previousVariable.TryGetValue(out _));

        using var replacement = context.CreateDataModel("shared").Bind("title", "Replacement");
        previous.Dispose();
        Assert.Same(replacement, context.GetDataModel("shared"));
        Assert.Equal("Replacement", replacement.GetString("title"));
    }

    private sealed class EmptyPlugin : IRmlPlugin;

    private sealed class RecordingPlugin : IRmlPlugin
    {
        public RmlPluginEvents Events { get; init; } = RmlPluginEvents.All;
        public string? Fail { get; set; }
        public InvalidOperationException Error { get; } = new("plugin callback failed");
        public Action? CreatingContext { get; set; }
        public Action<string, string>? DestroyingModel { get; set; }
        public int Initializations { get; private set; }
        public int Shutdowns { get; private set; }
        public List<string> ContextsCreated { get; } = [];
        public List<string> ContextsDestroyed { get; } = [];
        public List<(string Context, string Path)> DocumentsOpened { get; } = [];
        public List<RmlPluginDocument> DocumentsLoaded { get; } = [];
        public List<RmlPluginDocument> DocumentsUnloaded { get; } = [];
        public List<RmlPluginElement> ElementsCreated { get; } = [];
        public List<RmlPluginElement> ElementsDestroyed { get; } = [];
        public List<(string Context, string Name)> ModelsCreated { get; } = [];
        public List<(string Context, string Name)> ModelsDestroyed { get; } = [];

        private void MaybeFail(string callback)
        {
            if (Fail != callback) return;
            Fail = null;
            throw Error;
        }

        public void OnInitialize() { Initializations++; MaybeFail("initialize"); }
        public void OnShutdown() { Shutdowns++; MaybeFail("shutdown"); }
        public void OnContextCreate(string contextName) { ContextsCreated.Add(contextName); MaybeFail("context"); CreatingContext?.Invoke(); }
        public void OnContextDestroy(string contextName) => ContextsDestroyed.Add(contextName);
        public void OnDocumentOpen(string contextName, string path) => DocumentsOpened.Add((contextName, path));
        public void OnDocumentLoad(RmlPluginDocument document) { DocumentsLoaded.Add(document); MaybeFail("document"); }
        public void OnDocumentUnload(RmlPluginDocument document) => DocumentsUnloaded.Add(document);
        public void OnElementCreate(RmlPluginElement element) { ElementsCreated.Add(element); MaybeFail("element"); }
        public void OnElementDestroy(RmlPluginElement element) => ElementsDestroyed.Add(element);
        public void OnDataModelCreate(string contextName, string name) { ModelsCreated.Add((contextName, name)); MaybeFail("model"); }
        public void OnDataModelDestroy(string contextName, string name)
        {
            ModelsDestroyed.Add((contextName, name));
            DestroyingModel?.Invoke(contextName, name);
        }
    }
}
