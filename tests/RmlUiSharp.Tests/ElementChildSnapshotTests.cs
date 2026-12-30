namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementChildSnapshotTests
{
    [Fact]
    public void SnapshotsDomAndRetainedChildrenInNativeOrderWithoutBorrowingThem()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("child-snapshots", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              #host { display:block; width:100px; height:80px; }
              scrollbarvertical { width:12px; }
            </style></head><body><div id="host"><span id="item"/></div></body></rml>
            """).Show();
        context.Update();
        var host = document["host"];
        var overlay = document.CreateElement("div").SetElementId("overlay");
        host.AppendChild(overlay, dom: false);
        host.EnableScrollbar(RmlScrollbarOrientation.Vertical, 100).UpdateScrollbarProperties();

        Assert.Equal(1, host.ChildCount);
        Assert.Equal(new RmlElementChildSnapshot("span", "item", true), host.GetChildSnapshot(0)!.Value);
        Assert.Null(host.GetChildSnapshot(-1, includeNonDom: true));
        Assert.Null(host.GetChildSnapshot(1));
        Assert.Null(host.GetChild(1));

        var total = host.GetChildCount(includeNonDom: true);
        var snapshots = Enumerable.Range(0, total)
            .Select(index => host.GetChildSnapshot(index, includeNonDom: true)!.Value)
            .ToArray();
        Assert.Equal(new RmlElementChildSnapshot("span", "item", true), snapshots[0]);
        Assert.Equal(new RmlElementChildSnapshot("div", "overlay", false), snapshots[1]);
        Assert.Contains(new RmlElementChildSnapshot("scrollbarvertical", "", false), snapshots);
        Assert.Null(host.GetChildSnapshot(total, includeNonDom: true));

        Assert.Null(host.GetChildView(-1, includeNonDom: true));
        Assert.Null(host.GetChildView(1));
        Assert.Null(host.GetChildView(total, includeNonDom: true));
        var overlayView = Assert.IsType<RmlElementChildView>(host.GetChildView(1, includeNonDom: true));
        overlay.SetAttribute("data-owner", "host").SetText("owned text");
        Assert.Equal("owned text", overlayView.TextContent);
        Assert.Equal("host", overlayView.GetAttributes()["data-owner"]);
        var text = Assert.IsType<RmlElementChildView>(overlayView.GetChildView(0));
        Assert.True(text.IsTextNode);
        Assert.Equal("owned text", text.TextContent);
        var scrollbarIndex = Array.FindIndex(snapshots, child => child.TagName == "scrollbarvertical");
        var scrollbar = Assert.IsType<RmlElementChildView>(host.GetChildView(scrollbarIndex, includeNonDom: true));
        Assert.Equal(12, scrollbar.GetComputedStyle().Width.Value);

        host.RemoveChild(overlay).ReleaseDetached();
        Assert.Throws<RmlException>(() => overlayView.TagName);
        Assert.Equal("scrollbarvertical", host.GetChildSnapshot(1, includeNonDom: true)?.TagName);
        Assert.Equal("scrollbarvertical", scrollbar.TagName);
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => scrollbar.TagName);
        Assert.Throws<ObjectDisposedException>(() => host.GetChildSnapshot(0));
        Assert.Equal("overlay", snapshots[1].ElementId);
    }
}
