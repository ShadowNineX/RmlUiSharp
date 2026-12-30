using System.Runtime.InteropServices;

namespace RmlUiSharp.Tests;

// RmlUi has a single global registry, so all tests share a nonparallel collection.
[Collection("RmlUi")]
public sealed class SessionTests
{
    [Fact]
    public void SessionOwnsContextsAndRejectsCrossThreadAccess()
    {
        using var ui = RmlUi.Create();
        Assert.Equal("6.3", ui.Version);
        Assert.Throws<InvalidOperationException>(RmlUi.Create);
        using var context = ui.CreateContext("main", 800, 600);
        Assert.Throws<RmlException>(() => ui.CreateContext("main", 1, 1));
        Exception? error = null;
        var thread = new Thread(() => error = Record.Exception(() => context.Update()));
        thread.Start();
        thread.Join();
        Assert.IsType<InvalidOperationException>(error);
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => context.Update());
        using var next = RmlUi.Create();
        Assert.Equal("6.3", next.Version);
    }

    [Fact]
    public void BuildReturnsTheConfiguredSession()
    {
        RmlUi? configured = null;
        using var ui = RmlUi.CreateBuilder().Build(session =>
        {
            configured = session;
            session.CreateContext("startup", 120, 80);
        });

        Assert.Same(configured, ui);
        Assert.NotNull(ui.GetContext("startup"));
    }

    [Fact]
    public void BuildDisposesTheSessionWhenARequiredFontCannotBeLoaded()
    {
        const string fontPath = "assets/required.ttf";
        var requests = new List<string>();
        var builder = RmlUi.CreateBuilder().WithFileInterface(path =>
        {
            requests.Add(path);
            return null;
        });

        var error = Assert.Throws<RmlException>(() => builder.Build(ui => ui.LoadFont(fontPath)));

        Assert.Contains(fontPath, error.Message, StringComparison.Ordinal);
        Assert.Contains(fontPath, requests);
        using var next = RmlUi.Create();
        using var context = next.CreateContext("after-font-error", 100, 100);
    }

    [Fact]
    public void BuildPreservesBothConfigurationAndDisposalErrors()
    {
        var configurationError = new InvalidOperationException("Configuration failed.");
        var disposalError = new InvalidOperationException("Plugin shutdown failed.");
        var builder = RmlUi.CreateBuilder().WithPlugin(new FailingShutdownPlugin(disposalError));

        var error = Assert.Throws<AggregateException>(() => builder.Build(_ => throw configurationError));

        Assert.Collection(error.InnerExceptions,
            first => Assert.Same(configurationError, first),
            second => Assert.Same(disposalError, second));
        using var next = RmlUi.Create();
        using var context = next.CreateContext("after-startup-and-shutdown-errors", 100, 100);
    }

    [Fact]
    public void DocumentSupportsUtf8SelectorsStylesAndPlainText()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("界面", 640, 480).Resize(400, 300).SetScale(1.25f);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><title>测试</title></head>
            <body><div id="box"><p class="item"/><p class="item"/></div></body></rml>
            """).Show();
        Assert.Equal("测试", document.Title);
        document.Title = "Airship 🚀";
        Assert.Equal("Airship 🚀", document.Title);
        var box = document["box"];
        Assert.Equal("div", box.TagName);
        Assert.Equal("box", box.ElementId);
        Assert.Equal(2, box.QueryAll("p.item").Count);
        Assert.Null(document.Query(".missing"));
        Assert.Throws<KeyNotFoundException>(() => document["missing"]);
        box.SetClass("active").SetStyle("display", "block").SetStyle("width", "84px").SetStyle("height", "30px")
            .SetAttribute("data-label", "東京 🦊");
        Assert.True(box.HasClass("active"));
        Assert.Equal("東京 🦊", document.Query("#box.active")?.GetAttribute("data-label"));
        context.Update();
        Assert.Equal(84, box.Bounds.Width);
        Assert.Equal("84px", box.GetStyle("width"));
        Assert.Throws<RmlException>(() => box.SetStyle("no-such-property", "3px"));
        Assert.Throws<ArgumentException>(() => box.SetText("a\0b"));
        Assert.Null(box.RemoveAttribute("data-label").GetAttribute("data-label"));
        box.SetText("<span id='injected'>unsafe & literal</span>");
        Assert.Null(document.GetById("injected"));
        Assert.Contains("literal", box.InnerRml);
        box.Append("input").SetAttribute("id", "field").SetValue("Tést");
        Assert.Equal("Tést", document["field"].Value);
        Assert.False(document.Hide().IsVisible);
        Assert.True(document.Show().IsVisible);
    }

    [Fact]
    public void RemovedElementsNeverAliasNewElementsAndOwnerDisposalCascades()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("main", 320, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='parent'><p id='child'/></div></body></rml>");
        var child = document["child"];
        document["parent"].SetInnerRml("<p id='child' />");
        var replacement = document["child"];
        Assert.Throws<RmlException>(() => child.SetText("stale"));
        replacement.SetText("valid");
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => replacement.Focus());
        context.Update();
        context.Dispose();
        Assert.Throws<ObjectDisposedException>(() => context.LoadDocumentFromMemory("<rml/>"));
    }

    [Fact]
    public void InputAndClickDeliverEventsAfterNativeDispatchAndAllowMutation()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("input", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><div id="hit" style="display:block;width:100px;height:80px"/></body></rml>
            """).Show();
        var hit = document["hit"];
        List<RmlEvent> received = [];
        using var subscription = hit.Subscribe("click", e =>
        {
            received.Add(e);
            hit.SetClass("clicked");
        });
        context.Update();
        context.MouseMove(20, 20);
        context.MouseDown();
        context.MouseUp();
        Assert.Equal("hit", Assert.Single(received).TargetId);
        Assert.True(hit.HasClass("clicked"));
        hit.Click();
        subscription.Dispose();
        hit.Click();
        Assert.Equal(2, received.Count);
        Assert.All(received, e => Assert.Equal("click", e.Type));
    }

    [Fact]
    public void FileLoadingAndErrorRecovery()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "<rml><body><div id='loaded'/></body></rml>");
            using var ui = RmlUi.Create();
            using var context = ui.CreateContext("files", 300, 240);
            Assert.Throws<RmlException>(() => context.LoadFile(path + ".missing"));
            using var doc = context.LoadFile(path);
            Assert.Equal("loaded", doc["loaded"].ElementId);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void NativeLayoutMatchesManagedVertex()
    {
        Assert.Equal(4, Marshal.SizeOf<RmlColor>());
        Assert.Equal(20, Marshal.SizeOf<RmlVertex>());
        Assert.Equal(IntPtr.Size == 8 ? 24 : 16, Marshal.SizeOf<RmlFontEffect>());
        Assert.Equal((nint)(IntPtr.Size + 8), Marshal.OffsetOf<RmlFontEffect>("_hasUniqueTexture"));
    }

    private sealed class FailingShutdownPlugin(Exception error) : IRmlPlugin
    {
        public void OnShutdown() => throw error;
    }
}
