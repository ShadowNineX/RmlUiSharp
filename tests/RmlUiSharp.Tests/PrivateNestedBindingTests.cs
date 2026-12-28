namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed partial class PrivateNestedBindingTests
{
    [Fact]
    public void PrivateModelsReadAndWriteAttributedNestedStructuresThroughRml()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("private-model", 160, 80);
        var model = new PrivateModel();
        using var view = context.LoadViewFromMemory("""
            <rml><body data-model="private_model">
              <p id="party">{{current_party.captain.points}}/{{reserves[0].captain.points}}</p>
              <div data-alias-captain="current_party.captain"><button id="edit" data-event-click="captain.points = 17"/></div>
            </body></rml>
            """, model).Show();

        context.Update();
        Assert.Equal("3/5", view.Document["party"].TextContent);

        view.Document["edit"].Click();
        context.Update();
        Assert.Equal(17, model.CurrentParty.Captain.Score);
        Assert.Equal("17/5", view.Document["party"].TextContent);

        model.CurrentParty = new Party { Captain = new Player { Score = 29 } };
        model.Reserves[0].Captain.Score = 11;
        context.Update();
        Assert.Equal("29/11", view.Document["party"].TextContent);
    }

    [RmlModel("private_model")]
    private sealed partial class PrivateModel
    {
        [RmlBind] public partial Party CurrentParty { get; set; } = new();
        [RmlBind] public Party[] Reserves { get; } = [new() { Captain = new Player { Score = 5 } }];
    }

    private sealed class Party
    {
        [RmlBind] public Player Captain { get; init; } = new();
    }

    private sealed partial class Player
    {
        [RmlBind("points")] public partial int Score { get; set; } = 3;
    }
}
