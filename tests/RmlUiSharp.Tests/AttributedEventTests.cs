namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class AttributedEventTests
{
    [Fact]
    public void BindsTypedAndParameterlessHandlersToCurrentMatchesAndRoot()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("custom", true, true);
        using var context = ui.CreateContext("attributed", 300, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><button id='save' class='action'/><button id='other' class='action'/></body></rml>");
        var controller = new Controller();
        var binding = document.BindEvents(controller);
        document["save"].Click();
        document["other"].Click();
        Assert.Equal(2, controller.ActionCount);
        Assert.Equal(new[] { "save", "other" }, controller.Targets);
        document["save"].DispatchEvent("custom", "飛行");
        Assert.Equal("飛行", controller.Value);
        Assert.Equal("save", controller.RootTarget);
        document["save"].DispatchEvent("mouseover");
        document["save"].DispatchEvent("mouseout");
        Assert.Equal(2, controller.ParameterlessCalls);
        var later = document.Root.Append("button").SetAttribute("id", "later").SetClass("action");
        later.Click();
        Assert.Equal(2, controller.ActionCount);
        binding.Dispose();
        binding.Dispose();
        document["save"].Click();
        Assert.Equal(2, controller.ActionCount);
    }

    [Fact]
    public void InvalidHandlerAndMissingSelectorLeaveNoPartialSubscriptions()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("invalid-handlers", 300, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><button id='save'/></body></rml>");
        var missing = new MissingTarget();
        var missingError = Assert.Throws<InvalidOperationException>(() => document.BindEvents(missing));
        Assert.Contains("#missing", missingError.Message);
        document["save"].Click();
        Assert.Equal(0, missing.Calls);
        var invalid = Assert.Throws<InvalidOperationException>(() => document.BindEvents(new InvalidHandler()));
        Assert.Contains(nameof(InvalidHandler.Bad), invalid.Message);
        var staticError = Assert.Throws<InvalidOperationException>(() => document.BindEvents(new StaticHandler()));
        Assert.Contains(nameof(StaticHandler.Bad), staticError.Message);
        Assert.Throws<InvalidOperationException>(() => document.BindEvents(new WrongParameter()));
        Assert.Throws<InvalidOperationException>(() => document.BindEvents(new GenericHandler()));
        Assert.Throws<ArgumentException>(() => document.BindEvents(new EmptySelector()));
        Assert.Throws<ArgumentException>(() => document.BindEvents(new EmptyEvent()));
        Assert.Throws<ArgumentNullException>(() => document.BindEvents<Controller>(null!));
    }

    [Fact]
    public void BindingUsesDeclaredControllerTypeAndIsSafeAfterDocumentClose()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("event-lifetime", 300, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><button id='save'/></body></rml>");
        BaseController controller = new DerivedController();
        var binding = document.BindEvents(controller);
        document["save"].Click();
        Assert.Equal(1, controller.Calls);
        Assert.Equal(0, ((DerivedController)controller).DerivedCalls);
        document.Close();
        binding.Dispose();
        Assert.Throws<ObjectDisposedException>(() => document.BindEvents(controller));
    }

    private sealed class Controller
    {
        public int ActionCount { get; private set; }
        public List<string> Targets { get; } = [];
        public string Value { get; private set; } = "";
        public string RootTarget { get; private set; } = "";
        public int ParameterlessCalls { get; private set; }
        [RmlOn("click", ".action")]
        public void Clicked(RmlEvent e) { ActionCount++; Targets.Add(e.TargetId); }
        [RmlOn("custom", "#save")]
        public void Custom(RmlEvent e) => Value = e.Value;
        [RmlOn("custom")]
        public void Root(RmlEvent e) => RootTarget = e.TargetId;
        [RmlOn("mouseover", "#save")]
        [RmlOn("mouseout", "#save")]
        public void Both() => ParameterlessCalls++;
    }

    private sealed class MissingTarget
    {
        public int Calls { get; private set; }
        [RmlOn("click", "#save")] public void Valid() => Calls++;
        [RmlOn("click", "#missing")] public void Missing() { }
    }
    private sealed class InvalidHandler { [RmlOn("click", "#save")] public int Bad() => 0; }
    private sealed class StaticHandler { [RmlOn("click", "#save")] public static void Bad() { } }
    private sealed class WrongParameter { [RmlOn("click", "#save")] public void Bad(string value) { } }
    private sealed class GenericHandler { [RmlOn("click", "#save")] public void Bad<T>() { } }
    private sealed class EmptySelector { [RmlOn("click", " ")] public void Bad() { } }
    private sealed class EmptyEvent { [RmlOn("", "#save")] public void Bad() { } }
    private class BaseController
    {
        public int Calls { get; private set; }
        [RmlOn("click", "#save")] public void BaseClick() => Calls++;
    }
    private sealed class DerivedController : BaseController
    {
        public int DerivedCalls { get; private set; }
        [RmlOn("click", "#save")] public void DerivedClick() => DerivedCalls++;
    }
}
