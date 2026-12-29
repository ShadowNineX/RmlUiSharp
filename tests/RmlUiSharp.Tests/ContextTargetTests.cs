namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ContextTargetTests
{
    [Fact]
    public void FocusHoverAndHitTestDistinguishTheRootFromNoTarget()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("empty", 100, 100);
        context.Update();
        var root = context.RootElement;

        Assert.Same(root, context.FocusTarget.ContextRoot);
        Assert.Null(context.FocusTarget.Element);
        Assert.Null(context.FocusElement);
        Assert.Equal(default(RmlContextElement), context.HoverTarget);
        Assert.Same(root, context.HitTest(new(5, 5)).ContextRoot);
        Assert.Null(context.GetElementAtPoint(new(5, 5)));
        Assert.Equal(default(RmlContextElement), context.HitTest(new(-5, -5)));

        context.MouseMove(5, 5);
        Assert.Same(root, context.HoverTarget.ContextRoot);
        Assert.Null(context.HoverElement);
        context.MouseLeave();
        Assert.Equal(default(RmlContextElement), context.HoverTarget);
    }

    [Fact]
    public void DocumentTargetsAndSubtreeFiltersUseNativeHitTesting()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("document", 100, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body style='margin: 0'><input id='field' style='width: 80px; height: 40px'/></body></rml>").Show();
        context.Update();
        document["field"].Focus();
        context.MouseMove(10, 10);

        Assert.Equal("field", context.FocusTarget.Element?.ElementId);
        Assert.Null(context.FocusTarget.ContextRoot);
        Assert.Equal("field", context.HoverTarget.Element?.ElementId);
        Assert.Null(context.HoverTarget.ContextRoot);
        Assert.Equal("field", context.HitTest(new(10, 10), searchRoot: document.Root).Element?.ElementId);
        Assert.Same(context.RootElement, context.HitTest(new(10, 10), ignoreElement: document.Root).ContextRoot);
        Assert.Equal(default(RmlContextElement),
            context.HitTest(new(10, 10), ignoreElement: document.Root, searchRoot: document["field"]));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.HitTest(new(float.NaN, 0)));

        context.Dispose();
        Assert.Throws<ObjectDisposedException>(() => context.FocusTarget);
        Assert.Throws<ObjectDisposedException>(() => context.HoverTarget);
        Assert.Throws<ObjectDisposedException>(() => context.HitTest(default));
    }

    [Fact]
    public void NestedBodyTargetAndFiltersUseTheContainingLoadedDocument()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nested-hit", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body id='outer'/></rml>").Show();
        var nested = document.Root.Append("body").SetAttribute("id", "nested");
        context.Update();
        nested.SetBox(new(new(40, 40))).SetOffset(new(10, 10), offsetParent: null);

        var target = context.HitTest(new(15, 15), searchRoot: nested);
        var hit = Assert.IsType<RmlElement>(target.Element);
        Assert.Equal("nested", hit.ElementId);
        Assert.Null(target.ContextRoot);
        Assert.Same(context.RootElement, context.HitTest(new(15, 15), ignoreElement: document.Root).ContextRoot);
        Assert.Equal(default(RmlContextElement), context.HitTest(new(15, 15), ignoreElement: nested, searchRoot: nested));
        Assert.Throws<RmlException>(() => context.GetElementAtPoint(new(15, 15), searchRoot: nested));

        document.Close();
        Assert.Throws<ObjectDisposedException>(() => hit.ElementId);
    }
}
