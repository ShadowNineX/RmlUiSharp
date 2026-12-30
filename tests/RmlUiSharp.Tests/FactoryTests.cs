using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class FactoryTests
{
    [Fact]
    public void StructuralViewsUseTypeNamesAndExposePrefixedAttributes()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.IsStructuralDataView("for"));
        Assert.False(ui.IsStructuralDataView("data-for"));
        Assert.False(ui.IsStructuralDataView("if"));
        Assert.False(ui.IsStructuralDataView("unknown"));
        Assert.Equal("data-for", Assert.Single(ui.GetStructuralDataViewAttributeNames()));
        Assert.Throws<ArgumentException>(() => ui.IsStructuralDataView(" "));
    }

    [Fact]
    public void FactoryCreatesDetachedElementsWithSeparateTagInstancerAndTypedInitialAttributes()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-factory", 300, 160);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='root'/></body></rml>");
        var root = document["root"];
        var child = root.InstanceElement("input", "pilot", new Dictionary<string, object?>
        {
            ["id"] = "name", ["type"] = "text", ["value"] = "Miles", ["index"] = 37
        });
        Assert.True(child.IsDetached);
        Assert.Equal(0, root.ChildCount);
        Assert.Equal("pilot", child.TagName);
        Assert.Equal(37, child.GetAttribute("index", 0));
        Assert.Equal("Miles", child.Value);
        root.AppendChild(child);
        Assert.Equal("Miles", document["name"].Value);
        var fallback = root.InstanceElement("unknown-instancer", "custom");
        Assert.Equal("custom", fallback.TagName);
        fallback.ReleaseDetached();
        Assert.Throws<ArgumentException>(() => root.InstanceElement(" ", "custom"));
        Assert.Throws<ArgumentNullException>(() => root.InstanceElement("input", null!));
        Assert.Equal(1, root.ChildCount);
    }

    [Fact]
    public void TextAndStreamFactoriesAppendToExistingContentAndBorrowStreams()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("factory-input", 300, 160);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='root'><p id='original'/></div></body></rml>");
        var root = document["root"];
        Assert.True(root.InstanceElementText("  "));
        Assert.Equal(1, root.ChildCount);
        Assert.True(root.InstanceElementText("<p id='first'>Café</p>"));
        Assert.Equal("Café", document["first"].InnerRml);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("skip<body><div id='second'>世界</div></body>")) { Position = 4 };
        Assert.True(root.InstanceElementStream(stream, "snippet.rml"));
        Assert.True(stream.CanRead);
        Assert.Equal("世界", document["second"].InnerRml);
        Assert.NotNull(document["original"]);
        Assert.Equal(3, root.ChildCount);
        Assert.Throws<ArgumentNullException>(() => root.InstanceElementStream(null!));
        Assert.Throws<ArgumentException>(() => root.InstanceElementText("a\0b"));
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => root.InstanceElementText("a"));
        Assert.Throws<ObjectDisposedException>(() => root.InstanceElementStream(stream));
        Assert.Throws<ObjectDisposedException>(() => root.InstanceElement("input", "input"));
    }

    [Fact]
    public void TextFactoryRewindsNativeMarkupStreamAndParsesTheCompleteUtf8Fragment()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("factory-utf8-assembly", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='root'><p id='existing'>Original</p></div></body></rml>");
        var root = document["root"];
        var existing = document["existing"];
        string payload = string.Concat(Enumerable.Repeat("東京🛩Café", 180));
        string fragment = $"<section id='added'><p id='payload'>{payload}</p><p id='tail'>到着</p></section>";

        Assert.True(root.InstanceElementText(fragment));

        Assert.Equal(2, root.ChildCount);
        Assert.Equal("existing", root.GetChild(0)?.ElementId);
        Assert.Equal("Original", existing.TextContent);
        Assert.Equal("added", root.GetChild(1)?.ElementId);
        Assert.Equal(payload, document["payload"].TextContent);
        Assert.Equal("到着", document["tail"].TextContent);
    }

    [Fact]
    public void StreamFactoryAppliesCDataRulesOnlyToTheConfiguredAppend()
    {
        var captured = new List<RmlXmlNodeData>();
        using var ui = RmlUi.Create();
        ui.RegisterXmlNodeHandler("raw-note", new(OnData: data =>
        {
            if (data.Kind != RmlXmlDataKind.CData) return RmlXmlNodeDataAction.Forward;
            captured.Add(data);
            return RmlXmlNodeDataAction.Suppress;
        }));
        using var context = ui.CreateContext("factory-cdata", 300, 160);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='configured'/><div id='ordinary'/></body></rml>");
        var configured = document["configured"];
        var ordinary = document["ordinary"];
        using var stream = RmlMemoryStream.FromReadOnly("skip<raw-note><strong>flight</strong></raw-note>"u8, "views/notes.rml");
        stream.Position = 4;

        Assert.Throws<ArgumentException>(() => configured.InstanceElementStreamWithCData(stream, ["raw-note\nstrong"]));
        Assert.Equal(4, stream.Position);
        Assert.True(configured.InstanceElementStreamWithCData(stream, ["RAW-NOTE"]));
        var configuredNote = Assert.IsType<RmlElement>(configured.GetChild(0));
        Assert.Equal("raw-note", configuredNote.TagName);
        Assert.Equal(0, configuredNote.ChildCount);
        var data = Assert.Single(captured);
        Assert.Equal("<strong>flight</strong>", data.Text);
        Assert.Equal("views/notes.rml", data.Location.SourceUrl);

        stream.Position = 4;
        Assert.True(ordinary.InstanceElementStream(stream));
        var ordinaryNote = Assert.IsType<RmlElement>(ordinary.GetChild(0));
        var strong = Assert.IsType<RmlElement>(ordinaryNote.GetChild(0));
        Assert.Equal("strong", strong.TagName);
        Assert.Equal("flight", strong.TextContent);
        Assert.Single(captured);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public void StreamFactoryReportsTheMemorySourceAndAnExplicitOverride()
    {
        var sources = new List<string>();
        using var ui = RmlUi.Create();
        ui.RegisterXmlNodeHandler("source-marker", new(OnStart: start =>
        {
            sources.Add(start.Location.SourceUrl);
            return RmlXmlNodeCreation.CreateElement;
        }));
        using var context = ui.CreateContext("factory-source", 300, 160);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='root'/></body></rml>");
        var root = document["root"];
        using var stream = RmlMemoryStream.FromReadOnly("<source-marker/>"u8, "assets/snippet.rml");

        Assert.True(root.InstanceElementStream(stream));
        stream.Position = 0;
        Assert.True(root.InstanceElementStream(stream, "override/snippet.rml"));

        Assert.Equal(["assets/snippet.rml", "override/snippet.rml"], sources);
        Assert.Equal(2, root.ChildCount);
        Assert.True(stream.CanRead);
        Assert.Equal("assets/snippet.rml", stream.SourceUrl);
    }
}
