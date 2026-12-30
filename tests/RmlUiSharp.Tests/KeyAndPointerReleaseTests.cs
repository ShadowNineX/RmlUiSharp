namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class KeyAndPointerReleaseTests
{
    [Fact]
    public void KeyUpDeliversTheNativeParametersAndReportsStoppedPropagation()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("key-release", 100, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><input id='first'/><input id='second'/></body></rml>").Show();
        context.Update();

        var target = document["second"];
        var releases = new List<RmlEvent>();
        document["first"].Focus();
        target.Focus();
        using (target.Intercept("keyup", ev =>
        {
            releases.Add(ev);
            return RmlEventPropagation.Stop;
        }))
        {
            Assert.False(context.KeyUp((RmlKey)200, RmlModifiers.ScrollLock));
            var released = Assert.Single(releases);
            Assert.Equal(200, released.GetParameter("key_identifier", -1));
            Assert.Equal(1, released.GetParameter("scroll_lock_key", 0));
        }

        Assert.True(context.KeyUp(RmlKey.A));
        Assert.Single(releases);
    }

    [Fact]
    public void PointerLeaveClearsHoverButReportsAnActivePressUntilMouseUp()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("pointer-leave-active", 100, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body style='margin:0'><button id='target' style='display:block;width:80px;height:40px'/></body></rml>").Show();
        context.Update();

        var target = document["target"];
        context.MouseMove(10, 10);
        Assert.Equal("target", context.HoverElement?.ElementId);
        Assert.True(context.IsMouseInteracting);

        context.MouseDown(RmlMouseButton.Left);
        Assert.True(target.HasPseudoClass("active"));
        Assert.False(context.MouseLeave());
        Assert.Null(context.HoverElement);
        Assert.True(context.IsMouseInteracting);
        Assert.True(target.HasPseudoClass("active"));

        context.MouseUp(RmlMouseButton.Left);
        Assert.False(context.IsMouseInteracting);
        Assert.False(target.HasPseudoClass("active"));
        Assert.True(context.MouseLeave());
    }
}
