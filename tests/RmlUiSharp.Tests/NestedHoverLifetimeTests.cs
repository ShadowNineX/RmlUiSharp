namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class NestedHoverLifetimeTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DetachingNestedDocumentClearsHoveredElementAndDispatchesMouseout(bool removeWrapper)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nested-hover", 120, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body style='margin: 0; width: 120px; height: 100px'/></rml>").Show();
        var wrapper = document.Root.Append("div").SetAttribute("id", "wrapper").SetAttribute(
            "style", "position: absolute; left: 10px; top: 10px; width: 60px; height: 60px");
        var nested = wrapper.Append("body").SetAttribute("id", "nested").SetAttribute(
            "style", "position: absolute; left: 0; top: 0; width: 40px; height: 40px");
        var target = removeWrapper
            ? nested.Append("div").SetAttribute("id", "leaf").SetAttribute("style", "width: 20px; height: 20px")
            : nested;
        var exits = new List<string>();
        using var listener = target.Subscribe("mouseout", e => exits.Add(e.TargetId));
        context.Update();
        if (removeWrapper)
            target.SetBox(new(new(20, 20))).SetOffset(new(12, 12), offsetParent: null);

        var bounds = target.Bounds;
        Assert.True(bounds.Width > 0 && bounds.Height > 0);
        context.MouseMove((int)(bounds.X + bounds.Width / 2), (int)(bounds.Y + bounds.Height / 2));
        var targetId = target.ElementId;
        Assert.Equal(targetId, context.HoverTarget.Element?.ElementId);

        var detached = removeWrapper ? document.Root.RemoveChild(wrapper) : wrapper.RemoveChild(nested);
        try
        {
            ui.DispatchEvents();
            Assert.Equal(removeWrapper ? "wrapper" : "nested", detached.ElementId);
            Assert.Equal(targetId, target.ElementId);
            Assert.Null(context.HoverElement);
            Assert.Equal(default(RmlContextElement), context.HoverTarget);
            Assert.Equal(targetId, Assert.Single(exits));

            context.MouseLeave();
            Assert.Single(exits);
        }
        finally
        {
            // The retained subtree remains safe to inspect until native hover has also been reset.
            context.MouseLeave();
            detached.ReleaseDetached();
        }
    }
}
