namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class StructuralDataViewTests
{
    [Fact]
    public void CapturesOriginalMarkupAndRebindsRenderedChildren()
    {
        using var ui = RmlUi.Create();
        const string template = "<span id='child'>{{score}}</span>";
        var creations = new List<RmlStructuralDataViewContext>();
        var values = new List<object?>();
        var releases = 0;
        var suppressed = 0;
        ui.RegisterDataViewInstancer("ordinary", _ =>
        {
            suppressed++;
            return null;
        });
        Assert.Same(ui, ui.RegisterStructuralDataViewInstancer("conditional", binding =>
        {
            creations.Add(binding);
            return new View(value =>
            {
                values.Add(value);
                return value is true ? binding.OriginalInnerRml : "";
            }, () => releases++);
        }));
        Assert.True(ui.IsStructuralDataView("conditional"));
        Assert.Contains("data-conditional", ui.GetStructuralDataViewAttributeNames());
        using var context = ui.CreateContext("structural", 140, 80);
        using var model = context.CreateDataModel("model").Bind("open", true).Bind("score", 12);
        using var document = context.LoadDocumentFromMemory(
            $"<rml><body data-model='model'><div id='host' data-conditional='open' data-ordinary='score'>{template}</div></body></rml>").Show();
        context.Update();
        Assert.Equal(new RmlStructuralDataViewContext("open", "div", "host", template), Assert.Single(creations));
        Assert.Equal(0, suppressed);
        Assert.Equal("12", document["child"].TextContent);

        model.Set("score", 13);
        context.Update();
        Assert.Equal("13", document["child"].TextContent);
        Assert.Single(values);
        document["child"].SetAttribute("title", "preserved");
        model.DirtyAll();
        context.Update();
        Assert.Equal("preserved", document["child"].GetAttribute("title"));

        model.Set("open", false);
        context.Update();
        Assert.Null(document.Query("#child"));
        model.Set("open", true);
        context.Update();
        Assert.Equal("13", document["child"].TextContent);
        Assert.Null(document["child"].GetAttribute("title"));

        model.Dispose();
        Assert.Equal(1, releases);
    }

    [Fact]
    public void ProgrammaticDataForParsesTheRawTemplateAfterAttachingToTheModel()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("programmatic-data-for", 140, 80);
        var entries = new List<string> { "One", "Two" };
        using var model = context.CreateDataModel("model").Bind("items", entries);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body data-model='model'><div id='parent'/></body></rml>").Show();
        var parent = document["parent"];
        var host = parent.InstanceStructuralDataElement("div", "for", "entry : items",
            "<span class='entry'>{{entry}}</span>", new Dictionary<string, object?> { ["class"] = "row" });
        Assert.True(host.IsDetached);
        Assert.Empty(host.QueryAll(".entry"));

        parent.AppendChild(host);
        context.Update();
        Assert.Equal(new[] { "One", "Two" }, parent.QueryAll(".row .entry").Select(element => element.TextContent));

        entries.Add("Three");
        model.DirtyVariable("items");
        context.Update();
        Assert.Equal(new[] { "One", "Two", "Three" }, parent.QueryAll(".entry").Select(element => element.TextContent));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProgrammaticDataForRetriesRejectedRowsWithoutReplacingEarlierRows(bool throws)
    {
        using var ui = RmlUi.Create();
        var error = new InvalidOperationException("row creation failed");
        bool reject = true;
        int generated = 0;
        ui.RegisterElementInstancer("custom-row", args =>
        {
            if (args.Attributes.ContainsKey("data-for") || !reject || generated++ == 0)
                return new Row();
            if (throws) throw error;
            return null;
        });
        using var context = ui.CreateContext("data-for-retry", 140, 80);
        using var model = context.CreateDataModel("model").Bind("items", new List<string> { "One", "Two", "Three" });
        using var document = context.LoadDocumentFromMemory(
            "<rml><body data-model='model'><div id='parent'/></body></rml>").Show();
        var parent = document["parent"];
        parent.AppendChild(parent.InstanceStructuralDataElement("custom-row", "for", "entry, index : items",
            "<span class='entry'>{{index}}:{{entry}}</span>"));

        if (throws)
            Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Update()));
        else
            context.Update();
        Assert.Single(parent.QueryAll(".entry")).SetAttribute("title", "preserved");

        reject = false;
        model.DirtyVariable("items");
        context.Update();
        var entries = parent.QueryAll(".entry");
        Assert.Equal(new[] { "0:One", "1:Two", "2:Three" }, entries.Select(item => item.TextContent));
        Assert.Equal("preserved", entries[0].GetAttribute("title"));
    }

    private sealed class Row : IRmlCustomElement { }

    [Fact]
    public void DataForRepairsMissingIndicesAndLeavesDetachedAndReparentedRowsAlone()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("data-for-rows", 140, 80);
        var items = new List<string> { "One", "Two", "Three" };
        using var model = context.CreateDataModel("model").Bind("items", items);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><div id='parent' data-model='model'/><div id='other'/></body></rml>").Show();
        var parent = document["parent"];
        parent.AppendChild(parent.InstanceStructuralDataElement("div", "for", "entry, index : items",
            "<span class='entry'>{{index}}:{{entry}}</span>", new Dictionary<string, object?> { ["class"] = "row" }));
        context.Update();
        var rows = parent.QueryAll(".row");
        rows[2].SetAttribute("title", "third");
        parent.RemoveChild(rows[1]).ReleaseDetached();
        items[2] = "Updated";
        model.DirtyVariable("items");
        context.Update();
        Assert.Equal(new[] { "0:One", "1:Two", "2:Updated" }, parent.QueryAll(".entry").Select(item => item.TextContent));
        rows = parent.QueryAll(".row");
        Assert.Equal("third", rows[2].GetAttribute("title"));

        var detached = parent.RemoveChild(rows[1]);
        document["other"].AppendChild(parent.RemoveChild(rows[2]));
        items.Clear();
        model.DirtyVariable("items");
        context.Update();
        Assert.Empty(parent.QueryAll(".entry"));
        Assert.True(detached.IsDetached);
        Assert.Equal("third", Assert.Single(document["other"].QueryAll(".row")).GetAttribute("title"));
        detached.ReleaseDetached();
    }

    [Fact]
    public void ProgrammaticStructuralHostSuppliesTheCustomTemplateAndRejectsConflictingAttributes()
    {
        using var ui = RmlUi.Create();
        const string template = "<b id='rendered'>{{score}}</b>";
        var seen = new List<RmlStructuralDataViewContext>();
        ui.RegisterStructuralDataViewInstancer("content", binding =>
        {
            seen.Add(binding);
            return new View(_ => binding.OriginalInnerRml);
        });

        using var context = ui.CreateContext("programmatic-structural", 140, 80);
        using var model = context.CreateDataModel("model").Bind("open", true).Bind("score", 12);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body data-model='model'><div id='parent'/></body></rml>").Show();
        var parent = document["parent"];
        Assert.Throws<ArgumentException>("typeName", () => parent.InstanceStructuralDataElement("div", "rml", "open", template));
        Assert.Throws<ArgumentException>("attributes", () => parent.InstanceStructuralDataElement("div", "content", "open", template,
            new Dictionary<string, object?> { ["data-for"] = "value : items" }));
        Assert.Throws<ArgumentException>("attributes", () => parent.InstanceStructuralDataElement("div", "content", "open", template,
            new Dictionary<string, object?> { ["rmlui-inner-rml"] = "replacement" }));

        var host = parent.InstanceStructuralDataElement("div", "content", "open", template,
            new Dictionary<string, object?> { ["id"] = "custom-host" });
        Assert.Empty(seen);
        Assert.Null(document.Query("#rendered"));
        parent.AppendChild(host);
        context.Update();
        Assert.Equal(new RmlStructuralDataViewContext("open", "div", "custom-host", template), Assert.Single(seen));
        Assert.Equal("12", document["rendered"].TextContent);
    }

    [Fact]
    public void ReattachedStructuralViewReceivesTheSameOriginalTemplate()
    {
        using var ui = RmlUi.Create();
        var views = new List<RmlStructuralDataViewContext>();
        int releases = 0;
        ui.RegisterStructuralDataViewInstancer("content", binding =>
        {
            views.Add(binding);
            return new View(_ => "<span id='generated'>new</span>", () => releases++);
        });
        using var context = ui.CreateContext("reattached", 140, 80);
        using var model = context.CreateDataModel("model").Bind("active", true);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><div id="parent"><div id="host" data-content="active"><b>template</b></div></div></body></rml>
            """).Show();
        context.Update();
        Assert.NotNull(document.Query("#generated"));
        var parent = document["parent"];
        parent.AppendChild(parent.RemoveChild(document["host"]));
        context.Update();
        Assert.Equal(2, views.Count);
        Assert.All(views, binding => Assert.Equal("<b>template</b>", binding.OriginalInnerRml));
        Assert.Equal(1, releases);
        Assert.NotNull(document.Query("#generated"));
        model.Dispose();
        Assert.Equal(2, releases);
    }

    [Fact]
    public void RenderingFailureLeavesCurrentChildrenInPlace()
    {
        using var ui = RmlUi.Create();
        var error = new InvalidOperationException("render failed");
        var fail = false;
        ui.RegisterStructuralDataViewInstancer("render", _ => new View(value =>
            fail ? throw error : value is true ? "<div id='shown'/>" : null));
        using var context = ui.CreateContext("view-failure", 140, 80);
        using var model = context.CreateDataModel("model").Bind("active", true);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body data-model='model'><div data-render='active'/></body></rml>").Show();
        context.Update();
        fail = true;
        model.Set("active", false);
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Update()));
        Assert.NotNull(document.Query("#shown"));
        fail = false;
        model.DirtyAll();
        context.Update();
        Assert.NotNull(document.Query("#shown"));
    }

    [Fact]
    public void SameTypeCannotBeBothStructuralAndAController()
    {
        using var ui = RmlUi.Create();
        ui.RegisterDataControllerInstancer("edit", _ => null);
        Assert.Throws<RmlException>(() => ui.RegisterStructuralDataViewInstancer("edit", _ => null));
        ui.RegisterStructuralDataViewInstancer("build", _ => null);
        Assert.Throws<RmlException>(() => ui.RegisterDataControllerInstancer("build", _ => null));
        Assert.Throws<RmlException>(() => ui.RegisterDataViewInstancer("build", _ => null));
        Assert.Throws<RmlException>(() => ui.RegisterStructuralDataViewInstancer("for", _ => null));
    }

    [Theory]
    [InlineData("data-build", 64)]
    [InlineData("data-build-", 0)]
    public void RecursiveStructuralMarkupStopsAcrossUpdatePasses(string attribute, int expectedRenders)
    {
        using var ui = RmlUi.Create();
        var self = $"<div {attribute}='active'/>";
        int renders = 0;
        ui.RegisterStructuralDataViewInstancer("build", _ => new View(_ =>
        {
            renders++;
            return self;
        }));
        using var context = ui.CreateContext("structural-depth", 140, 80);
        using var model = context.CreateDataModel("model").Bind("active", true);
        using var document = context.LoadDocumentFromMemory($"<rml><body data-model='model'>{self}</body></rml>").Show();
        for (int i = 0; i < 10; i++) context.Update();
        Assert.Equal(expectedRenders, renders);
    }

    private sealed class View(Func<object?, string?> render, Action? release = null) : IRmlStructuralDataView
    {
        public string? Render(object? value) => render(value);
        public void OnRelease() => release?.Invoke();
    }
}
