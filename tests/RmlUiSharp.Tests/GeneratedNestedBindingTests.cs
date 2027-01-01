using System.Collections.ObjectModel;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class GeneratedNestedBindingTests
{
    [Fact]
    public void AttributedGraphUpdatesAndRoundTripsNativeNestedWrites()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("auto-nested", 320, 160);
        var source = new GeneratedNestedModel();
        using var view = context.LoadViewFromMemory("""
            <rml><body data-model="generated_nested">
              <p id="captain">{{current_party.captain.display_name}}</p>
              <p id="score">{{current_party.players[0].score}}</p>
              <p id="extra">{{reserves[0].captain.score}}</p>
              <p id="number">{{current_party.players[0].scores[0]}}</p>
              <div data-alias-selected="current_party.players[0]"><button id="edit" data-event-click="selected.score = 27"/></div>
              <div data-alias-entry="current_party.players[0].scores[0]"><button id="edit-number" data-event-click="entry = 12"/></div>
            </body></rml>
            """, source).Show();
        context.Update();
        Assert.Equal("Miles", view.Document["captain"].TextContent);
        Assert.Equal("3", view.Document["score"].TextContent);
        Assert.Equal("3", view.Document["extra"].TextContent);
        Assert.Equal("2", view.Document["number"].TextContent);
        view.Document["edit"].Click();
        view.Document["edit-number"].Click();
        context.Update();
        Assert.Equal(27, source.CurrentParty.Players[0].Score);
        Assert.Equal(12, source.CurrentParty.Players[0].Scores[0]);
        Assert.Equal("27", view.Document["score"].TextContent);
        Assert.Equal("12", view.Document["number"].TextContent);
        source.CurrentParty.Captain.Name = "Sonic";
        context.Update();
        Assert.Equal("Sonic", view.Document["captain"].TextContent);
        source.CurrentParty.Players[0] = new GeneratedNestedPlayer { Score = 52 };
        context.Update();
        Assert.Equal("52", view.Document["score"].TextContent);
        source.CurrentParty = new GeneratedNestedParty { Captain = new GeneratedNestedPlayer { Name = "Shadow" } };
        context.Update();
        Assert.Equal("Shadow", view.Document["captain"].TextContent);
        Assert.Equal("3", view.Document["score"].TextContent);
        source.Reserves = [new GeneratedNestedParty { Captain = new GeneratedNestedPlayer { Score = 41 } }];
        context.Update();
        Assert.Equal("41", view.Document["extra"].TextContent);
    }

    [Fact]
    public void HandwrittenNullableListsNeedNoRowAttributeAndTrackReplacement()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("manual-nested", 120, 80);
        var source = new GeneratedManualModel();
        using var view = context.LoadViewFromMemory("""
            <rml><body data-model="generated_manual"><p id="count">{{rows.size}}</p>
              <div id="rows"><span data-for="row : rows">{{row.value}}!</span></div></body></rml>
            """, source).Show();
        context.Update();
        Assert.Equal("0", view.Document["count"].TextContent);
        source.Rows = [new() { Value = "One" }];
        context.Update();
        Assert.Equal("1", view.Document["count"].TextContent);
        Assert.Equal("One!", view.Document["rows"].TextContent);
        source.Rows[0].Value = "Two";
        context.Update();
        Assert.Equal("Two!", view.Document["rows"].TextContent);
        source.Rows = null;
        context.Update();
        Assert.Equal("0", view.Document["count"].TextContent);
        Assert.Equal("", view.Document["rows"].TextContent);
    }

    [Fact]
    public void AttributedValueRowsWriteBackCopiesAndTrackTheCurrentList()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("generated-value-rows", 240, 100);
        GeneratedValueRow[] original = [new(80, "Scout"), new(90, "Delta")];
        var source = new GeneratedValueRowModel { Rows = original };
        using var view = context.LoadViewFromMemory("""
            <rml><body data-model="generated_value_rows">
              <p id="count">{{plans.size}}</p>
              <div id="rows"><span data-for="row : plans">{{row.altitude}}/{{row.call_sign}}!</span></div>
              <div data-alias-plan="plans[0]"><button id="edit" data-event-click="plan.altitude = 120"/></div>
            </body></rml>
            """, source).Show();
        context.Update();
        Assert.Equal("2", view.Document["count"].TextContent);
        Assert.Equal("80/Scout!90/Delta!", view.Document["rows"].TextContent);

        view.Document["edit"].Click();
        context.Update();
        Assert.Equal(new GeneratedValueRow(120, "Scout"), original[0]);
        Assert.Equal(new GeneratedValueRow(90, "Delta"), original[1]);
        Assert.Equal("120/Scout!90/Delta!", view.Document["rows"].TextContent);

        var plans = context.GetDataModel("generated_value_rows")!.Variable("plans");
        var altitude = plans.At(0).Member("altitude");
        Assert.False(plans.At(0).Member("call_sign").TrySetValue("Changed"));
        var readOnly = Array.AsReadOnly(new[] { new GeneratedValueRow(140, "Lead") });
        source.Rows = readOnly;
        context.Update();
        Assert.Equal("1", view.Document["count"].TextContent);
        Assert.Equal("140/Lead!", view.Document["rows"].TextContent);
        Assert.False(altitude.TrySetValue(150));
        Assert.Equal(new GeneratedValueRow(120, "Scout"), original[0]);
        Assert.Equal(new GeneratedValueRow(140, "Lead"), readOnly[0]);

        source.Rows = null;
        context.Update();
        Assert.Equal("0", view.Document["count"].TextContent);
        Assert.Equal("", view.Document["rows"].TextContent);
    }

    [Fact]
    public void GeneratedRootSchemaHandlesNotificationsAcrossContextsAndDisposal()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("first", 120, 80);
        using var second = ui.CreateContext("second", 120, 80);
        var source = new GeneratedNestedModel();
        const string markup = "<rml><body data-model='generated_nested'><p id='score'>{{current_party.captain.score}}</p></body></rml>";
        using var a = first.LoadViewFromMemory(markup, source).Show();
        using var b = second.LoadViewFromMemory(markup, source).Show();
        first.Update(); second.Update();
        source.CurrentParty.Captain.Score = 8;
        first.Update(); second.Update();
        Assert.Equal("8", a.Document["score"].TextContent);
        Assert.Equal("8", b.Document["score"].TextContent);
        a.Dispose();
        source.CurrentParty.Captain.Score = 10;
        second.Update();
        Assert.Equal("10", b.Document["score"].TextContent);
    }
}

[RmlModel("generated_value_rows")]
internal sealed partial class GeneratedValueRowModel
{
    [RmlBind("plans")] public partial IReadOnlyList<GeneratedValueRow>? Rows { get; set; }
}

internal readonly record struct GeneratedValueRow([property: RmlBind] int Altitude, string Name)
{
    [RmlBind] public string CallSign => Name;
}

[RmlModel("generated_nested")]
internal sealed partial class GeneratedNestedModel
{
    [RmlBind] public partial GeneratedNestedParty CurrentParty { get; set; } = new();
    [RmlBind] public partial IReadOnlyList<GeneratedNestedParty> Reserves { get; set; } = [new()];
}

internal sealed partial class GeneratedNestedParty
{
    [RmlBind] public partial GeneratedNestedPlayer Captain { get; set; } = new();
    [RmlBind] public ObservableCollection<GeneratedNestedPlayer> Players { get; } = [new()];
}

internal sealed partial class GeneratedNestedPlayer
{
    [RmlBind("display_name")] public partial string Name { get; set; } = "Miles";
    [RmlBind] public partial int Score { get; set; } = 3;
    [RmlBind] public ObservableCollection<int> Scores { get; } = [2, 4];
}

[RmlModel("generated_manual")]
internal sealed class GeneratedManualModel : RmlObservableObject
{
    [RmlBind] public IReadOnlyList<GeneratedManualRow>? Rows { get; set => SetProperty(ref field, value); }
}

internal sealed partial class GeneratedManualRow
{
    [RmlBind] public partial string Value { get; set; } = "";
}
