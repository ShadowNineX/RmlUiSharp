namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class PluginDocumentIdentityTests
{
    private const string Markup = "<rml><head><title>Menu</title></head><body/></rml>";

    [Fact]
    public void DocumentIdentityDistinguishesIdenticalSnapshotsAndFollowsNativeEventOrder()
    {
        var plugin = new IdentityPlugin();
        using var ui = RmlUi.CreateBuilder().WithPlugin(plugin).Build();
        using var context = ui.CreateContext("lifecycle", 100, 100);
        using var load = context.Intercept("load", _ =>
        {
            plugin.Steps.Add("load event");
            return RmlEventPropagation.Continue;
        }, capture: true);
        using var unload = context.Intercept("unload", _ =>
        {
            plugin.Steps.Add("unload event");
            return RmlEventPropagation.Continue;
        }, capture: true);
        using var first = context.LoadDocumentFromMemory(Markup, "menu.rml");
        using var second = context.LoadDocumentFromMemory(Markup, "menu.rml");

        Assert.Equal(2, plugin.Loads.Count);
        Assert.Equal(plugin.Loads[0].Document, plugin.Loads[1].Document);
        var firstIdentity = plugin.Loads[0].Identity;
        var secondIdentity = plugin.Loads[1].Identity;
        Assert.True(firstIdentity.IsAvailable);
        Assert.True(firstIdentity.Matches(first));
        Assert.False(firstIdentity.Matches(second));
        Assert.False(firstIdentity.Matches(null));
        Assert.True(secondIdentity.Matches(second));
        Assert.NotEqual(firstIdentity, secondIdentity);
        Assert.False(default(RmlPluginDocumentIdentity).IsAvailable);

        plugin.Unloading = identity =>
        {
            Assert.True(identity.Matches(first));
            Assert.Throws<InvalidOperationException>(() => context.DocumentCount);
        };
        first.Close();
        Assert.Equal(firstIdentity, Assert.Single(plugin.Unloads).Identity);
        Assert.True(firstIdentity.Matches(first));
        Assert.Equal(new[] { "plugin load", "load event", "plugin load", "load event", "unload event", "plugin unload" },
            plugin.Steps);
        plugin.Unloading = null;

        context.Update();
        using var replacement = context.LoadDocumentFromMemory(Markup, "menu.rml");
        Assert.NotEqual(firstIdentity, plugin.Loads[^1].Identity);
        Assert.False(firstIdentity.Matches(replacement));
    }

    [Fact]
    public void LatePluginMatchesAClosingDocumentAndIdentityIsScopedToItsSession()
    {
        var plugin = new IdentityPlugin();
        RmlPluginDocumentIdentity original;
        using (var ui = RmlUi.Create())
        {
            using var context = ui.CreateContext("same", 100, 100);
            using var document = context.CreateDocument();
            using var registration = ui.RegisterPlugin(plugin);
            plugin.Unloading = identity => Assert.True(identity.Matches(document));
            ui.Dispose();

            Assert.Empty(plugin.Loads);
            original = Assert.Single(plugin.Unloads).Identity;
            Assert.True(original.IsAvailable);
            Assert.True(original.Matches(document));
        }

        var next = new IdentityPlugin();
        using var nextUi = RmlUi.CreateBuilder().WithPlugin(next).Build();
        using var nextContext = nextUi.CreateContext("same", 100, 100);
        using var replacement = nextContext.CreateDocument();
        var replacementIdentity = Assert.Single(next.Loads).Identity;
        Assert.True(replacementIdentity.Matches(replacement));
        Assert.False(original.Matches(replacement));
        Assert.NotEqual(original, replacementIdentity);
    }

    private sealed class IdentityPlugin : IRmlPlugin
    {
        public RmlPluginEvents Events => RmlPluginEvents.Document;
        public List<(RmlPluginDocument Document, RmlPluginDocumentIdentity Identity)> Loads { get; } = [];
        public List<(RmlPluginDocument Document, RmlPluginDocumentIdentity Identity)> Unloads { get; } = [];
        public List<string> Steps { get; } = [];
        public Action<RmlPluginDocumentIdentity>? Unloading { get; set; }

        public void OnDocumentLoad(RmlPluginDocument document, RmlPluginDocumentIdentity identity)
        {
            Steps.Add("plugin load");
            Loads.Add((document, identity));
        }

        public void OnDocumentUnload(RmlPluginDocument document, RmlPluginDocumentIdentity identity)
        {
            Steps.Add("plugin unload");
            Unloads.Add((document, identity));
            Unloading?.Invoke(identity);
        }
    }
}
