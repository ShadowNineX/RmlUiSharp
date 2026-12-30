namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DispatcherSummaryTests
{
    [Fact]
    public void DispatcherSummaryReflectsOnlyCurrentlyAttachedNativeListeners()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("dispatcher-summary", 120, 80);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><div id='target'><span id='child'/></div></body></rml>");
        var target = document["target"];
        var child = document["child"];
        const string firstType = "diagnostic-first";
        const string secondType = "diagnostic-second";
        ui.RegisterEventType(firstType, interruptible: true, bubbles: true);
        ui.RegisterEventType(secondType, interruptible: true, bubbles: true);

        Assert.Empty(target.DispatcherSummary);
        using var bubble = target.Subscribe(firstType, _ => { });
        using (target.Subscribe(firstType, _ => { }, capture: true))
        {
            using (target.Subscribe(secondType, _ => { }))
            {
                Assert.Contains("diagnostic-first (2)", target.DispatcherSummary);
                Assert.Contains("diagnostic-second (1)", target.DispatcherSummary);
                Assert.Empty(child.DispatcherSummary);
            }

            Assert.DoesNotContain(secondType, target.DispatcherSummary);
            Assert.Contains("diagnostic-first (2)", target.DispatcherSummary);
        }

        Assert.Contains("diagnostic-first (1)", target.DispatcherSummary);
        bubble.Dispose();
        Assert.Empty(target.DispatcherSummary);
    }
}
