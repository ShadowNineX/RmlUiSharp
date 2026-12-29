namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class FormSubmissionTests
{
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
