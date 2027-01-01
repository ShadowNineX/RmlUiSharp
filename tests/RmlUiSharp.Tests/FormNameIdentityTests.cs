using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class FormNameIdentityTests
{
    [Fact]
    public void MalformedFormNamesCannotAliasAValidReplacementCharacter()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("form-name-identity", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><form id="form">
              <input id="route" value="north"/><input id="replacement" value="south"/>
            </form></body></rml>
            """).Show();
        context.Update();

        const string unicodeName = "配送🦊";
        const string replacementCharacter = "\ufffd";
        const string malformedName = "\ud800";
        var form = document["form"];
        var route = document["route"];
        route.SetControlName(unicodeName);
        document["replacement"].SetControlName(replacementCharacter);
        var submitted = new List<RmlEvent>();
        using var subscription = form.Subscribe("submit", submitted.Add);

        Assert.Throws<EncoderFallbackException>(() => route.SetControlName(malformedName));
        Assert.Equal(unicodeName, route.ControlName);
        Assert.Throws<EncoderFallbackException>(() => form.GetFormSubmissionValues(malformedName, "send"));
        Assert.Throws<EncoderFallbackException>(() => form.SubmitForm(malformedName, "send"));
        ui.DispatchEvents();
        Assert.Empty(submitted);

        var defaultFields = form.GetFormSubmissionValues();
        Assert.Equal("", defaultFields["submit"]);
        Assert.Equal("north", defaultFields[unicodeName]);
        Assert.Equal("south", defaultFields[replacementCharacter]);
        form.SubmitForm();
        Assert.Equal("", Assert.Single(submitted).Parameters["submit"]);

        var namedFields = form.GetFormSubmissionValues(replacementCharacter, "send");
        Assert.Equal("send, south", namedFields[replacementCharacter]);
        Assert.Equal("north", namedFields[unicodeName]);
        Assert.DoesNotContain("submit", namedFields.Keys);
        form.SubmitForm(replacementCharacter, "send");
        Assert.Equal(2, submitted.Count);
        Assert.Equal(namedFields[replacementCharacter], submitted[1].Parameters[replacementCharacter]);
        Assert.Equal(namedFields[unicodeName], submitted[1].Parameters[unicodeName]);

        route.SetControlName("");
        Assert.DoesNotContain(unicodeName, form.GetFormSubmissionValues().Keys);
    }
}
