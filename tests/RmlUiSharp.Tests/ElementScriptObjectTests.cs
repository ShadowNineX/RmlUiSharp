using System.Runtime.CompilerServices;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementScriptObjectTests
{
    [Fact]
    public void ScriptAssociationIsSnapshottedAndRetainedUntilNativeRelease()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("script-association", 180, 90);
        WeakReference? weak = null;
        int reads = 0, releases = 0;
        ui.RegisterElementInstancer("script-probe", _ => new Behavior(() =>
        {
            var value = new object();
            weak = new(value);
            reads++;
            return value;
        }, () => releases++));
        ui.RegisterElementInstancer("script-empty", _ => new Behavior(() => null));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="host"><script-probe id="probe"/><script-empty id="empty"/></div></body></rml>
            """);
        var host = document["host"];
        var probe = document["probe"];
        Assert.Null(host.GetScriptObject());
        Assert.Null(document["empty"].GetScriptObject());
        var association = Assert.IsType<WeakReference>(weak);
        GC.Collect();
        AssertAssociated(probe, association);
        Assert.Equal(1, reads);

        var detached = host.RemoveChild(probe);
        Assert.Equal(0, releases);
        AssertAssociated(detached, association);
        detached.ReleaseDetached();
        Assert.Equal(1, releases);
        Assert.Throws<RmlException>(() => probe.GetScriptObject());
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(association.IsAlive);
    }

    [Fact]
    public void AThrowingAssociationGetterReleasesTheFailedBehaviorAndLeavesRegistrationUsable()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("script-failure", 180, 90);
        var thrown = new InvalidOperationException("Association failure.");
        var expected = new object();
        var fail = true;
        var releases = 0;
        ui.RegisterElementInstancer("script-probe", _ => new Behavior(() => fail ? throw thrown : expected,
            () =>
            {
                releases++;
                if (fail) throw new InvalidOperationException("Cleanup failure.");
            }));
        using var document = context.LoadDocumentFromMemory("<rml><body/></rml>");
        Assert.Same(thrown, Assert.Throws<InvalidOperationException>(() => document.CreateElement("script-probe")));
        Assert.Equal(1, releases);
        fail = false;
        var recovered = document.CreateElement("script-probe");
        Assert.Same(expected, recovered.GetScriptObject());
        recovered.ReleaseDetached();
        Assert.Equal(2, releases);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AssertAssociated(RmlElement element, WeakReference reference)
    {
        var value = element.GetScriptObject();
        Assert.NotNull(value);
        Assert.Same(reference.Target, value);
        Assert.Same(value, element.GetScriptObject());
    }

    private sealed class Behavior(Func<object?> association, Action? release = null) : IRmlCustomElement
    {
        public object? ScriptObject => association();
        public void OnRelease() => release?.Invoke();
    }
}
