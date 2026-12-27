namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class AdditionalCoverageTests
{
    [Fact]
    public void EventHandlersCanDispatchNestedEventsAndUnsubscribeQueuedListeners()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("outer", true, true);
        ui.RegisterEventType("inner", true, true);
        using var context = ui.CreateContext("event-queue", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
        var target = document["target"];
        var received = new List<string>();
        IDisposable? second = null;
        using var first = target.Subscribe("outer", _ =>
        {
            received.Add("outer");
            second!.Dispose();
            target.DispatchEvent("inner", "nested");
        });
        second = target.Subscribe("outer", _ => received.Add("cancelled"));
        using var inner = target.Subscribe("inner", e => received.Add(e.Value));
        Assert.True(target.DispatchEvent("outer"));
        Assert.Equal(new[] { "outer", "nested" }, received);
        second.Dispose();
    }

    [Fact]
    public void CustomFontLoadFailurePreservesExceptionAndAllowsRetry()
    {
        var engine = new RetryFont();
        using (var ui = RmlUi.CreateBuilder().WithFontEngine(engine).Build())
        {
            var bytes = new byte[] { 1, 2, 3 };
            Assert.Same(engine.Error, Assert.Throws<IOException>(() => ui.LoadFont(bytes, "custom")));
            ui.LoadFont(bytes, "custom");
            Assert.Equal(2, engine.Loads);
            Assert.Equal(bytes, engine.LastBytes);
            ui.ReleaseFontResources();
            Assert.True(engine.Releases > 0);
        }
        Assert.Equal(1, engine.Shutdowns);
    }

    private sealed class RetryFont : IRmlFontEngine
    {
        public IOException Error { get; } = new("font source failed");
        public int Loads { get; private set; }
        public int Releases { get; private set; }
        public int Shutdowns { get; private set; }
        public byte[] LastBytes { get; private set; } = [];
        public bool LoadFontFace(RmlFontSource source, ReadOnlySpan<byte> data)
        {
            if (++Loads == 1) throw Error;
            LastBytes = data.ToArray();
            return true;
        }
        public void ReleaseFontResources() => Releases++;
        public void Shutdown() => Shutdowns++;
        public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size) => 0;
        public RmlFontMetrics GetMetrics(nuint face) => default;
        public int MeasureText(in RmlTextRun run, int previousCharacter) => 0;
        public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes) => 0;
    }
}
