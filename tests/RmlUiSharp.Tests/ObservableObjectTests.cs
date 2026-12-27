namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ObservableObjectTests
{
    [RmlModel("pilot")]
    private sealed class Pilot : RmlObservableObject
    {
        [RmlBind("name")]
        public string Name
        {
            get;
            set
            {
                if (SetProperty(ref field, value)) OnPropertyChanged(nameof(Heading));
            }
        } = "Tails";

        [RmlBind] public string Heading => $"Pilot {Name}";
        public void RefreshAll() => OnPropertyChanged(null);
        public void RefreshAllWithEmptyName() => OnPropertyChanged(string.Empty);
    }

    [Fact]
    public void NotificationsRefreshBoundAndComputedProperties()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("observable", 320, 240);
        var pilot = new Pilot();
        var notifications = new List<string?>();
        pilot.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);
        using var model = context.CreateDataModel(pilot);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="pilot"><p id="output">{{name}} / {{heading}}</p></body></rml>
            """).Show();
        context.Update();
        Assert.Contains("Tails / Pilot Tails", document["output"].InnerRml);

        pilot.Name = "Tails";
        Assert.Empty(notifications);
        pilot.Name = "Miles";
        Assert.Equal([nameof(Pilot.Name), nameof(Pilot.Heading)], notifications);
        context.Update();
        Assert.Contains("Miles / Pilot Miles", document["output"].InnerRml);

        model.Set("name", "Fox");
        Assert.Equal("Fox", pilot.Name);
        context.Update();
        Assert.Contains("Fox / Pilot Fox", document["output"].InnerRml);
        notifications.Clear();
        pilot.RefreshAll();
        pilot.RefreshAllWithEmptyName();
        Assert.Equal([null, string.Empty], notifications);
        context.Update();
        Assert.Contains("Fox / Pilot Fox", document["output"].InnerRml);
    }
}
