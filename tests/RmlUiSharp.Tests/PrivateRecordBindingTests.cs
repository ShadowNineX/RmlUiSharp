namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed partial record class PrivateRecordBindingTests
{
    [Fact]
    public void PrivateModelsInRecordContainersBindAndReplaceNestedStructures()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("private-record-model", 160, 80);
        var model = new Model();
        using var view = context.LoadViewFromMemory("""
            <rml><body data-model="private_record">
              <p id="output">{{current.score}}/{{reserves[0].score}}</p>
              <button id="write" data-event-click="current.score = 17"/>
            </body></rml>
            """, model).Show();
        context.Update();
        Assert.Equal("3/5", view.Document["output"].TextContent);

        view.Document["write"].Click();
        context.Update();
        Assert.Equal(17, model.Current.Score);
        Assert.Equal("17/5", view.Document["output"].TextContent);

        model.Current = new Row { Score = 29 };
        context.Update();
        Assert.Equal("29/5", view.Document["output"].TextContent);
    }

    [RmlModel("private_record")]
    private sealed partial class Model
    {
        [RmlBind] public partial Row Current { get; set; } = new();
        [RmlBind] public Row[] Reserves { get; } = [new() { Score = 5 }];
    }

    private sealed class Row
    {
        [RmlBind] public int Score { get; set; } = 3;
    }
}
