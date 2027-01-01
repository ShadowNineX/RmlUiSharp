using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class XmlNodeHandlerTests
{
    [Fact]
    public void LooksUpExplicitNativeAndManagedHandlersWithinTheirSession()
    {
        var handler = new RmlXmlNodeHandler();
        var ui = RmlUi.Create();
        using (ui)
        {
            Assert.True(ui.TryGetXmlNodeHandler("HeAd", out var native));
            Assert.Null(native);
            Assert.False(ui.TryGetXmlNodeHandler("div", out var fallback));
            Assert.Null(fallback);
            Assert.False(ui.TryGetXmlNodeHandler("lookup-probe", out var missing));
            Assert.Null(missing);
            Assert.Throws<ArgumentException>(() => ui.TryGetXmlNodeHandler("", out _));

            ui.RegisterXmlNodeHandler("Lookup-Probe", handler);
            Assert.True(ui.TryGetXmlNodeHandler("LOOKUP-PROBE", out var managed));
            Assert.Same(handler, managed);
            Assert.Throws<RmlException>(() => ui.RegisterXmlNodeHandler("lookup-probe", new()));
            Assert.True(ui.TryGetXmlNodeHandler("lookup-probe", out managed));
            Assert.Same(handler, managed);
        }

        Assert.Throws<ObjectDisposedException>(() => ui.TryGetXmlNodeHandler("lookup-probe", out _));
        using var next = RmlUi.Create();
        Assert.False(next.TryGetXmlNodeHandler("lookup-probe", out var retired));
        Assert.Null(retired);
        Assert.True(next.TryGetXmlNodeHandler("HEAD", out var reinitialized));
        Assert.Null(reinitialized);
    }

    [Fact]
    public void OpeningElementSelectorCreatesANativeInputAndKeepsTheMarkupFrame()
    {
        using var ui = RmlUi.Create();
        RmlXmlElementStart? opening = null;
        RmlXmlNodeEnd? closing = null;
        ui.RegisterXmlNodeHandler("search-box", new(start =>
        {
            opening = start;
            return RmlXmlNodeCreation.CreateElement;
        }, end => closing = end)
        {
            IncludeParserContext = true,
            SelectElementTag = start =>
            {
                Assert.Same(opening, start);
                return start.Attributes.ContainsKey("type") ? "INPUT" : null;
            },
            SelectChildHandler = start =>
            {
                Assert.Same(opening, start);
                return RmlXmlChildHandlerSelection.UseDefault;
            }
        });
        using var context = ui.CreateContext("xml-element-selector", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div>
                <search-box id="fallback"/>
                <search-box id="search" type="text" value="flight"/>
            </div></body></rml>
            """);

        Assert.Equal("search-box", document["fallback"].TagName);
        var input = document["search"];
        Assert.Equal("input", input.TagName);
        Assert.Equal("div", input.Parent?.TagName);
        Assert.Equal("flight", input.Value);
        input.SetValue("flight plan");
        Assert.Equal("flight plan", input.Value);
        Assert.Equal("search-box", closing?.ClosingName);
        Assert.Equal("div", closing?.ParserContext?.Frame.TagName);
    }

    [Fact]
    public void OpeningAttributeTransformInitializesANativeCheckboxAndKeepsTheMarkupSnapshot()
    {
        using var ui = RmlUi.Create();
        RmlXmlElementStart? original = null;
        RmlXmlNodeEnd? closing = null;
        ui.RegisterXmlNodeHandler("flight-check", new(start =>
        {
            original = start;
            return RmlXmlNodeCreation.CreateElement;
        }, end => closing = end)
        {
            SelectElementTag = _ => "input",
            TransformElementAttributes = start =>
            {
                Assert.Same(original, start);
                return new Dictionary<string, object?>
                {
                    ["id"] = start.Attributes["id"],
                    ["type"] = "checkbox",
                    ["checked"] = "",
                    ["value"] = "ready"
                };
            }
        });
        using var context = ui.CreateContext("xml-checkbox-attributes", 100, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><flight-check id='flight' legacy='keep &amp; verify'/></body></rml>");

        var checkbox = document["flight"];
        Assert.Equal("input", checkbox.TagName);
        Assert.Equal("ready", checkbox.Value);
        Assert.True(checkbox.IsChecked);
        Assert.False(checkbox.HasAttribute("legacy"));
        checkbox.SetChecked(false);
        Assert.False(checkbox.IsChecked);
        Assert.Equal("keep & verify", original!.Attributes["legacy"]);
        Assert.False(original.Attributes.ContainsKey("type"));
        Assert.Equal("flight-check", closing?.ClosingName);
    }

    [Fact]
    public void OpeningAttributeTransformCanBeReplacedAndPreservesTypedValues()
    {
        using var ui = RmlUi.Create();
        var instantiations = new List<RmlElementInstantiation>();
        ui.RegisterElementInstancer("typed-probe", instance =>
        {
            instantiations.Add(instance);
            return new XmlFactoryProbe();
        });
        ui.RegisterXmlNodeHandler("typed-probe", new());
        ui.ReplaceXmlNodeHandler("typed-probe", new()
        {
            TransformElementAttributes = start => start.Attributes["id"] switch
            {
                "changed" => new Dictionary<string, object?> { ["id"] = "changed", ["count"] = 42, ["enabled"] = true },
                "empty" => new Dictionary<string, object?>(),
                _ => null
            }
        });
        using var context = ui.CreateContext("xml-typed-attributes", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body>
                <typed-probe id="changed" count="before"/>
                <typed-probe id="empty" count="discard"/>
                <typed-probe id="original" count="text"/>
            </body></rml>
            """);

        Assert.Equal(42, Assert.IsType<int>(instantiations[0].Attributes["count"]));
        Assert.True(Assert.IsType<bool>(instantiations[0].Attributes["enabled"]));
        Assert.Equal(42, Assert.IsType<int>(document["changed"].GetAttributes()["count"]));
        Assert.Empty(instantiations[1].Attributes);
        Assert.Equal("text", Assert.IsType<string>(instantiations[2].Attributes["count"]));
        Assert.Equal("text", document["original"].GetAttribute("count"));
    }

    [Theory]
    [InlineData("callback", typeof(InvalidOperationException))]
    [InlineData("variant", typeof(NotSupportedException))]
    [InlineData("name", typeof(ArgumentException))]
    [InlineData("text", typeof(EncoderFallbackException))]
    public void RejectedOpeningAttributeTransformsDoNotInstantiateOrAppendChildren(string failure, Type exceptionType)
    {
        using var ui = RmlUi.Create();
        var parentBehavior = new XmlFactoryProbe();
        var factories = 0;
        ui.RegisterElementInstancer("parent-probe", _ => parentBehavior);
        ui.RegisterElementInstancer("child-probe", _ =>
        {
            factories++;
            return new XmlFactoryProbe();
        });
        ui.RegisterXmlNodeHandler("child-probe", new()
        {
            TransformElementAttributes = _ => failure switch
            {
                "callback" => throw new InvalidOperationException("Rejected XML attributes."),
                "name" => new Dictionary<string, object?> { ["not an attribute"] = "value" },
                "text" => new Dictionary<string, object?> { ["value"] = "\uD800" },
                _ => new Dictionary<string, object?> { ["id"] = "not-created", ["unsupported"] = new object() }
            }
        });
        using var context = ui.CreateContext("xml-attribute-rejection", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><parent-probe id='parent'/></body></rml>");
        var parent = document["parent"];

        const string child = "<child-probe id='child'/>";
        Assert.Throws(exceptionType, () => parent.SetInnerRml(child));
        Assert.Equal(0, factories);
        Assert.Equal(0, parentBehavior.ChildrenAdded);
        Assert.Empty(parent.InnerRml);

        ui.ReplaceXmlNodeHandler("child-probe", new());
        parent.SetInnerRml(child);
        Assert.Equal(1, factories);
        Assert.Equal(1, parentBehavior.ChildrenAdded);
        Assert.Equal("child-probe", document["child"].TagName);
    }

    [Fact]
    public void OpeningAttributeTransformLeavesStructuralCaptureAndTransparentGroupsWithTheParser()
    {
        using var ui = RmlUi.Create();
        RmlXmlNodeData? raw = null;
        ui.RegisterXmlNodeHandler("capture-probe", new(OnData: data =>
        {
            raw = data;
            return RmlXmlNodeDataAction.Forward;
        })
        {
            TransformElementAttributes = start => new Dictionary<string, object?> { ["id"] = start.Attributes["id"] }
        });
        ui.RegisterXmlNodeHandler("transparent-probe", new(OnStart: _ => RmlXmlNodeCreation.UseParent)
        {
            TransformElementAttributes = _ => throw new InvalidOperationException("A transparent node does not create an element.")
        });
        using var context = ui.CreateContext("xml-attribute-structure", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="parent">
              <capture-probe id="captured" data-for="entry : items"><span id="raw-child"/></capture-probe>
              <transparent-probe><span id="visible"/></transparent-probe>
            </div></body></rml>
            """);

        var captured = document["captured"];
        Assert.False(captured.HasAttribute("data-for"));
        Assert.Equal(RmlXmlDataKind.InnerXml, raw?.Kind);
        Assert.Equal("<span id=\"raw-child\"/>", raw?.Text);
        Assert.Equal(raw?.Text, captured.GetAttribute("rmlui-inner-rml"));
        Assert.Empty(captured.InnerRml);
        Assert.Equal("parent", document["visible"].Parent?.GetAttribute("id"));
    }

    private sealed class XmlFactoryProbe : IRmlCustomElement
    {
        public int ChildrenAdded { get; private set; }
        public void OnChildAdded(RmlElementChildChange child)
        {
            if (child.Depth == 1) ChildrenAdded++;
        }
    }

    [Theory]
    [InlineData("unknown", "div", false)]
    [InlineData("select", "div", false)]
    [InlineData("input", "select", false)]
    [InlineData("input", "div", true)]
    public void InvalidOpeningElementSelectionsLeaveTheContextUsable(string tag, string parent, bool useParent)
    {
        using var ui = RmlUi.Create();
        ui.RegisterXmlNodeHandler("search-box", new(_ => useParent ? RmlXmlNodeCreation.UseParent : RmlXmlNodeCreation.CreateElement)
        {
            SelectElementTag = _ => tag
        });
        using var context = ui.CreateContext("invalid-xml-element-selector", 100, 100);
        Assert.Throws<RmlException>(() => context.LoadDocumentFromMemory(
            $"<rml><body><{parent}><search-box/></{parent}></body></rml>"));
        Assert.Equal(0, context.DocumentCount);
        using var recovered = context.LoadDocumentFromMemory("<rml><body><input id='result' type='text' value='flight'/></body></rml>");
        Assert.Equal("flight", recovered["result"].Value);
    }

    [Fact]
    public void OpeningSelectorUsesOwnedSnapshotAndSelectsNativeChildHandlersPerElement()
    {
        using var ui = RmlUi.Create();
        var observed = new List<string>();
        var explicitTags = new List<string>();
        RmlXmlElementStart? previousStart = null;
        RmlXmlElementStart? retained = null;
        ui.RegisterXmlNodeHandler("observe-node", new(start =>
        {
            observed.Add(start.Name);
            return RmlXmlNodeCreation.CreateElement;
        }) { ChildHandler = "observe-node" });
        ui.RegisterXmlNodeHandler("explicit-node", new(start =>
        {
            explicitTags.Add(start.Name);
            return RmlXmlNodeCreation.CreateElement;
        }));
        ui.RegisterXmlNodeHandler("switch-node", new(start =>
        {
            previousStart = start;
            return RmlXmlNodeCreation.UseParent;
        })
        {
            ChildHandler = "observe-node",
            IncludeParserContext = true,
            SelectChildHandler = start =>
            {
                Assert.Same(previousStart, start);
                Assert.Equal("body", start.ParserContext?.Frame.TagName);
                retained = start;
                return start.Attributes["mode"] switch
                {
                    "default" => RmlXmlChildHandlerSelection.UseDefault,
                    "named" => RmlXmlChildHandlerSelection.UseManaged("OBSERVE-NODE"),
                    _ => RmlXmlChildHandlerSelection.UseConfigured,
                };
            },
        });
        using var context = ui.CreateContext("dynamic-child-handler", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body>
                <switch-node mode="named"><named-child/><explicit-node><explicit-grandchild/></explicit-node><restored/></switch-node>
                <switch-node mode="default"><default-child id="default"/></switch-node>
                <switch-node mode="fallback"><configured-child/></switch-node>
                <outside id="outside"/>
            </body></rml>
            """);
        Assert.Equal(["named-child", "restored", "configured-child"], observed);
        Assert.Equal(["explicit-node"], explicitTags);
        Assert.Equal("default-child", document["default"].TagName);
        Assert.Equal("outside", document["outside"].TagName);
        Assert.Equal("fallback", retained?.Attributes["mode"]);
        Assert.Equal("body", retained?.ParserContext?.Frame.TagName);
    }

    [Fact]
    public void TransparentGroupInHeadCollectsNativeResourcesAndRestoresTheParentHandler()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryGetXmlNodeHandler("head", out var managed));
        Assert.Null(managed);
        RmlXmlNodeContext? closing = null;
        int explicitCalls = 0;
        ui.RegisterXmlNodeHandler("resource-group", new(_ => RmlXmlNodeCreation.UseParent,
            end => closing = end.ParserContext)
        {
            IncludeParserContext = true,
            SelectChildHandler = _ => RmlXmlChildHandlerSelection.UseHead
        });
        ui.RegisterXmlNodeHandler("resource-marker", new(_ =>
        {
            explicitCalls++;
            return RmlXmlNodeCreation.UseParent;
        }));

        using var context = ui.CreateContext("xml-head-group", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head>
              <resource-group>
                <title>Flight plan</title>
                <resource-marker/>
                <script src="scripts/prepare.lua"/>
                <style>#panel { display: block; width: 43px; }</style>
              </resource-group>
              <style>#panel { height: 27px; }</style>
            </head><body><div id="panel"/></body></rml>
            """, "views/flight.rml").Show();
        context.Update();

        Assert.Equal(1, explicitCalls);
        Assert.NotNull(closing);
        Assert.Equal("head", closing.Frame.TagName);
        Assert.Equal("Flight plan", closing.Header.Title);
        Assert.Equal("views/scripts/prepare.lua", Assert.Single(closing.Header.Scripts).Path);
        Assert.True(Assert.Single(closing.Header.StyleSheets).IsInline);
        Assert.Equal("Flight plan", document.Title);
        Assert.Equal(43, document["panel"].Bounds.Width);
        Assert.Equal(27, document["panel"].Bounds.Height);
    }

    [Fact]
    public void TransparentGroupInTextAreaUsesNativeTranslatedValueAndRestoresTheParentHandler()
    {
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(new TextAreaTranslator()).Build();
        Assert.True(ui.TryGetXmlNodeHandler("TEXTAREA", out var native));
        Assert.Null(native);
        ui.RegisterXmlNodeHandler("value-group", new(_ => RmlXmlNodeCreation.UseParent)
        {
            SelectChildHandler = _ => RmlXmlChildHandlerSelection.UseTextArea
        });
        var markers = new List<string>();
        ui.RegisterXmlNodeHandler("value-marker", new(start =>
        {
            markers.Add(start.Name);
            return RmlXmlNodeCreation.UseParent;
        }));

        using var context = ui.CreateContext("xml-textarea-group", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body>
              <textarea id="grouped"><value-group><value-part id="part">Flight plan</value-part><value-marker/></value-group></textarea>
              <textarea id="restored"><value-group><value-part>First</value-part></value-group><value-part>Last</value-part></textarea>
              <value-part id="outside">Ordinary markup</value-part>
            </body></rml>
            """);

        Assert.Equal("Translated flight plan", document["grouped"].Value);
        Assert.Equal("Last", document["restored"].Value);
        Assert.Equal(["value-marker"], markers);
        Assert.Null(document.GetById("part"));
        Assert.Equal("Ordinary markup", document["outside"].TextContent);
    }

    [Theory]
    [InlineData("<rml><body><group/></body></rml>", true, false)]
    [InlineData("<rml><body><textarea><value-part><group/></value-part></textarea></body></rml>", true, false)]
    [InlineData("<rml><body><textarea><group/></textarea></body></rml>", false, false)]
    [InlineData("<rml><body><textarea><group/></textarea></body></rml>", true, true)]
    public void TextAreaSelectionRequiresAnExplicitTransparentGroupInsideANativeTextArea(string markup, bool transparent, bool named)
    {
        using var ui = RmlUi.Create();
        ui.RegisterXmlNodeHandler("group", new(_ => transparent ? RmlXmlNodeCreation.UseParent : RmlXmlNodeCreation.CreateElement)
        {
            SelectChildHandler = _ => named ? RmlXmlChildHandlerSelection.UseManaged("textarea") : RmlXmlChildHandlerSelection.UseTextArea
        });
        using var context = ui.CreateContext("invalid-textarea-selection", 100, 100);
        Assert.Throws<RmlException>(() => context.LoadDocumentFromMemory(markup));
        Assert.Equal(0, context.DocumentCount);
        using var recovered = context.LoadDocumentFromMemory("<rml><body><textarea id='recovered'>Recovered</textarea></body></rml>");
        Assert.Equal("Recovered", recovered["recovered"].Value);
    }

    private sealed class TextAreaTranslator : IRmlSystemInterface
    {
        public (string Text, int Count)? TranslateString(string input) =>
            input == "Flight plan" ? ("Translated flight plan", 1) : null;
    }

    [Theory]
    [InlineData("<rml><body><group/></body></rml>", true, false)]
    [InlineData("<rml><head><group/></head><body/></rml>", false, false)]
    [InlineData("<rml><head><group/></head><body/></rml>", true, true)]
    public void HeadSelectionRequiresAnExplicitTransparentGroupInsideTheDocumentHead(string markup, bool transparent, bool named)
    {
        using var ui = RmlUi.Create();
        ui.RegisterXmlNodeHandler("group", new(_ => transparent ? RmlXmlNodeCreation.UseParent : RmlXmlNodeCreation.CreateElement)
        {
            SelectChildHandler = _ => named ? RmlXmlChildHandlerSelection.UseManaged("head") : RmlXmlChildHandlerSelection.UseHead
        });
        using var context = ui.CreateContext("invalid-head-selection", 100, 100);
        Assert.Throws<RmlException>(() => context.LoadDocumentFromMemory(markup));
        Assert.Equal(0, context.DocumentCount);
        using var recovered = context.LoadDocumentFromMemory("<rml><head><title>Recovered</title></head><body/></rml>");
        Assert.Equal("Recovered", recovered.Title);
    }

    [Theory]
    [InlineData("head")]
    [InlineData("missing-handler")]
    public void OpeningSelectorRejectsBuiltInAndUnknownHandlersAndTheNextDocumentCanLoad(string tag)
    {
        using var ui = RmlUi.Create();
        var registered = false;
        ui.RegisterXmlNodeHandler("selector-error", new()
        {
            SelectChildHandler = _ => registered ? RmlXmlChildHandlerSelection.UseDefault : RmlXmlChildHandlerSelection.UseManaged(tag)
        });
        using var context = ui.CreateContext("invalid-child-selection", 100, 100);
        const string markup = "<rml><body><selector-error><div id='inside'/></selector-error></body></rml>";
        Assert.Throws<RmlException>(() => context.LoadDocumentFromMemory(markup));
        registered = true;
        using var recovered = context.LoadDocumentFromMemory(markup);
        Assert.Equal("div", recovered["inside"].TagName);
    }

    [Fact]
    public void ThrowingChildSelectorPreservesTheOpeningDecisionAndAllowsRetry()
    {
        using var ui = RmlUi.Create();
        var error = new InvalidOperationException("The child selector failed.");
        var fail = true;
        int endCalls = 0;
        ui.RegisterXmlNodeHandler("selector-throw", new(_ => RmlXmlNodeCreation.UseParent, _ => endCalls++)
        {
            SelectChildHandler = _ => fail ? throw error : RmlXmlChildHandlerSelection.UseDefault
        });
        using var context = ui.CreateContext("throwing-child-selector", 100, 100);
        const string fragment = "<selector-throw><div id='inside'/></selector-throw>";
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() =>
            context.LoadDocumentFromMemory("<rml><body>" + fragment + "</body></rml>")));
        Assert.Equal(0, context.DocumentCount);
        Assert.Equal(0, endCalls);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='host'/></body></rml>");
        var host = document["host"];
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => host.SetInnerRml(fragment)));
        Assert.Empty(host.GetElementsByTagName("selector-throw"));
        Assert.Equal(0, endCalls);
        fail = false;
        host.SetInnerRml(fragment);
        Assert.Single(host.GetElementsByTagName("div"));
        Assert.Equal(1, endCalls);
    }

    [Fact]
    public void ChildHandlerInheritsUntilTheNativeParserRestoresTheParentFrame()
    {
        using var ui = RmlUi.Create();
        var inheritedTags = new List<string>();
        var explicitTags = new List<string>();
        var inheritedData = new List<RmlXmlNodeData>();
        var inheritedEnds = new List<RmlXmlNodeEnd>();
        ui.RegisterXmlNodeHandler("inherit-handler", new(start =>
        {
            inheritedTags.Add(start.Name);
            return RmlXmlNodeCreation.CreateElement;
        }, inheritedEnds.Add, data =>
        {
            if (data.Text == "direct text") inheritedData.Add(data);
            return RmlXmlNodeDataAction.Forward;
        }) { ChildHandler = "INHERIT-HANDLER", IncludeParserContext = true });
        ui.RegisterXmlNodeHandler("plain-handler", new(start =>
        {
            explicitTags.Add(start.Name);
            return RmlXmlNodeCreation.CreateElement;
        }));
        Assert.Throws<RmlException>(() => ui.RegisterXmlNodeHandler("wrapper-handler", new()
        {
            ChildHandler = "head"
        }));
        ui.RegisterXmlNodeHandler("wrapper-handler", new() { ChildHandler = "inherit-handler" });
        using var context = ui.CreateContext("xml-child-handler", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body>
                <wrapper-handler><inner><nested>direct text</nested><plain-handler><defaulted/></plain-handler><restored/></inner></wrapper-handler>
                <outside id="outside"/>
            </body></rml>
            """);
        Assert.Equal(["inner", "nested", "restored"], inheritedTags);
        Assert.Equal(["plain-handler"], explicitTags);
        var nested = Assert.Single(inheritedData);
        Assert.Equal("inherit-handler", nested.OpeningName);
        Assert.Equal("nested", nested.ParserContext?.Frame.TagName);
        Assert.Equal("inherit-handler", Assert.Single(inheritedEnds, e => e.ClosingName == "nested").OpeningName);
        Assert.Equal("outside", document["outside"].TagName);
    }

    [Fact]
    public void HandlesNativeStartDataAndEndWithOrdinaryBuiltInParsing()
    {
        var starts = new List<RmlXmlElementStart>();
        var data = new List<RmlXmlNodeData>();
        var ends = new List<RmlXmlNodeEnd>();
        using var ui = RmlUi.Create();
        ui.RegisterXmlNodeHandler("FLIGHT-LINE", new(
            OnStart: start => { starts.Add(start); return RmlXmlNodeCreation.CreateElement; },
            OnEnd: ends.Add,
            OnData: entry => { data.Add(entry); return RmlXmlNodeDataAction.Suppress; }));
        using var context = ui.CreateContext("xml-handler-controls", 320, 240);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><title>Flight plan</title><style>flight-line { display: block; width: 42px; }</style></head>
            <body><flight-line id="line" label="Air &amp; Sea">discard me<strong>kept</strong></flight-line>
            <select id="destination"><option value="one">One</option><option value="two">Two</option></select>
            <tabset id="tabs"><tabs><tab>Plan</tab></tabs><panels><panel>Details</panel></panels></tabset>
            </body></rml>
            """, "views/flight.rml").Show();
        context.Update();

        Assert.Equal("Flight plan", document.Title);
        Assert.Equal(42, document["line"].Bounds.Width);
        Assert.Equal("kept", document["line"].TextContent);
        Assert.Equal(2, document["destination"].OptionCount);
        Assert.Equal(1, document["tabs"].TabCount);
        var opened = Assert.Single(starts);
        Assert.Equal("flight-line", opened.Name);
        Assert.Equal("Air & Sea", opened.Attributes["label"]);
        Assert.Equal("views/flight.rml", opened.Location.SourceUrl);
        var contents = Assert.Single(data);
        Assert.Equal("flight-line", contents.OpeningName);
        Assert.Equal("discard me", contents.Text);
        Assert.Equal(RmlXmlDataKind.Text, contents.Kind);
        var closed = Assert.Single(ends);
        Assert.Equal("flight-line", closed.OpeningName);
        Assert.Equal("flight-line", closed.ClosingName);
        Assert.Equal(opened.Location.SourceUrl, closed.Location.SourceUrl);
        Assert.Null(opened.ParserContext);
        Assert.Null(contents.ParserContext);
        Assert.Null(closed.ParserContext);
    }

    [Fact]
    public void StreamNodeDataKeepsTheNativeSourceUrlAndClassificationAfterDisposal()
    {
        const string prefix = "unused stream bytes";
        const string source = "views/航空/flight.rml";
        const string sourceOverride = "views/地図/override.rml";
        const string markup = """
            <rml><head><title>Flight plan</title></head><body>
            <route-name id="route">航空</route-name>
            <route-literal id="literal">飛行 &amp; a < b</route-literal>
            </body></rml>
            """;
        var snapshots = new List<RmlXmlNodeData>();
        using (var ui = RmlUi.Create())
        using (var context = ui.CreateContext("xml-stream-source", 100, 100))
        using (var stream = RmlMemoryStream.FromReadOnly(Encoding.UTF8.GetBytes(prefix + markup), source))
        {
            var handler = new RmlXmlNodeHandler(OnData: data =>
            {
                Assert.Throws<InvalidOperationException>(() => context.DocumentCount);
                snapshots.Add(data);
                return data.Kind == RmlXmlDataKind.CData ? RmlXmlNodeDataAction.Suppress : RmlXmlNodeDataAction.Forward;
            });
            ui.RegisterPersistentXmlCDataTag("ROUTE-LITERAL")
                .RegisterXmlNodeHandler("route-literal", handler)
                .RegisterXmlNodeHandler("route-name", handler);

            stream.Position = prefix.Length;
            using (var document = context.LoadDocument(stream))
            {
                Assert.Equal("航空", document["route"].TextContent);
                Assert.Empty(document["literal"].TextContent);
            }
            Assert.True(stream.CanRead);
            Assert.Equal(stream.Length, stream.Position);

            stream.Position = prefix.Length;
            using (var document = context.LoadDocument(stream, sourceOverride))
                Assert.Equal("航空", document["route"].TextContent);
            Assert.True(stream.CanRead);
            Assert.Equal(source, stream.SourceUrl);
        }

        Assert.Equal(
        [
            (source, "route-name", "航空", RmlXmlDataKind.Text),
            (source, "route-literal", "飛行 &amp; a < b", RmlXmlDataKind.CData),
            (sourceOverride, "route-name", "航空", RmlXmlDataKind.Text),
            (sourceOverride, "route-literal", "飛行 &amp; a < b", RmlXmlDataKind.CData)
        ], snapshots.Select(data => (data.Location.SourceUrl, data.OpeningName, data.Text, data.Kind)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SnapshotsNativeFramesAndAccumulatedHeaderWithoutBorrowingParserState(bool useParent)
    {
        var starts = new List<RmlXmlElementStart>();
        var ends = new List<RmlXmlNodeEnd>();
        var data = new List<RmlXmlNodeData>();
        using (var ui = RmlUi.CreateBuilder().WithFileInterface(path =>
        {
            var text = path switch
            {
                "views/templates/launch.rml" => "<template name='launch'><head></head><body></body></template>",
                "views/styles/runway.rcss" => "div { display: block; }",
                _ => null
            };
            return text is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(text));
        }).Build())
        {
            ui.RegisterXmlNodeHandler("probe-frame", new(
                OnStart: entry =>
                {
                    starts.Add(entry);
                    return useParent || entry.ParserContext?.Frame.TagName == "head"
                        ? RmlXmlNodeCreation.UseParent : RmlXmlNodeCreation.CreateElement;
                },
                OnEnd: ends.Add,
                OnData: entry => { data.Add(entry); return RmlXmlNodeDataAction.Forward; })
                { IncludeParserContext = true });
            using var context = ui.CreateContext("xml-parser-context", 140, 80);
            using var document = context.LoadDocumentFromMemory("""
                <rml>
                <head>
                <title>航空</title>
                <probe-frame/>
                <link type="text/template" href="templates/launch.rml"/>
                <link type="text/rcss" href="styles/runway.rcss"/>
                <style>#parent { width: 23px; }</style>
                <script src="scripts/runway.lua"/>
                <script>prepare()</script>
                </head>
                <body><div id="parent"><probe-frame id="node">こんにちは</probe-frame></div></body>
                </rml>
                """, "views/runway.rml").Show();
            context.Update();
            Assert.Equal("こんにちは", document["parent"].TextContent);
            Assert.Equal(23f, document["parent"].Bounds.Width);
        }

        Assert.Equal(2, starts.Count);
        var head = Assert.IsType<RmlXmlNodeContext>(starts[0].ParserContext);
        Assert.Equal("head", head.Frame.TagName);
        Assert.Equal("航空", head.Header.Title);
        Assert.Empty(head.Header.TemplateResources);
        Assert.Empty(head.Header.StyleSheets);
        Assert.Empty(head.Header.Scripts);

        var body = Assert.IsType<RmlXmlNodeContext>(starts[1].ParserContext);
        Assert.Equal("div", body.Frame.TagName);
        Assert.Equal("div", body.Frame.ElementTagName);
        Assert.Equal("parent", body.Frame.ElementId);
        Assert.True(body.Frame.HasNodeHandler);
        Assert.True(body.Frame.HasChildHandler);
        Assert.Equal("views/runway.rml", body.Header.SourceUrl);
        Assert.Equal("航空", body.Header.Title);
        Assert.Equal("templates/launch.rml", Assert.Single(body.Header.TemplateResources));
        Assert.Collection(body.Header.StyleSheets,
            linked => Assert.Equal(new("views/styles/runway.rcss", null, 0), linked),
            inline => Assert.Equal(new("views/runway.rml", "#parent { width: 23px; }", 7), inline));
        Assert.Collection(body.Header.Scripts,
            linked => Assert.Equal(new("views/scripts/runway.lua", null, 0), linked),
            inline => Assert.Equal(new("views/runway.rml", "prepare()", 9), inline));

        var dataFrame = Assert.IsType<RmlXmlNodeContext>(Assert.Single(data).ParserContext).Frame;
        Assert.Equal("probe-frame", dataFrame.TagName);
        Assert.Equal(useParent ? "div" : "probe-frame", dataFrame.ElementTagName);
        Assert.Equal(useParent ? "parent" : "node", dataFrame.ElementId);
        Assert.Equal(body.Frame, Assert.IsType<RmlXmlNodeContext>(ends[1].ParserContext).Frame);
    }

    [Fact]
    public void CanUseExistingParentAndRegistrationEndsAtShutdown()
    {
        const string markup = "<rml><body><flight-group id='wrapper'><strong id='child'>Ready</strong></flight-group></body></rml>";
        int calls = 0;
        using (var ui = RmlUi.Create())
        {
            ui.RegisterXmlNodeHandler("flight-group", new(OnStart: _ => { calls++; return RmlXmlNodeCreation.UseParent; }));
            using var context = ui.CreateContext("xml-handler-first", 320, 240);
            using var document = context.LoadDocumentFromMemory(markup);
            Assert.Null(document.GetById("wrapper"));
            Assert.Equal("Ready", document["child"].TextContent);
            Assert.Equal(1, calls);
        }

        using var next = RmlUi.Create();
        using var nextContext = next.CreateContext("xml-handler-next", 320, 240);
        using var nextDocument = nextContext.LoadDocumentFromMemory(markup);
        Assert.Equal("Ready", nextDocument["wrapper"].TextContent);
        Assert.Equal(1, calls);
        Assert.Same(next, next.RegisterXmlNodeHandler("flight-group", new()));
    }

    [Fact]
    public void RemovingAManagedHandlerRestoresInheritanceAndAllowsRegistrationAgain()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("xml-handler-removal", 100, 100);
        const string markup = """
            <rml><head><title>Built-in head</title></head><body>
                <parent-handler id="parent"><flight-group id="group">Ready</flight-group></parent-handler>
                <flight-group id="outside">Outside</flight-group>
                <textarea id="notes">Built-in text</textarea>
                <flight-code>a < b</flight-code>
            </body></rml>
            """;
        var inheritedTags = new List<string>();
        var literals = new List<RmlXmlNodeData>();
        var original = new RmlXmlNodeHandler(OnStart: _ =>
        {
            Assert.Throws<InvalidOperationException>(() => ui.TryUnregisterXmlNodeHandler("flight-group"));
            return RmlXmlNodeCreation.UseParent;
        }) { ChildHandler = "FLIGHT-GROUP" };
        ui.RegisterXmlNodeHandler("parent-handler", new(OnStart: start =>
        {
            inheritedTags.Add(start.Name);
            return RmlXmlNodeCreation.CreateElement;
        }) { ChildHandler = "parent-handler" }).RegisterXmlNodeHandler("flight-group", original);
        ui.RegisterPersistentXmlCDataTag("flight-code").RegisterXmlNodeHandler("flight-code", new(OnData: data =>
        {
            literals.Add(data);
            return RmlXmlNodeDataAction.Suppress;
        }));

        using var first = context.LoadDocumentFromMemory(markup);
        Assert.Null(first.GetById("group"));
        Assert.Equal(["parent-handler"], inheritedTags);
        inheritedTags.Clear();
        literals.Clear();

        Assert.False(ui.TryUnregisterXmlNodeHandler("HEAD"));
        Assert.True(ui.TryUnregisterXmlNodeHandler("FLIGHT-GROUP"));
        Assert.False(ui.TryUnregisterXmlNodeHandler("flight-group"));
        Assert.False(ui.TryGetXmlNodeHandler("flight-group", out var removed));
        Assert.Null(removed);

        using var fallback = context.LoadDocumentFromMemory(markup);
        Assert.Equal(["parent-handler", "flight-group"], inheritedTags);
        Assert.Equal("Ready", fallback["group"].TextContent);
        Assert.Equal("Outside", fallback["outside"].TextContent);
        Assert.Equal("Built-in head", fallback.Title);
        Assert.Equal("Built-in text", fallback["notes"].Value);
        var literal = Assert.Single(literals);
        Assert.Equal("a < b", literal.Text);
        Assert.Equal(RmlXmlDataKind.CData, literal.Kind);
        Assert.Null(first.GetById("group"));
        Assert.Equal("Ready", first["parent"].TextContent);

        int replacements = 0;
        ui.RegisterXmlNodeHandler("flight-group", new(OnStart: _ =>
        {
            replacements++;
            return RmlXmlNodeCreation.UseParent;
        }));
        using var latest = context.LoadDocumentFromMemory(markup);
        Assert.Null(latest.GetById("group"));
        Assert.Equal(2, replacements);
        Assert.Equal("Ready", fallback["group"].TextContent);
    }

    [Fact]
    public void RejectsRemovalWhileAnotherHandlerDependsOnTheRegistration()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("xml-handler-dependency", 100, 100);
        var handled = new List<string>();
        var child = new RmlXmlNodeHandler(OnStart: start =>
        {
            handled.Add(start.Name);
            return RmlXmlNodeCreation.CreateElement;
        });
        var parent = new RmlXmlNodeHandler { ChildHandler = "CHILD-HANDLER" };
        ui.RegisterXmlNodeHandler("child-handler", child).RegisterXmlNodeHandler("parent-handler", parent);

        Assert.Throws<RmlException>(() => ui.TryUnregisterXmlNodeHandler("Child-Handler"));
        Assert.True(ui.TryGetXmlNodeHandler("child-handler", out var retainedChild));
        Assert.Same(child, retainedChild);
        Assert.True(ui.TryGetXmlNodeHandler("parent-handler", out var retainedParent));
        Assert.Same(parent, retainedParent);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><parent-handler><ordinary id='item'/></parent-handler></body></rml>");
        Assert.Equal("ordinary", Assert.Single(handled));
        Assert.Equal("ordinary", document["item"].TagName);

        Assert.True(ui.TryUnregisterXmlNodeHandler("parent-handler"));
        Assert.True(ui.TryUnregisterXmlNodeHandler("child-handler"));
        Assert.False(ui.TryGetXmlNodeHandler("child-handler", out _));
    }

    [Fact]
    public void MalformedUtf16CannotAliasALiteralReplacementCharacterHandler()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("xml-handler-utf8-keys", 100, 100);
        const string literalTag = "child-\uFFFD";
        const string malformedTag = "child-\uD800";
        var handled = new List<string>();
        var childHandler = new RmlXmlNodeHandler(OnStart: start =>
        {
            handled.Add(start.Name);
            return RmlXmlNodeCreation.CreateElement;
        });

        Assert.Throws<EncoderFallbackException>(() => ui.RegisterXmlNodeHandler(malformedTag, childHandler));
        ui.RegisterXmlNodeHandler(literalTag, childHandler);
        Assert.Throws<EncoderFallbackException>(() =>
            ui.RegisterXmlNodeHandler("invalid-child", new() { ChildHandler = malformedTag }));
        Assert.False(ui.TryGetXmlNodeHandler("invalid-child", out _));
        Assert.Throws<EncoderFallbackException>(() => RmlXmlChildHandlerSelection.UseManaged(malformedTag));

        var selection = RmlXmlChildHandlerSelection.UseManaged(literalTag);
        var parentHandler = new RmlXmlNodeHandler { ChildHandler = literalTag, SelectChildHandler = _ => selection };
        ui.RegisterXmlNodeHandler("parent-handler", parentHandler);
        Assert.Throws<EncoderFallbackException>(() => ui.TryGetXmlNodeHandler(malformedTag, out _));
        Assert.Throws<EncoderFallbackException>(() => ui.ReplaceXmlNodeHandler(malformedTag, new()));
        Assert.Throws<EncoderFallbackException>(() =>
            ui.ReplaceXmlNodeHandler("parent-handler", parentHandler with { ChildHandler = malformedTag }));
        Assert.Throws<EncoderFallbackException>(() => ui.TryUnregisterXmlNodeHandler(malformedTag));
        Assert.Throws<RmlException>(() => ui.TryUnregisterXmlNodeHandler(literalTag));
        Assert.True(ui.TryGetXmlNodeHandler(literalTag, out var retained));
        Assert.Same(childHandler, retained);

        using var document = context.LoadDocumentFromMemory(
            "<rml><body><parent-handler><ordinary id='item'/></parent-handler></body></rml>");
        Assert.Equal("ordinary", Assert.Single(handled));
        Assert.Equal("ordinary", document["item"].TagName);
        Assert.True(ui.TryUnregisterXmlNodeHandler("parent-handler"));
        Assert.True(ui.TryUnregisterXmlNodeHandler(literalTag));
    }

    [Fact]
    public void VisitorFailurePreservesExceptionAndDiscardsIncompleteDocument()
    {
        var failure = new InvalidOperationException("XML handler failure.");
        var ended = new List<RmlXmlNodeEnd>();
        bool fail = true;
        using var ui = RmlUi.Create();
        ui.RegisterXmlNodeHandler("flight-slot", new(
            OnStart: _ => fail ? throw failure : RmlXmlNodeCreation.CreateElement,
            OnEnd: ended.Add));
        using var context = ui.CreateContext("xml-handler-error", 320, 240);
        const string markup = "<rml><body><flight-slot id='slot'>Ready</flight-slot></body></rml>";

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => context.LoadDocumentFromMemory(markup)));
        Assert.Equal(0, context.DocumentCount);
        Assert.Empty(ended);

        fail = false;
        using var document = context.LoadDocumentFromMemory(markup);
        Assert.Equal("Ready", document["slot"].TextContent);
        Assert.Equal("flight-slot", Assert.Single(ended).ClosingName);
    }

    [Fact]
    public void PersistentCDataRulesStillClassifyCustomNodeContents()
    {
        var data = new List<RmlXmlNodeData>();
        using var ui = RmlUi.Create();
        ui.RegisterPersistentXmlCDataTag("flight-code").RegisterXmlNodeHandler("flight-code", new(OnData: entry =>
        {
            data.Add(entry);
            return RmlXmlNodeDataAction.Suppress;
        }));
        using var context = ui.CreateContext("xml-handler-cdata", 320, 240);
        using var document = context.LoadDocumentFromMemory("<rml><body><flight-code id='code'>a < b</flight-code></body></rml>");
        Assert.Empty(document["code"].TextContent);
        var contents = Assert.Single(data);
        Assert.Equal("a < b", contents.Text);
        Assert.Equal(RmlXmlDataKind.CData, contents.Kind);
    }

    [Theory]
    [InlineData("head")]
    [InlineData("title")]
    [InlineData("select")]
    [InlineData("option")]
    [InlineData("tabs")]
    [InlineData("svg")]
    [InlineData("lottie")]
    [InlineData("flight slot")]
    public void RefusesReservedOrInvalidNames(string name)
    {
        using var ui = RmlUi.Create();
        Assert.Throws<RmlException>(() => ui.RegisterXmlNodeHandler(name, new()));
    }

    [Fact]
    public void RefusesDuplicateRegistrationRegardlessOfAsciiCase()
    {
        using var ui = RmlUi.Create();
        ui.RegisterXmlNodeHandler("Flight-Slot", new());
        Assert.Throws<RmlException>(() => ui.RegisterXmlNodeHandler("flight-slot", new()));
    }

    [Fact]
    public void ReplacesCallbacksBetweenParsesAndKeepsTheActiveFramesConsistent()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("replace-xml-handler", 100, 100);
        const string markup = "<rml><body><mutable-node id='slot'>contents<inherited id='child'/></mutable-node></body></rml>";
        var calls = new List<string>();
        var replacement = new RmlXmlNodeHandler(
            start =>
            {
                calls.Add($"new start {start.Name}");
                Assert.Equal("body", start.ParserContext?.Frame.TagName);
                return RmlXmlNodeCreation.UseParent;
            },
            end => calls.Add($"new end {end.ClosingName}"),
            data =>
            {
                calls.Add($"new data {data.Text}");
                Assert.Equal("mutable-node", data.ParserContext?.Frame.TagName);
                return RmlXmlNodeDataAction.Suppress;
            })
        {
            IncludeParserContext = true,
            ChildHandler = "MUTABLE-NODE",
            SelectChildHandler = _ => RmlXmlChildHandlerSelection.UseDefault
        };
        var original = new RmlXmlNodeHandler(
            start =>
            {
                calls.Add($"old start {start.Name}");
                Assert.Null(start.ParserContext);
                if (start.Name == "mutable-node")
                    Assert.Throws<InvalidOperationException>(() => ui.ReplaceXmlNodeHandler("mutable-node", replacement));
                return RmlXmlNodeCreation.CreateElement;
            },
            end => calls.Add($"old end {end.ClosingName}"),
            data =>
            {
                calls.Add($"old data {data.Text}");
                return RmlXmlNodeDataAction.Forward;
            })
        {
            ChildHandler = "mutable-node"
        };
        ui.RegisterXmlNodeHandler("mutable-node", original);

        using var first = context.LoadDocumentFromMemory(markup);
        Assert.Equal(["old start mutable-node", "old data contents", "old start inherited", "old end inherited", "old end mutable-node"], calls);
        Assert.Equal("contents", first["slot"].TextContent);
        Assert.True(ui.TryGetXmlNodeHandler("mutable-node", out var before));
        Assert.Same(original, before);

        calls.Clear();
        Assert.Same(ui, ui.ReplaceXmlNodeHandler("Mutable-Node", replacement));
        Assert.True(ui.TryGetXmlNodeHandler("MUTABLE-NODE", out var after));
        Assert.Same(replacement, after);
        using var second = context.LoadDocumentFromMemory(markup);
        Assert.Equal(["new start mutable-node", "new data contents", "new end mutable-node"], calls);
        Assert.Equal("body", second["child"].Parent?.TagName);
        Assert.Equal("mutable-node", first["child"].Parent?.TagName);
    }

    [Fact]
    public void ReplacingNativeXmlHandlerSettingsPreservesDocumentsAndRollsBackOnFailure()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("replace-xml-settings", 100, 100);
        const string markup = "<rml><body><replacement-probe id='field' type='text' value='ready'/></body></rml>";
        ui.RegisterXmlNodeHandler("old-child", new());
        ui.RegisterXmlNodeHandler("new-child", new());
        var original = new RmlXmlNodeHandler { ChildHandler = "old-child" };
        ui.RegisterXmlNodeHandler("replacement-probe", original);
        ui.RegisterXmlNodeHandler("dependent", new() { ChildHandler = "replacement-probe" });
        using var first = context.LoadDocumentFromMemory(markup);
        Assert.Equal("replacement-probe", first["field"].TagName);

        var replacement = new RmlXmlNodeHandler
        {
            IncludeParserContext = true,
            ChildHandler = "new-child",
            SelectElementTag = start =>
            {
                Assert.Equal("body", start.ParserContext?.Frame.TagName);
                return "input";
            }
        };
        Assert.Same(ui, ui.ReplaceXmlNodeHandler("REPLACEMENT-PROBE", replacement));
        using var second = context.LoadDocumentFromMemory(markup);
        Assert.Equal("input", second["field"].TagName);
        Assert.Equal("ready", second["field"].Value);
        Assert.Equal("replacement-probe", first["field"].TagName);

        Assert.True(ui.TryUnregisterXmlNodeHandler("old-child"));
        Assert.Throws<RmlException>(() => ui.TryUnregisterXmlNodeHandler("new-child"));
        Assert.Throws<RmlException>(() => ui.TryUnregisterXmlNodeHandler("replacement-probe"));
        Assert.Throws<RmlException>(() => ui.ReplaceXmlNodeHandler("replacement-probe",
            new() { ChildHandler = "old-child" }));
        Assert.True(ui.TryGetXmlNodeHandler("replacement-probe", out var current));
        Assert.Same(replacement, current);
        Assert.Throws<RmlException>(() => ui.TryUnregisterXmlNodeHandler("new-child"));
        using var afterFailure = context.LoadDocumentFromMemory(markup);
        Assert.Equal("input", afterFailure["field"].TagName);
        Assert.Equal("ready", afterFailure["field"].Value);
    }

    [Theory]
    [InlineData("head")]
    [InlineData("title")]
    [InlineData("SELECT")]
    [InlineData("svg")]
    [InlineData("lottie")]
    [InlineData("unregistered-node")]
    public void ReplacesOnlyExplicitlyRegisteredManagedHandlers(string tag)
    {
        using var ui = RmlUi.Create();
        Assert.Throws<RmlException>(() => ui.ReplaceXmlNodeHandler(tag, new()));
    }
}
