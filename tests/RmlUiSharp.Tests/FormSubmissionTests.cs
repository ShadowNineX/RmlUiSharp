namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class FormSubmissionTests
{
    [Fact]
    public void TypedCheckedStateDrivesNativeChangesAndFormSubmission()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("form-checked", 320, 240);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body>
              <form id="local">
                <input id="first" type="radio" name="route" value="first" checked="checked"/>
                <input id="second" type="radio" name="route" value="second"/>
                <input id="box" type="checkbox" name="extra" value="yes"/>
                <input id="text" type="text"/>
              </form>
              <form id="foreign">
                <input id="peer" type="radio" name="route" value="peer" checked="checked"/>
              </form>
            </body></rml>
            """).Show();
        context.Update();

        var local = document["local"];
        var foreign = document["foreign"];
        var first = document["first"];
        var second = document["second"];
        var box = document["box"];
        var peer = document["peer"];
        var changes = new List<(string Target, bool Checked, string Value)>();
        using var firstChange = first.Subscribe("change", RecordChange);
        using var secondChange = second.Subscribe("change", RecordChange);
        using var boxChange = box.Subscribe("change", RecordChange);
        using var peerChange = peer.Subscribe("change", RecordChange);

        Assert.True(first.IsChecked);
        Assert.False(second.IsChecked);
        Assert.False(box.IsChecked);
        Assert.True(peer.IsChecked);
        Assert.Equal("first", local.GetFormSubmissionValues()["route"]);

        Assert.Same(second, second.SetChecked());
        Assert.False(first.IsChecked);
        Assert.True(second.IsChecked);
        Assert.True(second.HasPseudoClass("checked"));
        Assert.True(peer.IsChecked);
        Assert.Equal("second", local.GetFormSubmissionValues()["route"]);
        Assert.Equal("peer", foreign.GetFormSubmissionValues()["route"]);
        Assert.Equal([("first", false, ""), ("second", true, "second")], changes);

        Assert.Same(box, box.SetChecked().SetChecked());
        Assert.True(box.IsChecked);
        Assert.Equal("yes", local.GetFormSubmissionValues()["extra"]);
        Assert.Equal(("box", true, "yes"), changes[2]);
        Assert.Equal(3, changes.Count);
        box.SetDisabled();
        Assert.True(box.IsChecked);
        Assert.DoesNotContain("extra", local.GetFormSubmissionValues().Keys);
        box.SetChecked(false);
        Assert.False(box.IsChecked);
        Assert.False(box.HasAttribute("checked"));
        Assert.Equal(("box", false, ""), changes[3]);

        second.SetChecked(false);
        Assert.DoesNotContain("route", local.GetFormSubmissionValues().Keys);
        Assert.Equal(("second", false, ""), changes[4]);
        Assert.Equal(5, changes.Count);
        Assert.Throws<RmlException>(() => document["text"].IsChecked);
        Assert.Throws<RmlException>(() => local.SetChecked());

        void RecordChange(RmlEvent e) =>
            changes.Add((e.TargetId, Assert.IsType<bool>(e.Parameters["checked"]), Assert.IsType<string>(e.Parameters["value"])));
    }

    [Fact]
    public void PreviewsTheNativeSubmissionFieldsWithoutDispatchingAndOwnsTheSnapshot()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("form-preview", 320, 240);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><form id="form">
              <input id="first" name="action" value="入力"/>
              <textarea name="action">memo</textarea>
              <input name="missing" value="off" type="checkbox"/>
              <input name="disabled" value="off" disabled="disabled"/>
              <input value="unnamed"/>
            </form></body></rml>
            """).Show();
        context.Update();

        var form = document["form"];
        var intercepted = 0;
        var submitted = new List<RmlEvent>();
        using var intercept = form.Intercept("submit", _ =>
        {
            intercepted++;
            return RmlEventPropagation.Continue;
        });
        using var observe = form.Subscribe("submit", submitted.Add);
        var named = form.GetFormSubmissionValues("action", "send");
        var unnamed = form.GetFormSubmissionValues(value: "go");
        ui.DispatchEvents();

        Assert.Equal(0, intercepted);
        Assert.Empty(submitted);
        Assert.Equal("send, 入力, memo", Assert.Single(named).Value);
        Assert.Equal("go", unnamed["submit"]);
        Assert.Equal("入力, memo", unnamed["action"]);
        Assert.Equal(2, unnamed.Count);
        Assert.Throws<RmlException>(() => document["first"].GetFormSubmissionValues());

        form.SubmitForm("action", "send");
        Assert.Equal(1, intercepted);
        Assert.Equal(named["action"], Assert.Single(Assert.Single(submitted).Parameters).Value);

        document["first"].SetValue("updated");
        Assert.Equal("send, updated, memo", form.GetFormSubmissionValues("action", "send")["action"]);
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => form.GetFormSubmissionValues());
        Assert.Equal("send, 入力, memo", named["action"]);
    }
}
