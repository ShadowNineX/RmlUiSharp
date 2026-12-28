using RmlUiSharp;

[assembly: RmlGenerateSchema<RmlUiSharp.Tests.GenericBoundModel<int>>]
[assembly: RmlGenerateSchema<RmlUiSharp.Tests.GenericBoundModel<string>>]

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class GenericNestedBindingTests
{
    [Fact]
    public void ClosedGenericFormsUseTypedWritesAndTrackRootReplacement()
    {
        using var ui = RmlUi.Create();
        using var numbers = ui.CreateContext("generic-numbers", 160, 80);
        using var words = ui.CreateContext("generic-words", 160, 80);
        var numberModel = new GenericBoundModel<int> { Current = new() { Value = 4 }, Rows = [new() { Value = 9 }] };
        var wordModel = new GenericBoundModel<string> { Current = new() { Value = "ready" }, Rows = [new() { Value = "wait" }] };
        const string markup = """
            <rml><body data-model="closed_generic"><p id="value">{{current.value}}/{{rows[0].value}}</p>
              <div data-alias-selected="current"><button id="edit" data-event-click="selected.value = EDIT"/></div>
            </body></rml>
            """;
        using var numberView = numbers.LoadViewFromMemory(markup.Replace("EDIT", "27", StringComparison.Ordinal), numberModel).Show();
        using var wordView = words.LoadViewFromMemory(markup.Replace("EDIT", "'go'", StringComparison.Ordinal), wordModel).Show();
        numbers.Update(); words.Update();
        Assert.Equal("4/9", numberView.Document["value"].TextContent);
        Assert.Equal("ready/wait", wordView.Document["value"].TextContent);
        numberView.Document["edit"].Click();
        wordView.Document["edit"].Click();
        numbers.Update(); words.Update();
        Assert.Equal(27, numberModel.Current.Value);
        Assert.Equal("go", wordModel.Current.Value);
        Assert.Equal("27/9", numberView.Document["value"].TextContent);
        Assert.Equal("go/wait", wordView.Document["value"].TextContent);
        numberModel.Current = new() { Value = 16 };
        numbers.Update();
        Assert.Equal("16/9", numberView.Document["value"].TextContent);
    }
}

[RmlModel("closed_generic")]
internal sealed partial class GenericBoundModel<T>
{
    [RmlBind] public partial GenericBoundRow<T> Current { get; set; } = new();
    [RmlBind] public GenericBoundRow<T>[] Rows { get; init; } = [];
}

internal sealed class GenericBoundRow<T>
{
    [RmlBind] public T Value { get; set; } = default!;
}
