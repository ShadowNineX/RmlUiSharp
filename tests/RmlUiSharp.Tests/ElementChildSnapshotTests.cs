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
        host.EnableScrollbar(RmlScrollbarOrientation.Vertical, 100);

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

        host.RemoveChild(overlay).ReleaseDetached();
        Assert.Equal("scrollbarvertical", host.GetChildSnapshot(1, includeNonDom: true)?.TagName);
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => host.GetChildSnapshot(0));
        Assert.Equal("overlay", snapshots[1].ElementId);
    }
}
