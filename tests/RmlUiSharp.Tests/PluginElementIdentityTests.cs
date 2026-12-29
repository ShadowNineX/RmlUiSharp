namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class PluginElementIdentityTests
{
    [Fact]
    public void IdentityMatchesDetachedElementsAndSurvivesMetadataChangesAndDestruction()
    {
        var plugin = new IdentityPlugin();
        using var ui = RmlUi.CreateBuilder().WithPlugin(plugin).Build();
        using var context = ui.CreateContext("elements", 100, 100);
        using var document = context.CreateDocument();
        var first = document.CreateElement("span");
        var second = document.CreateElement("span");

        var firstCreated = plugin.Created[0];
        var secondCreated = plugin.Created[1];
        Assert.Equal(firstCreated.Element, secondCreated.Element);
        Assert.True(firstCreated.Identity.IsAvailable);
        Assert.True(firstCreated.Identity.Matches(first));
        Assert.False(firstCreated.Identity.Matches(second));
        Assert.False(firstCreated.Identity.Matches(null));
        Assert.NotEqual(firstCreated.Identity, secondCreated.Identity);

        plugin.Destroying = identity =>
        {
            Assert.True(identity.Matches(first));
            Assert.Throws<InvalidOperationException>(() => context.DocumentCount);
        };
        first.SetAttribute("id", "renamed");
        first.ReleaseDetached();

        var destroyed = Assert.Single(plugin.Destroyed);
        Assert.Equal("renamed", destroyed.Element.Id);
        Assert.Equal(firstCreated.Identity, destroyed.Identity);
        Assert.True(destroyed.Identity.Matches(first));

        plugin.Destroying = null;
        var replacement = document.CreateElement("span");
        Assert.NotEqual(firstCreated.Identity, plugin.Created[^1].Identity);
        Assert.False(firstCreated.Identity.Matches(replacement));
        Assert.True(secondCreated.Identity.Matches(second));
        second.ReleaseDetached();
        replacement.ReleaseDetached();
    }

    [Fact]
    public void LatePluginUsesKnownHandlesAndReportsAnUnobservedElementDuringShutdown()
    {
        var plugin = new IdentityPlugin();
        RmlPluginElementIdentity identity;
        using (var ui = RmlUi.Create())
        {
            using var context = ui.CreateContext("elements", 100, 100);
            using var document = context.LoadDocumentFromMemory(
                "<rml><body><span id='tracked'/><span id='unseen'/></body></rml>");
            var tracked = document["tracked"];
            using var registration = ui.RegisterPlugin(plugin);

            ui.Dispose();

            Assert.Empty(plugin.Created);
            Assert.Equal(2, plugin.Destroyed.Count);
            var known = Assert.Single(plugin.Destroyed, item => item.Element.Id == "tracked");
            var unseen = Assert.Single(plugin.Destroyed, item => item.Element.Id == "unseen");
            identity = known.Identity;
            Assert.True(identity.Matches(tracked));
            Assert.False(unseen.Identity.IsAvailable);
            Assert.False(unseen.Identity.Matches(tracked));
        }

        using var nextUi = RmlUi.Create();
        using var nextContext = nextUi.CreateContext("elements", 100, 100);
        using var nextDocument = nextContext.LoadDocumentFromMemory("<rml><body><span id='tracked'/></body></rml>");
        Assert.False(identity.Matches(nextDocument["tracked"]));
    }

    [Fact]
    public void LegacyAndPassivePluginsObserveElementsWithoutTrackingUnseenSiblings()
    {
        var legacy = new LegacyPlugin();
        var passive = new IdentityPlugin { TrackCreated = false };
        using var ui = RmlUi.CreateBuilder().WithPlugin(legacy).WithPlugin(passive).Build();
        Assert.Equal(1, passive.IdentityPreferenceReads);
        passive.TrackCreated = true;

        using var context = ui.CreateContext("passive", 100, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><span id='tracked'/><span id='unseen'/></body></rml>");
        Assert.Equal(2, passive.Created.Count);
        Assert.All(passive.Created, item => Assert.False(item.Identity.IsAvailable));
        Assert.Equal(new[] { "tracked", "unseen" }, legacy.Created.Select(item => item.Id));

        var tracked = document["tracked"];
        document.Close();
        context.Update();

        Assert.Equal(2, legacy.Destroyed.Count);
        Assert.Equal(2, passive.Destroyed.Count);
        var known = Assert.Single(passive.Destroyed, item => item.Element.Id == "tracked");
        var unseen = Assert.Single(passive.Destroyed, item => item.Element.Id == "unseen");
        Assert.True(known.Identity.Matches(tracked));
        Assert.False(unseen.Identity.IsAvailable);
        Assert.Equal(1, passive.IdentityPreferenceReads);
    }

    private sealed class LegacyPlugin : IRmlPlugin
    {
        public RmlPluginEvents Events => RmlPluginEvents.Element;
        public List<RmlPluginElement> Created { get; } = [];
        public List<RmlPluginElement> Destroyed { get; } = [];

        public void OnElementCreate(RmlPluginElement element)
        {
            if (element.TagName == "span")
                Created.Add(element);
        }

        public void OnElementDestroy(RmlPluginElement element)
        {
            if (element.TagName == "span")
                Destroyed.Add(element);
        }
    }

    private sealed class IdentityPlugin : IRmlPlugin
    {
        public RmlPluginEvents Events => RmlPluginEvents.Element;
        public bool TrackCreated { get; set; } = true;
        public int IdentityPreferenceReads { get; private set; }
        public bool TrackElementIdentity
        {
            get
            {
                IdentityPreferenceReads++;
                return TrackCreated;
            }
        }

        public List<(RmlPluginElement Element, RmlPluginElementIdentity Identity)> Created { get; } = [];
        public List<(RmlPluginElement Element, RmlPluginElementIdentity Identity)> Destroyed { get; } = [];
        public Action<RmlPluginElementIdentity>? Destroying { get; set; }

        public void OnElementCreate(RmlPluginElement element, RmlPluginElementIdentity identity)
        {
            if (element.TagName == "span")
                Created.Add((element, identity));
        }

        public void OnElementDestroy(RmlPluginElement element, RmlPluginElementIdentity identity)
        {
            if (element.TagName != "span") return;
            Destroyed.Add((element, identity));
            Destroying?.Invoke(identity);
        }
    }
}
