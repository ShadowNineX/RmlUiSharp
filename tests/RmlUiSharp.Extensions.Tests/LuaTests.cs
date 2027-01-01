using System.Numerics;

namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class LuaTests
{
    [Fact]
    public void NamedDocumentRootsRetainLuaDocumentCreationAndScriptLoading()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().WithFileInterface(path => path switch
        {
            "views/alias.rml" => new MemoryStream("""
                <rml><head>
                  <script>alias_scripts = 'inline'</script>
                  <script src="alias.lua"/>
                </head><body id="lua-loaded"><lua-shell id="regular"/></body></rml>
                """u8.ToArray()),
            "views/alias.lua" => new MemoryStream("alias_scripts = alias_scripts .. '+external'"u8.ToArray()),
            _ => null
        }).WithDocumentScriptLoader(_ => false).Build()
            .RegisterDocumentRootTag("lua-shell");
        using var context = ui.CreateContext("lua-root-aliases", 200, 80);
        context.DocumentsBaseTag = "lua-shell";
        using var otherContext = ui.CreateContext("lua-default-roots", 200, 80);
        using var standard = otherContext.LoadDocumentFromMemory("<rml><body/></rml>");
        Assert.Equal("body", standard.Root.TagName);

        ui.ExecuteLua("""
            local ctx = rmlui.contexts['lua-root-aliases']
            local empty = assert(ctx:CreateDocument('lua-shell'))
            empty.title = 'Created in Lua'
            empty.id = 'lua-empty'
            assert(empty.tag_name == 'lua-shell')
            local loaded = assert(ctx:LoadDocument('views/alias.rml'))
            assert(loaded.tag_name == 'lua-shell' and loaded.id == 'lua-loaded')
            assert(alias_scripts == 'inline+external')
            """);

        Assert.Equal(2, context.DocumentCount);
        Assert.Equal("Created in Lua", context.GetDocument("lua-empty")?.Title);
        var loaded = Assert.IsType<RmlDocument>(context.GetDocument("lua-loaded"));
        Assert.Equal("lua-shell", loaded.Root.TagName);
        standard.ImportElement(loaded["regular"]).ReleaseDetached();
    }

    [Fact]
    public void ManagedInstancerReplacementLeavesActiveLuaTagSlotsAlone()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        int managedCreations = 0;
        ui.RegisterElementInstancer("shared-tag", _ => { managedCreations++; return null; });
        using var context = ui.CreateContext("lua-tag-managed-replacement", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='parent'/></body></rml>");
        ui.ExecuteLua("""
            local doc = rmlui.contexts['lua-tag-managed-replacement'].documents[1]
            rmlui:RegisterTag('shared-tag', ElementInstancer.new(function() return doc:CreateElement('span') end))
            """);

        Assert.Throws<RmlException>(() => ui.ReplaceElementInstancer("shared-tag", _ => { managedCreations++; return null; }));
        document["parent"].SetInnerRml("<shared-tag id='lua-owned'/>");
        Assert.Equal("span", document["lua-owned"].TagName);
        Assert.Equal(0, managedCreations);
    }

    [Fact]
    public void LuaTagInstancersStayRootedThroughCollectionReplacementAndExternalVmShutdown()
    {
        using var state = RmlLuaState.Create();
        using var ui = RmlUi.CreateBuilder().WithLua(state).Build();
        using var context = ui.CreateContext("lua-tag-lifetime", 200, 80);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><div id='first'/><div id='second'/><div id='failure'/></body></rml>").Show();

        ui.ExecuteLua("""
            local doc = rmlui.contexts['lua-tag-lifetime'].documents[1]
            local fallbackOk, fallbackError = pcall(function()
                rmlui:RegisterTag('*', ElementInstancer.new())
            end)
            assert(not fallbackOk and string.find(fallbackError, "fallback tag '*' is reserved", 1, true))
            rmlui:RegisterTag('lifetime-tag', ElementInstancer.new(function()
                local ok, err = pcall(function()
                    rmlui:RegisterTag('nested-tag', ElementInstancer.new())
                end)
                assert(not ok and string.find(err, 'during Lua element instancing', 1, true))
                local updated, message = pcall(function() rmlui.contexts['lua-tag-lifetime']:Update() end)
                assert(not updated and string.find(message, 'Cannot update an RmlUi context during Lua element instancing', 1, true))
                return doc:CreateElement('span')
            end))
            collectgarbage('collect')
            doc:GetElementById('first').inner_rml = '<lifetime-tag id="old"/>'
            assert(rmlui.contexts['lua-tag-lifetime']:Update())

            rmlui:RegisterTag('lifetime-failure', ElementInstancer.new(function() error('instancer failed') end))
            doc:GetElementById('failure').inner_rml = '<lifetime-failure id="failed"/>'
            assert(doc:GetElementById('failed') == nil)

            local replacement = ElementInstancer.new()
            replacement.InstanceElement = function() return doc:CreateElement('strong') end
            rmlui:RegisterTag('LIFETIME-TAG', replacement)
            saved_tag_instancer = replacement
            saved_unregistered_instancer = ElementInstancer.new()
            replacement = nil
            collectgarbage('collect')
            doc:GetElementById('second').inner_rml = '<lifetime-tag id="new"/>'
            """);

        Assert.Equal("span", document["old"].TagName);
        Assert.Equal("strong", document["new"].TagName);
        ui.Dispose();
        Assert.False(state.IsClosed);

        using var next = RmlUi.CreateBuilder().WithLua().Build();
        using var nextContext = next.CreateContext("lua-tag-next", 200, 80);
        using var nextDocument = nextContext.LoadDocumentFromMemory(
            "<rml><body><div id='parent'/></body></rml>").Show();
        next.ExecuteLua("""
            local doc = rmlui.contexts['lua-tag-next'].documents[1]
            rmlui:RegisterTag('lifetime-tag', ElementInstancer.new(function() return doc:CreateElement('em') end))
            """);

        state.Dispose();
        Assert.True(state.IsClosed);
        next.ExecuteLua("""
            local doc = rmlui.contexts['lua-tag-next'].documents[1]
            collectgarbage('collect')
            doc:GetElementById('parent').inner_rml = '<lifetime-tag id="current"/>'
            """);
        Assert.Equal("em", nextDocument["current"].TagName);
    }

    [Fact]
    public void LuaElementOwnersTransferOnceAndOwnedResultsAreReleasedBeforeTheHostStateCloses()
    {
        using var state = RmlLuaState.Create();
        var plugin = new LuaElementOwnershipPlugin();
        using var ui = RmlUi.CreateBuilder().WithLua(state).WithPlugin(plugin).Build();
        using var context = ui.CreateContext("lua-element-owners", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='parent'/></body></rml>");
        ui.ExecuteLua("""
            local doc = rmlui.contexts['lua-element-owners'].documents[1]
            local parent = doc:GetElementById('parent')
            local first = doc:CreateElement('span')
            local second = doc:CreateElement('strong')
            local firstAlias = assert(parent:AppendChild(first))
            assert(firstAlias.tag_name == 'span' and parent:AppendChild(first) == nil)
            local secondAlias = assert(parent:InsertBefore(second, firstAlias))
            assert(secondAlias.tag_name == 'strong' and parent:InsertBefore(second, firstAlias) == nil)
            local children = parent:QuerySelectorAll('*')
            assert(#children == 2 and children[1] == secondAlias and children[2] == firstAlias)

            detached_owner = doc:CreateElement('owned-detached')
            standalone_owner = Element.new('owned-standalone')
            assert(standalone_owner.tag_name == 'owned-standalone')
            collectgarbage('collect')
            """);

        Assert.DoesNotContain("owned-detached", plugin.Destroyed);
        Assert.DoesNotContain("owned-standalone", plugin.Destroyed);
        ui.Dispose();

        Assert.Equal(1, plugin.Destroyed.Count(tag => tag == "owned-detached"));
        Assert.Equal(1, plugin.Destroyed.Count(tag => tag == "owned-standalone"));
        Assert.False(state.IsClosed);
    }

    [Fact]
    public void LuaDefersUnrelatedOwnerCollectionUntilTheOutermostNativeElementCallReturns()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-element-call-owners", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><button id='outer'/><button id='inner'/></body></rml>").Show();
        ui.ExecuteLua("""
            local doc = rmlui.contexts['lua-element-call-owners'].documents[1]
            local outer = doc:GetElementById('outer')
            local inner = doc:GetElementById('inner')
            local owner = Element.new('temporary-owner')
            local borrowed = assert(owner:AppendChild(doc:CreateElement('span')))
            local completed = false

            inner:AddEventListener('click', function()
                owner = nil
                collectgarbage('collect')
                assert(borrowed.tag_name == 'span')
            end)
            outer:AddEventListener('click', function()
                inner:Click()
                assert(borrowed.tag_name == 'span')
                completed = true
            end)
            outer:Click()
            assert(completed)
            local ok, err = pcall(function() return borrowed.tag_name end)
            assert(not ok and string.find(err, 'RmlUi element has expired', 1, true))

            local badCall = pcall(function() outer:SetAttribute({}, 'invalid') end)
            assert(not badCall)
            local immediate = Element.new('next-owner')
            local nextBorrow = assert(immediate:AppendChild(doc:CreateElement('span')))
            immediate = nil
            collectgarbage('collect')
            assert(not pcall(function() return nextBorrow.tag_name end))
            """);
    }

    private sealed class LuaElementOwnershipPlugin : IRmlPlugin
    {
        public RmlPluginEvents Events => RmlPluginEvents.Element;
        public List<string> Destroyed { get; } = [];

        public void OnElementDestroy(RmlPluginElement element) => Destroyed.Add(element.TagName);
    }

    [Fact]
    public void LuaBorrowedEventAndParameterViewsExpireAfterNativeDispatch()
    {
        using var state = RmlLuaState.Create();
        using var ui = RmlUi.CreateBuilder().WithLua(state).Build();
        using var context = ui.CreateContext("lua-event-borrow", 200, 80);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body id='outer'><div id='target'/></body></rml>").Show();
        ui.RegisterEventType("borrow-check", interruptible: true, bubbles: true);
        ui.ExecuteLua("""
            local doc = rmlui.contexts['lua-event-borrow'].documents[1]
            local target = doc:GetElementById('target')
            local checked = 0
            local function assert_ended(f)
                local ok, err = pcall(f)
                assert(not ok and string.find(err, 'RmlUi event has ended', 1, true))
            end

            doc:AddEventListener('borrow-check', function(event)
                if kept_event then
                    local old = kept_event
                    assert(old ~= event)
                    assert_ended(function() return old.type end)
                end
                kept_event = event
                kept_parameters = event.parameters
                kept_next = debug.getmetatable(kept_parameters).__pairs(kept_parameters)
                assert(event.type == 'borrow-check' and event.target_element.id == 'target')
            end, true)
            target:AddEventListener('borrow-check', function(event)
                assert(event == kept_event and kept_event.current_element.id == 'target')
                assert(event ~= kept_parameters and kept_parameters ~= event)
                assert(kept_parameters.value == 'cargo')
                local key, value = kept_next()
                assert(key == 'value' and value == 'cargo')
                checked = checked + 1
                event:StopPropagation()
            end)
            doc:AddEventListener('borrow-check', function() outer_bubble = true end)

            for i = 1, 2 do
                target:DispatchEvent('borrow-check', { value = 'cargo' })
                assert(checked == i and outer_bubble == nil)
                assert_ended(function() return kept_event.type end)
                assert_ended(function() kept_event:StopPropagation() end)
                assert_ended(function() return kept_parameters.value end)
                assert_ended(kept_next)
            end
            """);

        ui.Dispose();
        Assert.False(state.IsClosed);
    }

    [Fact]
    public void LuaElementReadsPreserveConvertedValuesSelectionResultsAndDocumentKeys()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-receiver-reads", 320, 180);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body id="deck">
                <input id="line" type="text" value="flight"/>
                <textarea id="notes">flight</textarea>
            </body></rml>
            """).Show();
        context.Update();
        ui.RegisterEventType("receiver-check", interruptible: true, bubbles: true);
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        ui.ExecuteLua("""
            local context = rmlui.contexts['lua-receiver-reads']
            local documents = context.documents
            local next_document, owner = debug.getmetatable(documents).__pairs(documents)
            local key, doc = next_document(owner)
            assert(key == 'deck' and doc == documents[1])
            doc.title = 42
            assert(doc.title == '42')
            local line = Element.As.ElementFormControlInput(doc:GetElementById('line'))
            local notes = Element.As.ElementFormControlTextArea(doc:GetElementById('notes'))
            line.name = 123
            line:SetAttribute('data-code', 456)
            assert(line.name == '123' and line:GetAttribute('data-code') == '456')
            assert(line:GetAttribute('missing') == nil)
            for _, control in ipairs({line, notes}) do
                control:Focus()
                control:SetSelection(2, 5)
                local first, last, text = control:GetSelection()
                assert(first == 2 and last == 5 and text == 'lig')
            end
            local observed
            context:AddEventListener('receiver-check', function(_, element, document)
                observed = element.id .. ':' .. document.title
            end, line)
            line:DispatchEvent('receiver-check', {})
            collectgarbage('collect')
            assert(observed == 'line:42' and line:GetAttribute('data-code') == '456')
            """);
        Assert.Equal("42", document.Title);
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void LuaAndManagedDomAttributesRoundTripThroughTheSameNativeElement()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-dom-attributes", 200, 150);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>").Show();
        var target = document["target"];
        var vector = new Vector3(1, 2, 3);
        target.SetAttribute("data-enabled", true).SetAttribute("data-count", 7).SetAttribute("data-ratio", 1.25)
            .SetAttribute("data-title", "飛行🦊").SetAttribute("data-vector", vector).SetAttribute("data-remove", "old");
        var state = ui.GetLuaState();
        int depth = state.StackDepth;

        ui.ExecuteLua("""
            local doc = rmlui.contexts['lua-dom-attributes'].documents[1]
            local target = assert(doc:GetElementById('target'))
            local attrs = target.attributes
            assert(target:GetAttribute('data-enabled') == true and attrs['data-enabled'] == true)
            assert(target:GetAttribute('data-count') == 7 and attrs['data-count'] == 7)
            assert(target:GetAttribute('data-ratio') == 1.25 and attrs['data-ratio'] == 1.25)
            assert(target:GetAttribute('data-title') == '飛行🦊' and attrs['data-title'] == '飛行🦊')
            assert(target:GetAttribute('data-vector') == nil and attrs['data-vector'] == nil)

            assert(not pcall(function() target:SetAttribute('data-enabled', false) end))
            assert(attrs['data-enabled'] == true)
            target:SetAttribute('data-enabled', 'false')
            target:SetAttribute('data-count', 42)
            target:SetAttribute('data-ratio', '6.25')
            target:SetAttribute('data-title', '着陸🛬')
            target:RemoveAttribute('data-remove')
            assert(target:GetAttribute('data-count') == '42' and attrs['data-count'] == '42')
            assert(target:GetAttribute('data-remove') == nil)
            """);

        var stored = target.GetAttributes();
        Assert.Equal("false", Assert.IsType<string>(stored["data-enabled"]));
        Assert.Equal("42", Assert.IsType<string>(stored["data-count"]));
        Assert.Equal("6.25", Assert.IsType<string>(stored["data-ratio"]));
        Assert.False(target.GetAttribute("data-enabled", true));
        Assert.Equal(42, target.GetAttribute("data-count", -1));
        Assert.Equal(6.25, target.GetAttribute("data-ratio", -1d));
        Assert.Equal("着陸🛬", target.GetAttribute("data-title", ""));
        Assert.Equal("fallback", target.GetAttribute("data-remove", "fallback"));
        Assert.Equal(vector, target.GetAttribute("data-vector", Vector3.Zero));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void LuaDataCallbacksExpireTheirEventAndParameterIterator()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-model-event-borrow", 200, 80);
        ui.ExecuteLua("""
            local context = rmlui.contexts['lua-model-event-borrow']
            local model = assert(context:OpenDataModel('event_borrow', {
                press = function(event)
                    assert(event.type == 'click' and event.current_element.id == 'action')
                    model_event = event
                    model_parameters = event.parameters
                    model_next = debug.getmetatable(model_parameters).__pairs(model_parameters)
                end
            }))
            """);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="event_borrow">
                <button id="action" data-event-click="press()"/>
            </body></rml>
            """).Show();
        context.Update();
        document["action"].Click();

        ui.ExecuteLua("""
            assert(model_event and model_parameters and model_next)
            local function assert_ended(f)
                local ok, err = pcall(f)
                assert(not ok and string.find(err, 'RmlUi event has ended', 1, true))
            end
            assert_ended(function() return model_event.type end)
            assert_ended(function() return model_parameters.button end)
            assert_ended(model_next)
            model_event, model_parameters, model_next = nil, nil, nil
            collectgarbage('collect')
            """);
    }

    [Fact]
    public void LuaContextScalarMouseWheelScrollsVerticallyAndReportsConsumption()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-wheel", 160, 120);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin:0; }
              #box { display:block; width:60px; height:40px; overflow:scroll; }
              #content { display:block; width:160px; height:200px; }
            </style></head><body>
              <div id="box" onmousescroll="wheel_x = event.parameters.wheel_delta_x; wheel_y = event.parameters.wheel_delta_y">
                <div id="content"/>
              </div>
            </body></rml>
            """).Show();
        context.SetDefaultScrollBehavior(RmlScrollBehavior.Instant);
        context.Update();

        ui.ExecuteLua("""
            local context = assert(rmlui.contexts['lua-wheel'])
            context:ProcessMouseLeave()
            assert(context:ProcessMouseWheel(0.5, 0) == true)
            assert(wheel_x == nil and wheel_y == nil)
            context:ProcessMouseMove(8, 8, 0)
            assert(context:ProcessMouseWheel(0.5, 0) == false)
            assert(wheel_x == 0 and wheel_y == 0.5)
            """);
        Assert.Equal((0f, 40f), document["box"].ScrollOffset);
    }

    [Fact]
    public void LiveLuaEventReportsAnEndpointDestroyedByTheCurrentListenerAsNil()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-event-endpoints", 200, 80);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body id='outer'><div id='target'/></body></rml>").Show();
        ui.RegisterEventType("borrow-endpoint", interruptible: true, bubbles: true);
        ui.ExecuteLua("""
            local doc = rmlui.contexts['lua-event-endpoints'].documents[1]
            doc:AddEventListener('borrow-endpoint', function(event)
                assert(event.current_element.id == 'outer' and event.target_element.id == 'target')
                assert(doc:RemoveChild(event.target_element))
                assert(event.target_element == nil and event.current_element.id == 'outer')
                endpoint_checked = true
            end, true)
            doc:GetElementById('target'):DispatchEvent('borrow-endpoint', {})
            assert(endpoint_checked)
            """);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LuaMouseoutCanDestroyHoveredNestedDescendantDuringDetach(bool listenOnOuterWrapper)
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("nested-hover-lua", 120, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body id='outer' style='margin: 0; width: 120px; height: 100px'/></rml>").Show();
        var wrapper = document.Root.Append("div").SetAttribute("id", "wrapper").SetAttribute(
            "style", "position: absolute; left: 10px; top: 10px; width: 60px; height: 60px");
        var nested = wrapper.Append("body").SetAttribute("id", "nested").SetAttribute(
            "style", "position: absolute; left: 0; top: 0; width: 40px; height: 40px");
        var target = nested.Append("div").SetAttribute("id", "leaf");
        context.Update();
        target.SetBox(new(new(20, 20))).SetOffset(new(12, 12), offsetParent: null);
        context.MouseMove(22, 22);
        Assert.Equal("leaf", context.HoverTarget.Element?.ElementId);

        var listenerId = listenOnOuterWrapper ? "wrapper" : "nested";
        ui.ExecuteLua($$"""
            local doc = rmlui.contexts['nested-hover-lua'].documents[1]
            local ancestor = assert(doc:GetElementById('{{listenerId}}'))
            ancestor:AddEventListener('mouseout', function(_, element)
                detach_mouseouts = (detach_mouseouts or 0) + 1
                element.inner_rml = ''
            end)
            """);

        var detached = document.Root.RemoveChild(wrapper);
        try
        {
            ui.ExecuteLua("assert(detach_mouseouts == 1)");
            Assert.Throws<RmlException>(() => target.ElementId);
            Assert.Null(context.HoverElement);
            Assert.Equal(default(RmlContextElement), context.HoverTarget);
            context.MouseMove(2, 2);
            Assert.Equal("outer", context.HoverTarget.Element?.ElementId);
            context.MouseLeave();
            Assert.Equal(default(RmlContextElement), context.HoverTarget);
        }
        finally
        {
            detached.ReleaseDetached();
        }
    }

    [Fact]
    public void LuaDocumentAndElementBorrowsExpireTogetherAcrossInheritedMethodsAndCasts()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-element-borrow", 200, 80);
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        const string markup = """
            <rml><head><title>Flight plan</title></head>
            <body id="deck"><input id="toggle" type="checkbox" name="landing" checked="checked"/></body></rml>
            """;
        using (context.LoadDocumentFromMemory(markup).Show())
        {
            context.Update();
            ui.ExecuteLua("""
                local doc = rmlui.contexts['lua-element-borrow'].documents[1]
                local find = doc.GetElementById
                local element = assert(find(doc, 'toggle'))
                local input = assert(Element.As.ElementFormControlInput(element))
                local control = assert(Element.As.ElementFormControl(input))
                local doc_alias = assert(Element.As.Document(input.owner_document))
                local id = Element.__getters.id
                local title = Document.__getters.title
                local name = ElementFormControl.__getters.name
                local get = input.GetAttribute
                assert(doc == doc_alias and id(doc) == 'deck' and title(doc_alias) == 'Flight plan')
                assert(id(input) == 'toggle' and name(control) == 'landing' and input.checked)
                assert(get(input, 'id') == 'toggle' and find(doc_alias, 'toggle') == element)
                assert(Element.As.Document(input) == nil and Element.As.ElementFormControlInput(doc) == nil)

                function check_expired_elements()
                    local fresh = rmlui.contexts['lua-element-borrow'].documents[1]
                    local function expired(call)
                        local ok, err = pcall(call)
                        assert(not ok and string.find(err, 'RmlUi element has expired', 1, true))
                    end
                    assert(doc ~= fresh and doc == doc_alias)
                    assert(element ~= find(fresh, 'toggle'))
                    expired(function() return doc.title end)
                    expired(function() return title(doc_alias) end)
                    expired(function() return id(doc) end)
                    expired(function() return find(doc, 'toggle') end)
                    expired(function() return get(input, 'id') end)
                    expired(function() return name(control) end)
                    expired(function() input.checked = false end)
                    expired(function() return Element.As.Document(doc) end)
                    expired(function() return Element.As.ElementFormControlInput(element) end)
                    expired(function() return tostring(element) end)
                    assert(title(fresh) == 'Flight plan' and find(fresh, 'toggle').id == 'toggle')
                end
                """);
            Assert.Equal(depth, state.StackDepth);
        }

        // Unloading queues a document. Update releases it before we repeat the same IDs.
        context.Update();
        using var replacement = context.LoadDocumentFromMemory(markup).Show();
        context.Update();
        ui.ExecuteLua("check_expired_elements(); check_expired_elements = nil; collectgarbage('collect')");
        Assert.True(replacement["toggle"].HasAttribute("checked"));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void LuaElementProxiesReadLiveSnapshotValuesAndExpireWithTheDocument()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-element-proxies", 200, 80);
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        using (context.LoadDocumentFromMemory("""
            <rml><body>
            <div id="panel" status="old" removed="yes" style="width: 10px; height: 5px;"><span id="child"/></div>
            <select id="route"><option value="north">North</option></select>
            </body></rml>
            """).Show())
        {
            context.Update();
            ui.ExecuteLua("""
                local doc = rmlui.contexts['lua-element-proxies'].documents[1]
                local panel = assert(doc:GetElementById('panel'))
                local attrs, style, children = panel.attributes, panel.style, panel.child_nodes
                local options = assert(Element.As.ElementFormControlSelect(doc:GetElementById('route'))).options
                -- Lua 5.1 does not dispatch __pairs through the standard pairs function.
                local function iterate(proxy) return debug.getmetatable(proxy).__pairs(proxy) end
                local length = debug.getmetatable(children).__len
                assert(length(children) == 1 and children[1].id == 'child')
                assert(options[1].value == 'north' and options[1].element.tag_name == 'option')
                assert(attrs.status == 'old' and style.width == '10px')

                local attr_next, style_next = iterate(attrs), iterate(style)
                panel:SetAttribute('status', 'updated')
                panel:RemoveAttribute('removed')
                panel:SetAttribute('added', 'later')
                style.width = '23px'
                style.height = nil
                style.left = '4px'
                collectgarbage('collect')
                local function collect(iterator)
                    local result = {}
                    for key, value in iterator do
                        assert(value ~= nil and result[key] == nil)
                        result[key] = value
                    end
                    return result
                end
                local a, s = collect(attr_next), collect(style_next)
                assert(a.status == 'updated' and a.removed == nil and a.added == nil and attrs.added == 'later')
                assert(s.width == '23px' and s.height == nil and s.left == nil and style.left == '4px')

                local next_attr, next_style = iterate(attrs), iterate(style)
                local next_child, nodes, ci = iterate(children)
                local next_option, choices, oi = iterate(options)
                function check_expired_proxies()
                    local function expired(call)
                        local ok, err = pcall(call)
                        assert(not ok and string.find(err, 'RmlUi element has expired', 1, true))
                    end
                    expired(function() return attrs.status end)
                    expired(function() return style.width end)
                    expired(function() style.width = '30px' end)
                    expired(function() return length(children) end)
                    expired(function() return children[1] end)
                    expired(function() return options[1] end)
                    expired(next_attr)
                    expired(next_style)
                    expired(function() return next_child(nodes, ci) end)
                    expired(function() return next_option(choices, oi) end)
                end
                """);
            Assert.Equal(depth, state.StackDepth);
        }

        // Document disposal queues unloading. Update releases the native proxy owners.
        context.Update();
        ui.ExecuteLua("check_expired_proxies(); check_expired_proxies = nil; collectgarbage('collect')");
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void LuaTypeGenericMetamethodsCompareAndFormatLiveContextCollectionProxies()
    {
        var log = new Log();
        using var ui = RmlUi.CreateBuilder().WithLua().WithSystemInterface(log).Build();
        Assert.True(ui.TryExecuteLua("""
            local first = rmlui.contexts
            local second = rmlui.contexts
            local meta = debug.getmetatable(first)
            assert(meta == debug.getmetatable(second))
            assert(meta.__eq(first, first))
            assert(not meta.__eq(first, second))
            assert(first ~= second)
            local description = tostring(first)
            assert(description:match('^RmlUiContextsProxy %(.+%)$'))
            assert(description == meta.__tostring(first))
            assert(tostring(second) ~= description)
            """), string.Join(Environment.NewLine, log.Messages));
    }

    [Fact]
    public void PackagedLuaRegistersNativeElementCastsAndInheritedMembers()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-casts", 200, 80);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><input id="toggle" type="checkbox" checked="checked"/></body></rml>
            """).Show();
        context.Update();

        ui.ExecuteLua("""
            local doc = rmlui.contexts['native-casts'].documents[1]
            local element = doc:GetElementById('toggle')
            local input = Element.As.ElementFormControlInput(element)
            assert(input.id == 'toggle' and input.tag_name == 'input' and input.checked)
            input.checked = false
            """);
        Assert.False(document["toggle"].HasAttribute("checked"));
    }

    [Fact]
    public void LuaEventListenersResolveTheCurrentDocumentAfterSubtreeDetachment()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        ui.RegisterEventType("selection", interruptible: true, bubbles: true);
        using var context = ui.CreateContext("lua-owner", 200, 80);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body id="menu"><div id="wrapper"><button id="target"/></div></body></rml>
            """);
        ui.ExecuteLua("""
            local doc = rmlui.contexts['lua-owner'].documents[1]
            local target = assert(doc:GetElementById('target'))
            function_owners, string_owners = '', ''
            function current_owner(element, document)
                assert(element.id == 'target' and document == element.owner_document)
                return document and document.id or '-'
            end
            target:AddEventListener('selection', function(_, element, document)
                function_owners = function_owners .. current_owner(element, document)
            end)
            target:AddEventListener('selection', 'string_owners = string_owners .. current_owner(element, document)')
            """);

        var target = document["target"];
        Assert.True(target.DispatchEvent("selection"));
        var detached = document.Root.RemoveChild(document["wrapper"]);
        Assert.True(target.DispatchEvent("selection"));
        document.Root.AppendChild(detached);
        Assert.True(target.DispatchEvent("selection"));
        ui.ExecuteLua("assert(function_owners == 'menu-menu' and string_owners == 'menu-menu')");
    }

    [Fact]
    public void LuaContextWrappersAndSavedDocumentIteratorsRejectAClosedContext()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var original = ui.CreateContext("lua-context-generation", 200, 80);
        using var originalDocument = original.LoadDocumentFromMemory("<rml><body></body></rml>").Show();
        ui.ExecuteLua("""
            context_document_pairs = function(documents)
                if _VERSION == 'Lua 5.1' then
                    return debug.getmetatable(documents).__pairs(documents)
                end
                return pairs(documents)
            end
            stale_context = rmlui.contexts['lua-context-generation']
            stale_documents = stale_context.documents
            stale_next, stale_state, stale_key = context_document_pairs(stale_documents)
            stale_open_model = stale_context.OpenDataModel
            assert(stale_context == rmlui.contexts['lua-context-generation'])
            local document = stale_documents[1]
            document:AddEventListener('unload', function()
                unload_count = (unload_count or 0) + 1
                unload_context = document.context
            end)
            """);

        original.Dispose();
        using var replacement = ui.CreateContext("lua-context-generation", 220, 100);
        using var document = replacement.LoadDocumentFromMemory("""
            <rml><head><title>replacement-document</title></head><body></body></rml>
            """).Show();
        ui.ExecuteLua("""
            local live = rmlui.contexts['lua-context-generation']
            assert(live == rmlui.contexts['lua-context-generation'])
            assert(live ~= stale_context and live.dimensions.x == 220)
            assert(live ~= live.documents)
            assert(unload_count == 1 and unload_context == nil)
            assert(live.documents[1].title == 'replacement-document')

            local count = 0
            for id, doc in context_document_pairs(live.documents) do
                assert(doc.title == 'replacement-document' and doc.id == id)
                count = count + 1
            end
            assert(count == 1)

            local function assert_closed(ok, error)
                assert(not ok and string.find(error, 'RmlUi context is closed', 1, true))
            end
            assert_closed(pcall(function() return stale_context.name end))
            assert_closed(pcall(function() stale_context:Update() end))
            assert_closed(pcall(stale_open_model, stale_context, 'forbidden', {}))
            assert_closed(pcall(function() return stale_documents[1] end))
            assert_closed(pcall(function() return context_document_pairs(stale_documents) end))
            assert_closed(pcall(stale_next, stale_state, stale_key))
            assert(not pcall(stale_next))
            assert(not pcall(stale_next, live))

            assert(live:OpenDataModel('fresh', { label = 'ready' }))
            """);

        Assert.Equal("fresh", Assert.Single(replacement.GetDataModelNames()));
    }

    [Fact]
    public void LuaCreatedContextsRetainTheTextInputDefaultFromCreation()
    {
        var first = new RecordingTextInputHandler();
        var next = new RecordingTextInputHandler();
        using var ui = RmlUi.CreateBuilder().WithTextInputHandler(first).WithLua().Build();
        ui.ExecuteLua("assert(rmlui:CreateContext('ime-lua-first', Vector2i.new(200, 80)))");
        ui.SetTextInputHandler(next);
        ui.ExecuteLua("assert(rmlui:CreateContext('ime-lua-next', Vector2i.new(200, 80)))");
        ui.SetTextInputHandler(null);

        using var original = Assert.IsType<RmlContext>(ui.GetContext("ime-lua-first"));
        using var replacement = Assert.IsType<RmlContext>(ui.GetContext("ime-lua-next"));
        Assert.Same(first, original.TextInputHandler);
        Assert.Same(next, replacement.TextInputHandler);

        const string markup = "<rml><body><input id='field' type='text'/></body></rml>";
        using var originalDocument = original.LoadDocumentFromMemory(markup).Show();
        using var replacementDocument = replacement.LoadDocumentFromMemory(markup).Show();
        original.Update();
        replacement.Update();
        originalDocument["field"].Focus();
        replacementDocument["field"].Focus();
        Assert.Single(first.Activated);
        Assert.Single(next.Activated);
        Assert.NotSame(first.Activated[0], next.Activated[0]);
    }

    private sealed class RecordingTextInputHandler : IRmlTextInputHandler
    {
        public List<RmlTextInputContext> Activated { get; } = [];
        public void OnActivate(RmlTextInputContext input) => Activated.Add(input);
        public void OnDeactivate(RmlTextInputContext input) { }
        public void OnDestroy(RmlTextInputContext input) { }
    }

    [Fact]
    public void LuaContextEntryPointsRejectShutdownFinalizersBeforeAccessingNativeContexts()
    {
        var log = new Log();
        using (var ui = RmlUi.CreateBuilder().WithSystemInterface(log).WithLua().Build())
        using (ui.CreateContext("lua-context-finalizer", 200, 80))
        {
            ui.ExecuteLua("""
                local contexts = rmlui.contexts
                local dimensions = Vector2i.new(200, 80)
                local function rejected(ok, error)
                    return not ok and string.find(error, 'interpreter is no longer active', 1, true)
                end
                local function finalize()
                    local lookup, lookup_error = pcall(function() return contexts['missing'] end)
                    local create, create_error = pcall(function() return rmlui:CreateContext('late', dimensions) end)
                    if rejected(lookup, lookup_error) and rejected(create, create_error) then
                        Log.Message(Log.logtype.info, 'Lua shutdown context entry points rejected')
                    end
                end
                if _VERSION == 'Lua 5.1' then
                    shutdown_context_finalizer = newproxy(true)
                    getmetatable(shutdown_context_finalizer).__gc = finalize
                else
                    shutdown_context_finalizer = setmetatable({}, { __gc = finalize })
                end
                """);
        }

        Assert.Contains("Lua shutdown context entry points rejected", log.Messages);
    }

    [Fact]
    public void NativeModelNameSnapshotsIncludeLuaModelsInTheirOwningContext()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-models", 200, 80);
        using var other = ui.CreateContext("other-models", 200, 80);
        using var managed = context.CreateDataModel("managed");
        const string luaName = "航路\nLua";

        ui.ExecuteLua("""
            local context = rmlui.contexts['native-models']
            assert(context:OpenDataModel('航路\nLua', { title = 'Ready' }))
            """);

        var snapshot = context.GetDataModelNames();
        Assert.Equal(new[] { "managed", luaName }, snapshot);
        Assert.Empty(other.GetDataModelNames());
        Assert.Null(context.GetDataModel(luaName));
        Assert.Same(managed, Assert.Single(context.GetDataModels()).Value);
        Assert.False(context.RemoveDataModel(luaName));

        ui.ExecuteLua("""rmlui.contexts['native-models']:CloseDataModel('航路\nLua')""");
        Assert.Equal("managed", Assert.Single(context.GetDataModelNames()));
        Assert.Equal(new[] { "managed", luaName }, snapshot);
    }

    [Fact]
    public void ContextSnapshotsNativeRootKindsForModelsOpenedFromLua()
    {
        var log = new Log();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(log).WithLua().Build();
        using var context = ui.CreateContext("native-model-kinds", 200, 80);
        using var other = ui.CreateContext("other-model-kinds", 200, 80);
        using var managed = context.CreateDataModel("model")
            .Bind("items", Array.Empty<string>())
            .BindFunc<string>("computed", () => throw new InvalidOperationException("The getter was evaluated."));

        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-kinds']
            assert(context:OpenDataModel('Lua', {
                title = 'Ready', table_value = { value = 'nested' }, save = function() end
            }))
            assert(context:OpenDataModel('', {}))
            """);

        var lua = Assert.IsAssignableFrom<IReadOnlyDictionary<string, RmlDataVariableKind>>(
            context.GetDataModelVariableKinds("Lua"));
        Assert.Equal(2, lua.Count);
        Assert.Equal(RmlDataVariableKind.Scalar, lua["title"]);
        Assert.Equal(RmlDataVariableKind.Scalar, lua["table_value"]);
        Assert.DoesNotContain("save", lua.Keys);
        Assert.Empty(context.GetDataModelVariableKinds("")!);
        var managedKinds = context.GetDataModelVariableKinds("model")!;
        Assert.Equal(RmlDataVariableKind.Array, managedKinds["items"]);
        Assert.Equal(RmlDataVariableKind.Scalar, managedKinds["computed"]);
        Assert.Null(other.GetDataModelVariableKinds("Lua"));
        Assert.Null(context.GetDataModelVariableKinds("missing"));
        using var replacementCharacter = context.CreateDataModel("\uFFFD").Bind("valid", true);
        Assert.Throws<System.Text.EncoderFallbackException>(() => context.GetDataModelVariableKinds("\uD800"));
        Assert.Equal(RmlDataVariableKind.Scalar, context.GetDataModelVariableKinds("\uFFFD")?["valid"]);

        ui.ExecuteLua("rmlui.contexts['native-model-kinds']:CloseDataModel('Lua')");
        Assert.Null(context.GetDataModelVariableKinds("Lua"));
        Assert.Equal(RmlDataVariableKind.Scalar, lua["title"]);
        Assert.DoesNotContain(log.Messages, message => message.Contains("could not be found", StringComparison.Ordinal));
    }

    [Fact]
    public void ReadsCurrentLuaModelVariableByExactNameAcrossRemovalAndReplacement()
    {
        var log = new Log();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(log).WithLua().Build();
        using var context = ui.CreateContext("native-model-read", 200, 80);
        using var unrelated = ui.CreateContext("native-model-other", 200, 80);
        var title = context.GetDataModelVariable("Lua", "title");
        Assert.False(title.TryGetValue(out _));
        Assert.Null(title.GetDefinition());

        ui.ExecuteLua("""
            local first = rmlui.contexts['native-model-read']
            local other = rmlui.contexts['native-model-other']
            named_model = assert(first:OpenDataModel('Lua', {
                title = 'Ready', table_value = setmetatable({}, { __index = function() error('unexpected lookup') end })
            }))
            assert(other:OpenDataModel('Lua', {title = 'Elsewhere'}))
            assert(first:OpenDataModel('', {title = 'Empty name'}))
            """);

        Assert.Null(context.GetDataModel("Lua"));
        Assert.True(title.TryGetValue(out var ready));
        Assert.Equal("Ready", ready);
        var scalar = Assert.IsType<RmlDataVariableDefinition>(title.GetDefinition());
        Assert.Equal(RmlDataVariableKind.Scalar, scalar.Kind);
        Assert.Empty(scalar.MemberNames);
        Assert.Null(title.GetArraySize());
        Assert.True(context.GetDataModelVariable("", "title").TryGetValue(out var emptyName));
        Assert.Equal("Empty name", emptyName);
        Assert.True(unrelated.GetDataModelVariable("Lua", "title").TryGetValue(out var elsewhere));
        Assert.Equal("Elsewhere", elsewhere);
        Assert.False(context.GetDataModelVariable("lua", "title").TryGetValue(out _));
        Assert.False(context.GetDataModelVariable("Lua", "Title").TryGetValue(out _));
        var table = context.GetDataModelVariable("Lua", "table_value");
        Assert.Equal(RmlDataVariableKind.Scalar, table.GetDefinition()?.Kind);
        Assert.Null(table.GetArraySize());
        Assert.Null(table.Member("missing").GetDefinition());
        Assert.False(table.Member("missing").TryGetValue(out _));
        Assert.Throws<System.Text.EncoderFallbackException>(() => context.GetDataModelVariable("\uD800", "title"));

        ui.ExecuteLua("named_model.title = 'Updated'");
        Assert.True(title.TryGetValue(out var updated));
        Assert.Equal("Updated", updated);
        ui.ExecuteLua("rmlui.contexts['native-model-read']:CloseDataModel('Lua')");
        Assert.False(title.TryGetValue(out _));
        Assert.Null(title.GetDefinition());
        Assert.Equal(RmlDataVariableKind.Scalar, scalar.Kind);

        using var managed = context.CreateDataModel("Lua").Bind("title", "Replacement");
        Assert.True(title.TryGetValue(out var replacement));
        Assert.Equal("Replacement", replacement);
        var owning = managed.Variable("title");
        managed.Dispose();
        Assert.Throws<ObjectDisposedException>(() => owning.TryGetValue(out _));
        Assert.False(title.TryGetValue(out _));
        Assert.DoesNotContain(log.Messages, message => message.Contains("could not be found", StringComparison.Ordinal));

        context.Dispose();
        using var newContext = ui.CreateContext("native-model-read", 200, 80);
        using var newModel = newContext.CreateDataModel("Lua").Bind("title", "New context");
        Assert.Throws<ObjectDisposedException>(() => title.TryGetValue(out _));
        Assert.True(newContext.GetDataModelVariable("Lua", "title").TryGetValue(out var newValue));
        Assert.Equal("New context", newValue);
    }

    [Fact]
    public void NativeModelNameSnapshotsRejectInvalidUtf8WithoutPoisoningTheContext()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-encoding", 200, 80);
        using var managed = context.CreateDataModel("\uFFFD");

        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-encoding']
            assert(context:OpenDataModel(string.char(254), { title = 'Ready' }))
            assert(context:OpenDataModel(string.char(255), { title = 'Ready' }))
            """);

        Assert.Throws<System.Text.DecoderFallbackException>(() => context.GetDataModelNames());
        Assert.Same(managed, context.GetDataModel("\uFFFD"));

        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-encoding']
            context:CloseDataModel(string.char(254))
            context:CloseDataModel(string.char(255))
            """);
        Assert.Equal("\uFFFD", Assert.Single(context.GetDataModelNames()));
    }

    [Fact]
    public void ClosingAManagedModelFromLuaInvalidatesItsWrapperAndPreservesAReplacement()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-lifetime", 200, 80);
        using var other = ui.CreateContext("other-model-lifetime", 200, 80);
        using var unrelated = other.CreateDataModel("shared").Bind("title", "other");
        var source = new ObservedDataModel();
        using var original = context.CreateDataModel("shared", source);
        var originalVariable = original.Variable("title");
        Assert.True(source.IsObserved);

        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-lifetime']
            assert(context:OpenDataModel('shared', {}))
            context:CloseDataModel('shared')
            context:CloseDataModel('shared')
            """);

        Assert.True(original.IsDisposed);
        Assert.False(source.IsObserved);
        Assert.Null(context.GetDataModel("shared"));
        Assert.Throws<ObjectDisposedException>(() => originalVariable.TryGetValue(out _));
        Assert.Throws<ObjectDisposedException>(() => original.GetVariableKinds());
        Assert.Same(unrelated, other.GetDataModel("shared"));

        using var replacement = context.CreateDataModel("shared").Bind("title", "replacement");
        original.Dispose();
        Assert.Same(replacement, context.GetDataModel("shared"));
        Assert.Equal("replacement", replacement.GetString("title"));

        context.Dispose();
        Assert.True(replacement.IsDisposed);
        Assert.Equal("other", unrelated.GetString("title"));
    }

    [Fact]
    public void NativeModelRemovalUsesExactUnicodeAndEmptyNames()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("remove-native-model", 200, 80);
        using var other = ui.CreateContext("remove-native-model-other", 200, 80);
        ui.ExecuteLua("""
            local context = rmlui.contexts['remove-native-model']
            local other = rmlui.contexts['remove-native-model-other']
            removed_named_model = assert(context:OpenDataModel('航路\nLua', {title = 'Named'}))
            removed_empty_model = assert(context:OpenDataModel('', {title = 'Empty name'}))
            assert(context:OpenDataModel(' ', {}))
            assert(context:OpenDataModel(string.char(255), {}))
            assert(other:OpenDataModel('航路\nLua', {title = 'Other context'}))
            """);

        const string name = "航路\nLua";
        var empty = context.GetDataModelVariable("", "title");
        Assert.True(empty.TryGetValue(out var emptyTitle));
        Assert.Equal("Empty name", emptyTitle);
        Assert.False(context.RemoveDataModel(name));
        Assert.Throws<ArgumentException>(() => context.RemoveDataModel(""));
        Assert.False(context.RemoveNativeDataModel("航路\nlua"));
        Assert.Throws<System.Text.EncoderFallbackException>(() => context.RemoveNativeDataModel("\uD800"));
        Assert.Throws<ArgumentException>(() => context.RemoveNativeDataModel("bad\0name"));
        Assert.True(context.RemoveNativeDataModel(name));
        Assert.True(context.RemoveNativeDataModel(""));
        Assert.True(context.RemoveNativeDataModel(" "));
        Assert.False(context.RemoveNativeDataModel(name));
        Assert.False(context.RemoveNativeDataModel(""));
        Assert.False(empty.TryGetValue(out _));
        Assert.True(other.GetDataModelVariable(name, "title").TryGetValue(out var otherTitle));
        Assert.Equal("Other context", otherTitle);
        ui.ExecuteLua("""
            assert(not pcall(function() return removed_named_model.title end))
            assert(not pcall(function() return removed_empty_model.title end))
            rmlui.contexts['remove-native-model']:CloseDataModel(string.char(255))
            """);
        Assert.Empty(context.GetDataModelNames());
    }

    [Fact]
    public void NativeModelRemovalRetiresMixedAliasesAndPreservesASameNameReplacement()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("remove-mixed-model", 200, 80);
        var source = new ObservedDataModel();
        using var previous = context.CreateDataModel("shared", source);
        var previousVariable = previous.Variable("title");
        var named = context.GetDataModelVariable("shared", "title");
        ui.ExecuteLua("""
            local context = rmlui.contexts['remove-mixed-model']
            removed_alias = assert(context:OpenDataModel('shared', {caption = 'old', data = {child = {value = 'old'}}}))
            removed_proxy = removed_alias.data.child
            """);
        using var previousDocument = context.LoadDocumentFromMemory("""
            <rml><body data-model='shared'><p id='text'>{{title}} / {{caption}}</p></body></rml>
            """).Show();
        context.Update();
        Assert.True(source.IsObserved);
        Assert.Equal("original / old", previousDocument["text"].TextContent);

        Assert.True(context.RemoveNativeDataModel("shared"));
        Assert.True(previous.IsDisposed);
        Assert.False(source.IsObserved);
        Assert.Null(context.GetDataModel("shared"));
        Assert.False(named.TryGetValue(out _));
        Assert.Throws<ObjectDisposedException>(() => previousVariable.TryGetValue(out _));

        using var replacement = context.CreateDataModel("shared").Bind("title", "Replacement");
        ui.ExecuteLua("""
            local context = rmlui.contexts['remove-mixed-model']
            replacement_alias = assert(context:OpenDataModel('shared', {caption = 'fresh', data = {child = {value = 'fresh'}}}))
            local function assert_closed(ok, message)
                assert(not ok and string.find(message, 'DataModel closed', 1, true))
            end
            assert_closed(pcall(function() return removed_alias.caption end))
            removed_alias = nil
            collectgarbage('collect')
            assert_closed(pcall(function() return removed_proxy.value end))
            assert_closed(pcall(function() removed_proxy.value = 'changed' end))
            assert(replacement_alias.data.child.value == 'fresh')
            """);
        previous.Dispose();
        Assert.Same(replacement, context.GetDataModel("shared"));
        Assert.True(named.TryGetValue(out var current));
        Assert.Equal("Replacement", current);
        using var replacementDocument = context.LoadDocumentFromMemory("""
            <rml><body data-model='shared'><p id='text'>{{title}} / {{caption}}</p></body></rml>
            """).Show();
        context.Update();
        Assert.Equal("original / old", previousDocument["text"].TextContent);
        Assert.Equal("Replacement / fresh", replacementDocument["text"].TextContent);
    }

    private sealed class ObservedDataModel : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        [RmlBind] public string Title => "original";
        public bool IsObserved => PropertyChanged is not null;
    }

    [Fact]
    public void DisposingASharedModelInvalidatesLuaAliasesAndRetainedNestedProxies()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-shared-lifetime", 200, 80);
        using var original = context.CreateDataModel("shared").Bind("managed_title", "original");

        ui.ExecuteLua("""
            local context = rmlui.contexts['lua-shared-lifetime']
            local first = assert(context:OpenDataModel('shared', { outer = { inner = { value = 'old' } } }))
            nested_model_proxy = first.outer.inner
            lua_model_alias = assert(context:OpenDataModel('shared', { caption = 'old' }))
            """);

        original.Dispose();
        using var replacement = context.CreateDataModel("shared").Bind("managed_title", "replacement");
        ui.ExecuteLua("""
            local context = rmlui.contexts['lua-shared-lifetime']
            context:CloseDataModel('shared')
            collectgarbage('collect')

            local function assert_closed(ok, message)
                assert(not ok and string.find(message, 'DataModel closed', 1, true))
            end
            assert_closed(pcall(function() return lua_model_alias.caption end))
            assert_closed(pcall(function() lua_model_alias.caption = 'changed' end))
            assert_closed(pcall(function() return nested_model_proxy.value end))
            assert_closed(pcall(function() nested_model_proxy.value = 'changed' end))
            lua_model_alias = nil
            nested_model_proxy = nil
            collectgarbage('collect')
            """);

        Assert.Same(replacement, context.GetDataModel("shared"));
        Assert.Equal("replacement", replacement.GetString("managed_title"));
    }

    [Fact]
    public void LuaCloseUsesTheOwningContextWhenModelNamesMatch()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var first = ui.CreateContext("lua-first-model", 200, 80);
        using var second = ui.CreateContext("lua-second-model", 200, 80);

        ui.ExecuteLua("""
            local first = rmlui.contexts['lua-first-model']
            local second = rmlui.contexts['lua-second-model']
            local first_model = assert(first:OpenDataModel('shared', { value = 'first' }))
            local second_model = assert(second:OpenDataModel('shared', { value = 'second' }))
            first:CloseDataModel('shared')
            first:CloseDataModel('shared')
            assert(not pcall(function() return first_model.value end))
            assert(second_model.value == 'second')
            second_model.value = 'retained'
            assert(second_model.value == 'retained')
            surviving_lua_model = second_model
            """);

        Assert.Empty(first.GetDataModelNames());
        Assert.Equal("shared", Assert.Single(second.GetDataModelNames()));

        second.Dispose();
        ui.ExecuteLua("assert(not pcall(function() return surviving_lua_model.value end))");
    }

    [Fact]
    public void LuaModelAccessUsesTheCurrentCoroutineStack()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-coroutine-model", 200, 80);

        ui.ExecuteLua("""
            local context = rmlui.contexts['lua-coroutine-model']
            local main = assert(context:OpenDataModel('main', { value = 'main', parts = { leaf = { flag = false } } }))
            local ok, from_coroutine = coroutine.resume(coroutine.create(function()
                assert(main.value == 'main')
                main.value = 'changed'
                main.extra = 'created'
                assert(main.parts.leaf.flag == false)
                main.parts.leaf.flag = true
                main.parts.leaf.other = 'from coroutine'
                return assert(context:OpenDataModel('sub', { value = 'sub', parts = { leaf = { flag = true } } }))
            end))
            assert(ok, from_coroutine)
            collectgarbage('collect')

            assert(main.value == 'changed' and main.extra == 'created')
            assert(main.parts.leaf.flag and main.parts.leaf.other == 'from coroutine')
            assert(from_coroutine.value == 'sub')
            from_coroutine.value = 'from main'
            from_coroutine.parts.leaf.flag = false
            assert(from_coroutine.value == 'from main' and from_coroutine.parts.leaf.flag == false)
            """);
    }

    [Fact]
    public void NativeBindingsUseTheMainInterpreterWhileTheOpeningCoroutineIsSuspended()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-suspended-opener", 200, 80);

        ui.ExecuteLua("""
            local context = rmlui.contexts['lua-suspended-opener']
            local main = coroutine.running()
            native_callback_count = 0
            opening_thread = coroutine.create(function()
                local model = assert(context:OpenDataModel('suspended', {
                    items = { nested = setmetatable({}, { __index = function()
                        assert(coroutine.running() == main)
                        return 'from main'
                    end }) },
                    press = function()
                        assert(coroutine.running() == main)
                        native_callback_count = native_callback_count + 1
                    end
                }))
                coroutine.yield()
                model.items.nested.value = 'resumed'
            end)
            local ok, error = coroutine.resume(opening_thread)
            assert(ok, error)
            assert(coroutine.status(opening_thread) == 'suspended')
            """);

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="suspended">
                <p id="output">{{items.nested.value}}</p>
                <button id="action" data-event-click="press()">Press</button>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("from main", document["output"].TextContent);

        document["action"].Click();
        ui.ExecuteLua("""
            assert(native_callback_count == 1)
            assert(coroutine.status(opening_thread) == 'suspended')
            local ok, error = coroutine.resume(opening_thread)
            assert(ok, error)
            assert(coroutine.status(opening_thread) == 'dead')
            """);
        context.Update();
        Assert.Equal("resumed", document["output"].TextContent);
    }

    [Fact]
    public void OwnedInterpreterFinalizersRejectModelOperationsAfterNativeContextsClose()
    {
        var log = new Log();
        using (var ui = RmlUi.CreateBuilder().WithSystemInterface(log).WithLua().Build())
        using (ui.CreateContext("lua-owner-shutdown", 200, 80))
        {
            ui.ExecuteLua("""
                local context = rmlui.contexts['lua-owner-shutdown']
                local function finalize()
                    local closed, close_error = pcall(function() context:CloseDataModel('missing') end)
                    local opened, open_error = pcall(function() context:OpenDataModel('late', {}) end)
                    local function rejected(ok, error)
                        return not ok and string.find(error, 'interpreter is no longer active', 1, true)
                    end
                    if rejected(closed, close_error) and rejected(opened, open_error) then
                        Log.Message(Log.logtype.info, 'Owned Lua finalizer rejected model operations')
                    end
                end
                if type(newproxy) == 'function' then
                    owned_shutdown_finalizer = newproxy(true)
                    getmetatable(owned_shutdown_finalizer).__gc = finalize
                else
                    owned_shutdown_finalizer = setmetatable({}, { __gc = finalize })
                end
                """);
        }

        Assert.Contains("Owned Lua finalizer rejected model operations", log.Messages);
    }

    [Fact]
    public void FinalizersInADetachedHostInterpreterCannotChangeTheNextSessionModels()
    {
        using var previous = RmlLuaState.Create();
        using (var first = RmlUi.CreateBuilder().WithLua(previous).Build())
        using (first.CreateContext("lua-host-session", 200, 80))
        {
            first.ExecuteLua("""
                local context = rmlui.contexts['lua-host-session']
                assert(context:OpenDataModel('shared', { title = 'previous' }))
                local function finalize()
                    local closed, close_error = pcall(function() context:CloseDataModel('shared') end)
                    local opened, open_error = pcall(function() context:OpenDataModel('foreign', {}) end)
                    assert(not closed and string.find(close_error, 'interpreter is no longer active', 1, true))
                    assert(not opened and string.find(open_error, 'interpreter is no longer active', 1, true))
                    Log.Message(Log.logtype.info, 'Detached Lua finalizer rejected model operations')
                end
                if type(newproxy) == 'function' then
                    old_state_finalizer = newproxy(true)
                    getmetatable(old_state_finalizer).__gc = finalize
                else
                    old_state_finalizer = setmetatable({}, { __gc = finalize })
                end
                """);
        }

        var log = new Log();
        using var next = RmlUi.CreateBuilder().WithSystemInterface(log).WithLua().Build();
        using var context = next.CreateContext("lua-host-session", 200, 80);
        next.ExecuteLua("""
            local context = rmlui.contexts['lua-host-session']
            current_alias = assert(context:OpenDataModel('shared', { title = 'next' }))
            """);

        previous.Dispose();

        Assert.Contains("Detached Lua finalizer rejected model operations", log.Messages);
        Assert.Equal("shared", Assert.Single(context.GetDataModelNames()));
        next.ExecuteLua("assert(current_alias.title == 'next')");
    }

    [Fact]
    public void LuaNilAssignmentsKeepRootAndNestedValueReferencesDistinct()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-nil-value-refs", 200, 80);

        ui.ExecuteLua("""
            local context = rmlui.contexts['lua-nil-value-refs']
            local root = assert(context:OpenDataModel('root', { first = 1 }))
            root.first = nil
            root.second = 2
            assert(root.first == nil and root.second == 2)
            root.first = 3
            assert(root.first == 3 and root.second == 2)

            local tables = assert(context:OpenDataModel('tables', { tree = {} }))
            local nested = tables.tree
            nested.first = 'first'
            nested.first = nil
            nested.second = 'second'
            assert(nested.first == nil and nested.second == 'second')
            nested.first = 'restored'
            assert(nested.first == 'restored' and nested.second == 'second')
            """);
    }

    [Fact]
    public void LuaRejectsTableProxyAssignmentsAcrossStoresBeforeChangingTheDestination()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-proxy-stores", 200, 80);

        ui.ExecuteLua("""
            local context = rmlui.contexts['lua-proxy-stores']
            local first = assert(context:OpenDataModel('shared', { left = { value = 'left' } }))
            local second = assert(context:OpenDataModel('shared', { right = { value = 'right', child = { value = 'child' } } }))
            local other = assert(context:OpenDataModel('other', { separate = { value = 'other' } }))

            local function assert_foreign(ok, message)
                assert(not ok and string.find(message, 'another Lua data model', 1, true))
            end
            assert_foreign(pcall(function() second.right = first.left end))
            assert_foreign(pcall(function() second.extra = first.left end))
            assert_foreign(pcall(function() second.right.child = other.separate end))
            assert_foreign(pcall(function() context:OpenDataModel('invalid', { foreign = first.left }) end))
            assert(second.right.value == 'right' and second.right.child.value == 'child' and second.extra == nil)

            second.extra = second.right.child
            assert(second.extra.value == 'child')
            """);

        Assert.Null(context.GetDataModel("invalid"));
        Assert.DoesNotContain("invalid", context.GetDataModelNames());
    }

    [Fact]
    public void LuaTableMetamethodsCanCloseDirectAccessButNotAnActiveNativeEvaluation()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-reentrant-model", 200, 80);

        ui.ExecuteLua("""
            local context = rmlui.contexts['lua-reentrant-model']
            local direct = assert(context:OpenDataModel('direct', { items = setmetatable({}, {
                __index = function()
                    context:CloseDataModel('direct')
                    return 'closed while reading'
                end
            }) }))
            local ok, error = pcall(function() return direct.items.missing end)
            assert(not ok and string.find(error, 'DataModel closed', 1, true))

            native_alias = assert(context:OpenDataModel('native', { items = setmetatable({}, {
                __index = function()
                    local ok, error = pcall(function() context:CloseDataModel('native') end)
                    assert(not ok and string.find(error, 'while RmlUi is evaluating', 1, true))
                    return 'still live'
                end
            }) }))
            """);

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="native"><p id="output">{{items.missing}}</p></body></rml>
            """).Show();
        context.Update();
        Assert.Equal("still live", document["output"].TextContent);
        Assert.Equal("native", Assert.Single(context.GetDataModelNames()));
    }

    [Fact]
    public void ManagedObjectsExposeOnlyTheRegisteredMembersAndKeepAliasesAfterReplacement()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var schema = new RmlLuaObject<HostPlayer>()
            .Property("name", player => player.Name, (player, value) => player.Name = (string)value!)
            .Property("calls", player => player.Calls)
            .Method("greet", (player, args) =>
            {
                player.Calls++;
                return player.Name + Assert.IsType<string>(Assert.Single(args.ToArray()));
            });
        var first = new HostPlayer("Pilot");
        Assert.Same(ui, ui.BindLuaObject("player", first, schema));
        schema.Property("late", _ => true);
        ui.ExecuteLua("""
            saved = player
            greet = player.greet
            assert(type(player) == 'userdata' and player.late == nil)
            assert(Element.GetAttribute(player, 'id') == nil)
            player.name = 'Miles'
            assert(player:greet('!') == 'Miles!' and player.calls == 1)
            """);
        var second = new HostPlayer("Ace");
        ui.BindLuaObject("player", second, schema);
        ui.ExecuteLua("""
            assert(player ~= saved and player.late == true)
            assert(greet(saved, '?') == 'Miles?' and saved.calls == 2)
            assert(player:greet('.') == 'Ace.' and player.calls == 1)
            """);
        Assert.Equal("Miles", first.Name);
        Assert.Equal(2, first.Calls);
        Assert.Equal(1, second.Calls);
    }

    [Fact]
    public void ManagedMethodsAndGettersReturnIndependentLuaOwnedVectorsAndColors()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        ui.BindLuaObject("player", new HostPlayer("Pilot"), new RmlLuaObject<HostPlayer>()
            .Property("offset", _ => new Vector2(-1.25f, 4.5f))
            .Property("name", player => player.Name, (player, value) => player.Name = (string)value!)
            .Method("tint", (_, _) => new RmlColor(255, 0, 192, 17))
            .Method("linear", (_, _) => new RmlColorF(0.125f, 0.25f, 0.5f, 0.75f)));
        ui.ExecuteLua("""
            offset, tint, linear = player.offset, player:tint(), player:linear()
            assert(getmetatable(offset) == Vector2f and offset.x == -1.25 and offset.y == 4.5)
            assert(getmetatable(tint) == Colourb and tint.red == 255 and tint.green == 0 and tint.blue == 192 and tint.alpha == 17)
            assert(getmetatable(linear) == Colourf and linear.red == 0.125 and linear.green == 0.25 and linear.blue == 0.5 and linear.alpha == 0.75)
            offset.x, tint.red, linear.alpha = 8, 3, 0.5
            assert(player.offset.x == -1.25 and player:tint().red == 255 and player:linear().alpha == 0.75)
            assert(not pcall(function() player.name = offset end))
            assert(not pcall(function() player:tint(linear) end))
            assert(player.name == 'Pilot')
            player = nil
            """);
        ui.ExecuteLua("""
            collectgarbage('collect')
            assert(offset.x == 8 and tint.red == 3 and linear.alpha == 0.5)
            offset, tint, linear = nil, nil, nil
            collectgarbage('collect')
            """);
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void OptedInManagedMembersReceiveOwnedLuaVectorAndColorCopies()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        var assignments = new List<object?>();
        var calls = new List<object?[]>();
        var failure = new InvalidOperationException("Managed color setter failed.");
        var schema = new RmlLuaObject<HostPlayer>()
            .Property("value", _ => new RmlColor(10, 20, 30, 40), (_, value) => assignments.Add(value))
            .Property("fail", _ => null, (_, _) => throw failure)
            .Method("take", (_, args) =>
            {
                calls.Add(args.ToArray());
                return args[0];
            });
        ui.BindLuaObject("scalar", new HostPlayer("Pilot"), schema);
        ui.BindLuaObject("copies", new HostPlayer("Ace"), schema.AllowVectorAndColorArguments());
        ui.ExecuteLua("""
            local point = Vector2f.new(1, 2) + Vector2f.new(3, -1)
            local tint = copies.value
            local linear = Colourf.new(0.125, 0.25, 0.5, 0.75)
            assert(not pcall(function() scalar:take(point) end))
            assert(not pcall(function() scalar.value = tint end))
            assert(not pcall(function() copies:take(rmlui.contexts) end))
            assert(not pcall(function() copies.value = scalar end))
            assert(not pcall(function() copies:take(point, {}) end))
            point.x, tint.green, linear.alpha = 8, 24, 0.5
            copies.value = point
            copies.value = Colourb.new(4, 3, 2, 1)
            copies.value = linear
            returned_point = copies:take(point, tint, linear, true, 'ok', nil)
            point.x, tint.green, linear.alpha = 0, 0, 0
            assert(returned_point.x == 8 and returned_point.y == 1)
            """);
        ui.ExecuteLua("collectgarbage('collect')");
        Assert.Equal(new Vector2(8, 1), Assert.IsType<Vector2>(ui.GetLuaGlobalVariant("returned_point")));
        Assert.Throws<RmlException>(() => ui.GetLuaGlobalScalar("returned_point"));
        Assert.Equal(3, assignments.Count);
        Assert.Equal(new Vector2(8, 1), Assert.IsType<Vector2>(assignments[0]));
        Assert.Equal(new RmlColor(4, 3, 2, 1), Assert.IsType<RmlColor>(assignments[1]));
        var linear = new RmlColorF(0.125f, 0.25f, 0.5f, 0.5f);
        Assert.Equal(linear, Assert.IsType<RmlColorF>(assignments[2]));
        var received = Assert.Single(calls);
        Assert.Equal(new Vector2(8, 1), Assert.IsType<Vector2>(received[0]));
        Assert.Equal(new RmlColor(10, 24, 30, 40), Assert.IsType<RmlColor>(received[1]));
        Assert.Equal(linear, Assert.IsType<RmlColorF>(received[2]));
        Assert.True(Assert.IsType<bool>(received[3]));
        Assert.Equal("ok", Assert.IsType<string>(received[4]));
        Assert.Null(received[5]);
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() =>
            ui.ExecuteLua("assert(not pcall(function() copies.fail = copies.value end))")));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void ManagedResultsRecoverFromMissingFinalizersAndPreserveCallbackExceptions()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        var failure = new InvalidOperationException("Managed method failed.");
        ui.BindLuaObject("player", new HostPlayer("Pilot"), new RmlLuaObject<HostPlayer>()
            .Property("tint", _ => new RmlColor(1, 2, 3, 4))
            .Method("fail", (_, _) => throw failure)
            .Method("unsupported", (_, _) => Vector3.One));
        ui.ExecuteLua("local r = debug.getregistry(); original_color = r.Colourb; r.Colourb = {}");
        try
        {
            Assert.Throws<RmlException>(() => ui.ExecuteLua("local ignored = player.tint"));
            Assert.Equal(depth, state.StackDepth);
        }
        finally
        {
            ui.ExecuteLua("debug.getregistry().Colourb = original_color; original_color = nil");
        }
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() =>
            ui.ExecuteLua("assert(not pcall(function() player:fail() end))")));
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("player:unsupported()"));
        ui.ExecuteLua("collectgarbage('collect'); assert(player.tint.alpha == 4)");
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void ManagedObjectErrorsLeaveTheLuaStackUsableAndEnforceReentryRules()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var failure = new ArgumentException("managed getter failed");
        ui.BindLuaObject("player", new HostPlayer("Pilot"), new RmlLuaObject<HostPlayer>()
            .Property("name", player => player.Name)
            .Property("bad", _ => throw failure)
            .Method("reenter", (_, _) => ui.GetLuaState().StackDepth));
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        Assert.Same(failure, Assert.Throws<ArgumentException>(() => ui.ExecuteLua("local ignored = player.bad")));
        Assert.Throws<InvalidOperationException>(() => ui.ExecuteLua("player:reenter()"));
        Assert.Throws<InvalidOperationException>(() => ui.ExecuteLua("player.name = 'new name'"));
        Assert.Throws<RmlException>(() => ui.ExecuteLua("local call = player.reenter; call({})"));
        ui.ExecuteLua("assert(player.name == 'Pilot')");
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void LuaCollectionAndSessionShutdownReleaseManagedBindings()
    {
        using var state = RmlLuaState.Create();
        using var ui = RmlUi.CreateBuilder().WithLua(state).Build();
        var collected = BindWeakHostPlayer(ui);
        ui.ExecuteLua("saved = player; player = nil; collectgarbage('collect')");
        Assert.False(WasCollected(collected));
        ui.ExecuteLua("saved = nil; collectgarbage('collect')");
        Assert.True(WasCollected(collected));

        var retained = BindWeakHostPlayer(ui);
        ui.ExecuteLua("saved = player; player = nil");
        ui.Dispose();
        Assert.False(state.IsClosed);
        Assert.True(WasCollected(retained));
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference<HostPlayer> BindWeakHostPlayer(RmlUi ui)
    {
        var player = new HostPlayer("Pilot");
        ui.BindLuaObject("player", player, new RmlLuaObject<HostPlayer>().Property("name", value => value.Name));
        return new(player);
    }

    private static bool WasCollected(WeakReference<HostPlayer> reference)
    {
        GC.Collect();
        return !reference.TryGetTarget(out _);
    }

    private sealed class HostPlayer(string name)
    {
        public string Name { get; set; } = name;
        public int Calls { get; set; }
    }

    [Fact]
    public void LuaCreatedFirstContextRoutesGlyphsAndTextureFactoriesToTheDefaultBackend()
    {
        var renderer = new LuaFontRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(renderer).WithLua().Build();
        ui.ExecuteLua("assert(rmlui:CreateContext('lua-font', Vector2i.new(240, 100)))");
        using var context = Assert.IsType<RmlContext>(ui.GetContext("lua-font"));
        Assert.Same(renderer, context.Renderer);
        using var document = context.LoadDocumentFromMemory("<rml><body style='font-family: demo;'>Text</body></rml>").Show();
        context.Update().Render();
        Assert.Same(renderer, renderer.GlyphBackend);
        Assert.Same(renderer, renderer.TextureBackend);
        Assert.True(renderer.Drawn);
    }

    [Fact]
    public void LuaCreatedFirstContextGeneratesCallbackTexturesOnTheDefaultBackend()
    {
        var renderer = new LuaCallbackTextureRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithLua().Build();
        ui.ExecuteLua("assert(rmlui:CreateContext('lua-callback-texture', Vector2i.new(240, 100)))");
        using var context = Assert.IsType<RmlContext>(ui.GetContext("lua-callback-texture"));
        var manager = context.GetRenderManager();
        byte[] pixels = [12, 8, 4, 16, 25, 50, 75, 100];

        using (var texture = manager.MakeCallbackTexture(backend =>
        {
            Assert.Same(renderer, backend);
            var handle = ((IRmlRenderer)backend).GenerateTexture(pixels, 2, 1);
            return new(handle, 2, 1);
        }))
        {
            Assert.Empty(renderer.Uploads);
            Assert.Equal((2, 1), texture.GetDimensions());
            Assert.Equal((2, 1), texture.GetDimensions());
            var upload = Assert.Single(renderer.Uploads);
            Assert.Equal((2, 1), (upload.Width, upload.Height));
            Assert.Equal(pixels, upload.Pixels);
        }

        Assert.Equal((nuint)73, Assert.Single(renderer.Releases));
    }

    private sealed class LuaCallbackTextureRenderer : IRmlRenderer
    {
        public List<(int Width, int Height, byte[] Pixels)> Uploads { get; } = [];
        public List<nuint> Releases { get; } = [];

        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            Uploads.Add((width, height, pixels.ToArray()));
            return 73;
        }

        public void ReleaseTexture(nuint texture) => Releases.Add(texture);

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
            System.Numerics.Vector2 translation, nuint texture) { }
    }

    private sealed class LuaFontRenderer : IRmlRenderer, IRmlFontEngine
    {
        public IRmlRenderBackend? GlyphBackend { get; private set; }
        public IRmlRenderBackend? TextureBackend { get; private set; }
        public bool Drawn { get; private set; }
        public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size) => 1;
        public RmlFontMetrics GetMetrics(nuint face) => new(16, 12, 4, 16, 8, 2, 1);
        public int MeasureText(in RmlTextRun run, int previousCharacter) => run.Text.Length * 8;
        public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes)
        {
            GlyphBackend = meshes.Renderer;
            var texture = new RmlGlyphTexture(backend =>
            {
                TextureBackend = backend;
                return new(71, 1, 1);
            });
            meshes.AddWithTexture([new(new(0, 0), style.Color), new(new(1, 0), style.Color),
                new(new(0, 1), style.Color)], [0, 1, 2], texture);
            return run.Text.Length * 8;
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
            System.Numerics.Vector2 translation, nuint texture) => Drawn |= texture == 71;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LuaInitializersRegisterNativeValuePropertiesAndScriptMethods(bool suppliedState)
    {
        using var state = suppliedState ? RmlLuaState.Create() : null;
        var builder = RmlUi.CreateBuilder();
        using var ui = (state is null ? builder.WithLua() : builder.WithLua(state)).Build();
        Assert.True(ui.IsLuaEnabled);
        var interpreter = ui.GetLuaState();
        if (state is not null)
            Assert.True(interpreter.IsState(state));
        int depth = interpreter.StackDepth;

        using var context = ui.CreateContext("lua-value-registration", 100, 80);
        using var document = context.LoadDocumentFromMemory("""
            <rml>
                <head><script>
                    function Vector2i:translate(dx, dy)
                        self.x = self.x + dx
                        self.y = self.y + dy
                        return self
                    end
                </script></head>
                <body/>
            </rml>
            """);
        using var chunk = ui.CompileLua("""
            local vector = ...
            assert(getmetatable(vector) == Vector2i and vector.magnitude == 5)
            local translated = vector:translate(6, 7)
            assert(rawequal(translated, vector))
            return translated, Vector2i.new(3, 4)
            """);

        var results = chunk.Invoke([(3, 4)], 2);
        Assert.Equal((9, 11), Assert.IsType<(int X, int Y)>(results[0]));
        Assert.Equal((3, 4), Assert.IsType<(int X, int Y)>(results[1]));
        Assert.Equal(depth, interpreter.StackDepth);
    }

    [Fact]
    public void BuiltInLuaStateViewTracksTheSessionAndProtectedStack()
    {
        using var foreign = RmlLuaState.Create();
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var view = ui.GetLuaState();
        var depth = view.StackDepth;
        Assert.False(view.IsState(foreign));
        Assert.Throws<ArgumentNullException>(() => view.IsState(null!));

        using (var call = ui.CompileLua("return 'done', true"))
            Assert.Equal(new object?[] { "done", true }, call.Invoke([], 2));
        Assert.Throws<RmlException>(() => ui.CompileLua("if"));
        Assert.Equal(depth, view.StackDepth);

        ui.Dispose();
        using var next = RmlUi.CreateBuilder().WithLua().Build();
        Assert.Throws<ObjectDisposedException>(() => _ = view.StackDepth);
        Assert.Throws<ObjectDisposedException>(() => view.IsState(foreign));
        Assert.False(next.GetLuaState().IsState(foreign));
    }

    [Fact]
    public void HostLuaStateViewVerifiesIdentityAndRejectsDisposedHandles()
    {
        using var state = RmlLuaState.Create();
        using var foreign = RmlLuaState.Create();
        using var ui = RmlUi.CreateBuilder().WithLua(state).Build();
        var view = ui.GetLuaState();
        var depth = view.StackDepth;
        Assert.True(view.IsState(state));
        Assert.False(view.IsState(foreign));

        foreign.Dispose();
        Assert.Throws<ObjectDisposedException>(() => view.IsState(foreign));
        state.Dispose();
        Assert.Throws<ObjectDisposedException>(() => view.IsState(state));
        ui.ExecuteLua("assert(type(rmlui) ~= 'nil')");
        Assert.Equal(depth, view.StackDepth);
    }

    [Fact]
    public void LuaStateQueriesRequireLuaAndTheCreatingThread()
    {
        using (var disabled = RmlUi.Create())
            Assert.Throws<InvalidOperationException>(() => disabled.GetLuaState());

        using var state = RmlLuaState.Create();
        using var ui = RmlUi.CreateBuilder().WithLua(state).Build();
        var view = ui.GetLuaState();
        Exception? depthError = null;
        Exception? identityError = null;
        var thread = new Thread(() =>
        {
            depthError = Record.Exception(() => _ = view.StackDepth);
            identityError = Record.Exception(() => view.IsState(state));
        });
        thread.Start();
        thread.Join();
        Assert.IsType<InvalidOperationException>(depthError);
        Assert.IsType<InvalidOperationException>(identityError);
        Assert.True(view.IsState(state));
    }

    [Fact]
    public void NamedGlobalsUsePinnedVariantRulesWithoutCallingMetamethods()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        ui.ExecuteLua("""
            table_value = {}
            function_value = function() end
            setmetatable(_G, {
                __newindex = function() error('raw write expected') end,
                __index = function() error('raw read expected') end
            })
            """);

        Assert.Same(ui, ui.SetLuaGlobalVariant("integer", 42));
        ui.SetLuaGlobalVariant("number", -2.25)
            .SetLuaGlobalVariant("active", true)
            .SetLuaGlobalVariant("caption", "Café 航空")
            .SetLuaGlobalVariant("binary", "prefix\0suffix");
        ui.ExecuteLua("""
            assert(integer == 42 and number == -2.25 and active)
            assert(#binary == 13 and string.byte(binary, 7) == 0)
            """);
        Assert.Equal(42d, Assert.IsType<double>(ui.GetLuaGlobalVariant("integer")));
        Assert.Equal(-2.25d, Assert.IsType<double>(ui.GetLuaGlobalVariant("number")));
        Assert.True(Assert.IsType<bool>(ui.GetLuaGlobalVariant("active")));
        Assert.Equal("Café 航空", Assert.IsType<string>(ui.GetLuaGlobalVariant("caption")));
        Assert.Equal("prefix", Assert.IsType<string>(ui.GetLuaGlobalVariant("binary")));
        Assert.Null(ui.GetLuaGlobalVariant("table_value"));
        Assert.Null(ui.GetLuaGlobalVariant("function_value"));
        Assert.Null(ui.GetLuaGlobalVariant("rmlui"));
        Assert.Null(ui.GetLuaGlobalVariant("missing"));
        ui.SetLuaGlobalVariant("active", null);
        Assert.Null(ui.GetLuaGlobalVariant("active"));
        Assert.Throws<ArgumentException>(() => ui.SetLuaGlobalVariant("unsupported", new object()));
        Assert.Throws<ArgumentException>(() => ui.GetLuaGlobalVariant("bad\0name"));
    }

    [Fact]
    public void ScalarGlobalSnapshotsPreserveTypesAndRejectUserdata()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        ui.ExecuteLua("""
            active = true
            fraction = -2.25
            binary = 'Café' .. string.char(0) .. '航空'
            items = {}
            fn = function() end
            setmetatable(_G, { __index = function() error('raw lookup expected') end })
            """);
        ui.SetLuaGlobalVariant("offset", Vector2.One);
        Assert.Null(ui.GetLuaGlobalScalar("missing"));
        Assert.True(Assert.IsType<bool>(ui.GetLuaGlobalScalar("active")));
        Assert.Equal(-2.25, Assert.IsType<double>(ui.GetLuaGlobalScalar("fraction")));
        var text = Assert.IsType<string>(ui.GetLuaGlobalScalar("binary"));
        Assert.Equal("Café", Assert.IsType<string>(ui.GetLuaGlobalVariant("binary")));
        ui.ExecuteLua("binary = nil; collectgarbage('collect')");
        Assert.Equal("Café\0航空", text);

#if LUA51 || LUA52 || LUAJIT
        ui.SetLuaGlobalVariant("whole", 17);
        Assert.Equal(17d, Assert.IsType<double>(ui.GetLuaGlobalScalar("whole")));
#else
        const long wide = (1L << 53) + 1;
        ui.SetLuaGlobalVariant("whole", wide);
        Assert.Equal(wide, Assert.IsType<long>(ui.GetLuaGlobalScalar("whole")));
#endif
        Assert.IsType<double>(ui.GetLuaGlobalVariant("whole"));
        foreach (var name in new[] { "items", "fn" })
        {
            Assert.Throws<RmlException>(() => ui.GetLuaGlobalScalar(name));
            Assert.Null(ui.GetLuaGlobalVariant(name));
        }
        Assert.Throws<RmlException>(() => ui.GetLuaGlobalScalar("offset"));
        Assert.Equal(Vector2.One, Assert.IsType<Vector2>(ui.GetLuaGlobalVariant("offset")));
        Assert.Throws<ArgumentException>(() => ui.GetLuaGlobalScalar("bad\0name"));
        Assert.True(Assert.IsType<bool>(ui.GetLuaGlobalScalar("active")));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void NamedGlobalVectorsAndColorsRoundTripAsIndependentCopies()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        var offset = new Vector2(-1.25f, 4.5f);
        var tint = new RmlColor(255, 0, 192, 17);
        var linear = new RmlColorF(0.125f, 0.25f, 0.5f, 0.75f);
        ui.SetLuaGlobalVariant("offset", offset)
            .SetLuaGlobalVariant("tint", tint)
            .SetLuaGlobalVariant("linear", linear);
        ui.ExecuteLua("""
            assert(getmetatable(offset) == Vector2f and offset.x == -1.25 and offset.y == 4.5)
            assert(getmetatable(tint) == Colourb and tint.red == 255 and tint.green == 0 and tint.blue == 192 and tint.alpha == 17)
            assert(getmetatable(linear) == Colourf and linear.red == 0.125 and linear.green == 0.25 and linear.blue == 0.5 and linear.alpha == 0.75)
            previous = offset
            previous.x = 8
            """);
        var savedOffset = ui.GetLuaGlobalVariant("offset");
        var savedTint = ui.GetLuaGlobalVariant("tint");
        var savedLinear = ui.GetLuaGlobalVariant("linear");
        ui.SetLuaGlobalVariant("offset", offset);
        ui.ExecuteLua("""
            assert(previous.x == 8 and offset.x == -1.25)
            previous.x, tint.red, linear.alpha = 0, 1, 0.5
            previous, tint, linear = nil, nil, nil
            collectgarbage('collect')
            """);
        Assert.Equal(new Vector2(8, 4.5f), Assert.IsType<Vector2>(savedOffset));
        Assert.Equal(tint, Assert.IsType<RmlColor>(savedTint));
        Assert.Equal(linear, Assert.IsType<RmlColorF>(savedLinear));
        Assert.Equal(offset, Assert.IsType<Vector2>(ui.GetLuaGlobalVariant("offset")));

        Assert.Throws<ArgumentException>(() => ui.SetLuaGlobalVariant("offset", Vector3.One));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void CompiledChunkVectorAndColorArgumentsSurviveTheCallAsIndependentCopies()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        using var chunk = ui.CompileLua("""
            local first, label, tint, linear, second = ...
            assert(getmetatable(first) == Vector2f and first.x == -1.25 and first.y == 4.5)
            assert(getmetatable(tint) == Colourb and tint.red == 255 and tint.green == 0 and tint.blue == 192 and tint.alpha == 17)
            assert(getmetatable(linear) == Colourf and linear.red == 0.125 and linear.green == 0.25 and linear.blue == 0.5 and linear.alpha == 0.75)
            first.x, tint.red, linear.alpha = 8, 3, 0.5
            assert(second.x == -1.25)
            saved_offset, saved_tint, saved_linear = first, tint, linear
            return first, label, tint, linear
            """);
        var offset = new Vector2(-1.25f, 4.5f);
        var tint = new RmlColor(255, 0, 192, 17);
        var linear = new RmlColorF(0.125f, 0.25f, 0.5f, 0.75f);
        Assert.Throws<ArgumentException>(() => chunk.Invoke([offset, "partial", tint, Vector3.One]));
        for (int i = 0; i < 2; i++)
        {
            var result = chunk.Invoke([offset, "色\0sample", tint, linear, offset], 4);
            ui.ExecuteLua("""
                collectgarbage('collect')
                assert(saved_offset.x == 8 and saved_tint.red == 3 and saved_linear.alpha == 0.5)
                saved_offset.x, saved_tint.red, saved_linear.alpha = 0, 0, 0
                saved_offset, saved_tint, saved_linear = nil, nil, nil
                collectgarbage('collect')
                """);
            Assert.Equal(new Vector2(8, 4.5f), Assert.IsType<Vector2>(result[0]));
            Assert.Equal("色\0sample", Assert.IsType<string>(result[1]));
            Assert.Equal(new RmlColor(3, 0, 192, 17), Assert.IsType<RmlColor>(result[2]));
            Assert.Equal(new RmlColorF(0.125f, 0.25f, 0.5f, 0.5f), Assert.IsType<RmlColorF>(result[3]));
        }

        using var many = ui.CompileLua("local last = select(64, ...); return last.x == 1 and last.y == 1");
        object?[] arguments = new object?[64];
        arguments[^1] = Vector2.One;
        Assert.True(Assert.IsType<bool>(Assert.Single(many.Invoke(arguments, 1))));
        using var echo = ui.CompileLua("return ...");
        object?[] maximum = new object?[250];
        maximum[^1] = offset;
        var results = echo.Invoke(maximum, maximum.Length);
        Assert.Equal(offset, Assert.IsType<Vector2>(results[^1]));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void LuaIntegerVectorsPreserveComponentsAndPassToNativeContexts()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        (int X, int Y) original = (16_777_217, -16_777_219);

        ui.SetLuaGlobalVariant("integer_point", original)
            .SetLuaGlobalVariant("integer_dimensions", (160, 120))
            .ExecuteLua("""
                assert(getmetatable(integer_point) == Vector2i)
                assert(integer_point.x == 16777217 and integer_point.y == -16777219)
                local context = assert(rmlui:CreateContext('lua-integer-dimensions', integer_dimensions))
                context.dimensions = Vector2i.new(180, 130)
                copied_dimensions = context.dimensions
                copied_dimensions.x = 1
                assert(context.dimensions.x == 180)
                extreme_point = Vector2i.new(-2147483648, 2147483647)
                """);

        var snapshot = Assert.IsType<(int X, int Y)>(ui.GetLuaGlobalVariant("integer_point"));
        Assert.Equal(original, snapshot);
        Assert.Equal((int.MinValue, int.MaxValue), Assert.IsType<(int, int)>(ui.GetLuaGlobalVariant("extreme_point")));
        Assert.Equal((1, 130), Assert.IsType<(int, int)>(ui.GetLuaGlobalVariant("copied_dimensions")));

        using var chunk = ui.CompileLua("""
            local point = ...
            assert(getmetatable(point) == Vector2i and not rawequal(point, integer_point))
            point.x = point.x + 2
            integer_point.y = 42
            return point
            """);
        Assert.Equal((16_777_219, original.Y), Assert.IsType<(int, int)>(Assert.Single(chunk.Invoke([original], 1))));
        Assert.Equal(original, snapshot);
        Assert.Equal((original.X, 42), Assert.IsType<(int, int)>(ui.GetLuaGlobalVariant("integer_point")));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void LuaIntegerVectorCallbacksReuseTheVectorAndColorArgumentOptIn()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        int unoptedCalls = 0;
        (int X, int Y) received = default;
        ui.BindLuaObject("scalar_only", new object(), new RmlLuaObject<object>()
            .Method("echo", (_, _) => ++unoptedCalls));
        ui.BindLuaObject("integer_vectors", new object(), new RmlLuaObject<object>()
            .AllowVectorAndColorArguments()
            .Method("echo", (_, arguments) => Assert.IsType<(int, int)>(arguments[0]))
            .Property("value", _ => received, (_, value) => received = Assert.IsType<(int, int)>(value)));

        ui.ExecuteLua("""
            local original = Vector2i.new(16777217, -16777219)
            assert(not pcall(function() scalar_only:echo(original) end))
            local copy = integer_vectors:echo(original)
            assert(getmetatable(copy) == Vector2i and not rawequal(copy, original))
            assert(copy.x == original.x and copy.y == original.y)
            integer_vectors.value = original
            original.x = 1
            local captured = integer_vectors.value
            assert(getmetatable(captured) == Vector2i and captured.x == 16777217 and captured.y == -16777219)
            """);

        Assert.Equal(0, unoptedCalls);
        Assert.Equal((16_777_217, -16_777_219), received);
    }

    [Fact]
    public void FinalizedLuaIntegerVectorsCannotResizeOrCreateContexts()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-integer-finalized", 100, 80);
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        ui.ExecuteLua("""
            local context = rmlui.contexts['lua-integer-finalized']
            finalized_integer = Vector2i.new(300, 240)
            debug.getmetatable(finalized_integer).__gc(finalized_integer)
            assert(rmlui:CreateContext('lua-integer-uncreated', finalized_integer) == nil)
            assert(not pcall(function() context.dimensions = finalized_integer end))
            assert(context.dimensions.x == 100 and context.dimensions.y == 80)
            """);

        Assert.Null(ui.GetLuaGlobalVariant("finalized_integer"));
        using var chunk = ui.CompileLua("return finalized_integer");
        Assert.Throws<RmlException>(() => chunk.Invoke([], 1));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void OwnedLuaValueReadsRejectFinalizedRetaggedAndForeignUserdata()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        ui.ExecuteLua("""
            finalized = Vector2f.new(1, 2)
            debug.getmetatable(finalized).__gc(finalized)
            retagged = Colourf.new(1, 0.5, 0.25, 0.75)
            debug.setmetatable(retagged, {})
            foreign = rmlui.contexts
            owned = Colourb.new(4, 3, 2, 1)
            """);
        foreach (var name in new[] { "finalized", "retagged", "foreign" })
        {
            Assert.Null(ui.GetLuaGlobalVariant(name));
            using var invalid = ui.CompileLua($"return owned, {name}");
            Assert.Throws<RmlException>(() => invalid.Invoke([], 2));
            Assert.Equal(depth, state.StackDepth);
        }

        ui.ExecuteLua("debug.setmetatable(retagged, debug.getregistry().Colourf)");
        Assert.Equal(new RmlColorF(1, 0.5f, 0.25f, 0.75f), Assert.IsType<RmlColorF>(ui.GetLuaGlobalVariant("retagged")));
        using var valid = ui.CompileLua("return owned");
        Assert.Equal(new RmlColor(4, 3, 2, 1), Assert.IsType<RmlColor>(Assert.Single(valid.Invoke([], 1))));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void GlobalVectorWriteRequiresTheNativeFinalizerBeforeTakingOwnership()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        ui.ExecuteLua("""
            offset = 'unchanged'
            local registry = debug.getregistry()
            savedVectorType = registry.Vector2f
            registry.Vector2f = {}
            """);
        try
        {
            Assert.Throws<RmlException>(() => ui.SetLuaGlobalVariant("offset", Vector2.One));
            using var chunk = ui.CompileLua("offset = 'ran'");
            Assert.Throws<RmlException>(() => chunk.Invoke([new RmlColor(1, 2, 3, 4), Vector2.One]));
            Assert.Equal(depth, state.StackDepth);
        }
        finally
        {
            ui.ExecuteLua("debug.getregistry().Vector2f = savedVectorType; savedVectorType = nil");
        }

        ui.ExecuteLua("collectgarbage('collect'); assert(offset == 'unchanged')");
        ui.SetLuaGlobalVariant("offset", Vector2.One);
        ui.ExecuteLua("assert(offset.x == 1 and offset.y == 1); offset = nil; collectgarbage('collect')");
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void GlobalIntegersRespectTheInterpreterPrecisionBoundary()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        const long exact = 1L << 53;
        ui.SetLuaGlobalVariant("wide", exact);
        Assert.Equal((double)exact, Assert.IsType<double>(ui.GetLuaGlobalVariant("wide")));
#if LUA51 || LUA52 || LUAJIT
        Assert.Throws<RmlException>(() => ui.SetLuaGlobalVariant("wide", exact + 1));
#else
        ui.SetLuaGlobalVariant("wide", exact + 1);
        using var chunk = ui.CompileLua("return wide");
        Assert.Equal(exact + 1, Assert.IsType<long>(Assert.Single(chunk.Invoke([], 1))));
#endif
        // The pinned variant reader uses lua_tonumber on every interpreter.
        Assert.Equal((double)exact, Assert.IsType<double>(ui.GetLuaGlobalVariant("wide")));
    }

    [Fact]
    public void NamedGlobalIndicesConvertBasesAndRejectInvalidValues()
    {
        using var state = RmlLuaState.Create();
        using var ui = RmlUi.CreateBuilder().WithLua(state).Build();
        Assert.Same(ui, ui.SetLuaGlobalIndex("first", 0));
        ui.SetLuaGlobalIndex("absent", -1).SetLuaGlobalIndex("largest", int.MaxValue - 1);
        ui.ExecuteLua("""
            assert(first == 1 and absent == 0 and largest == 2147483647)
            fractional = 1.5
            too_large = 2147483648
            negative = -1
            text = '1'
            infinite = math.huge
            """);
        Assert.Equal(0, ui.GetLuaGlobalIndex("first"));
        Assert.Equal(-1, ui.GetLuaGlobalIndex("absent"));
        Assert.Equal(int.MaxValue - 1, ui.GetLuaGlobalIndex("largest"));
        foreach (var name in new[] { "fractional", "too_large", "negative", "text", "infinite", "missing" })
            Assert.Throws<RmlException>(() => ui.GetLuaGlobalIndex(name));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.SetLuaGlobalIndex("invalid", -2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.SetLuaGlobalIndex("invalid", int.MaxValue));
        using var chunk = ui.CompileLua("return first == 1");
        Assert.True(Assert.IsType<bool>(Assert.Single(chunk.Invoke([], resultCount: 1))));
    }

    [Fact]
    public void LuaGlobalAccessRequiresAnActiveInterpreter()
    {
        using var ui = RmlUi.Create();
        Assert.Throws<InvalidOperationException>(() => ui.SetLuaGlobalVariant("value", true));
        Assert.Throws<InvalidOperationException>(() => ui.GetLuaGlobalVariant("value"));
        Assert.Throws<InvalidOperationException>(() => ui.GetLuaGlobalScalar("value"));
        Assert.Throws<InvalidOperationException>(() => ui.SetLuaGlobalIndex("value", 0));
        Assert.Throws<InvalidOperationException>(() => ui.GetLuaGlobalIndex("value"));
    }

    [Fact]
    public void InlineListenerRegistrationCannotReplaceLua()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        Assert.Throws<InvalidOperationException>(() => ui.RegisterEventListenerInstancer(_ => null));
        Assert.Throws<InvalidOperationException>(() => ui.ReplaceEventListenerInstancer(_ => null));
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><title>Before</title></head><body><button id="launch" onclick="document.title = 'After'"/></body></rml>
            """).Show();

        document["launch"].Click();

        Assert.Equal("After", document.Title);
    }

    [Fact]
    public void CompiledPluginAndRunningInterpreterMatchThePackage()
    {
#if LUAJIT
        const string expected = "LuaJIT";
        const string script = "assert(jit and jit.version and _VERSION == 'Lua 5.1')";
#else
#if LUA51
        const string expected = "Lua 5.1";
#elif LUA52
        const string expected = "Lua 5.2";
#elif LUA53
        const string expected = "Lua 5.3";
#elif LUA55
        const string expected = "Lua 5.5";
#else
        const string expected = "Lua 5.4";
#endif
        const string script = "assert(_VERSION == '" + expected + "')";
#endif
        Assert.StartsWith(expected, LuaExtensions.LuaVersion);
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        ui.ExecuteLua(script);
    }

    [Fact]
    public void ManagedChunksAndDocumentScriptsUseTheSameInterpreterAndFileProvider()
    {
        using var ui = RmlUi.CreateBuilder()
            .WithLua()
            .WithFileInterface(path => path switch
            {
                "views/setup.lua" => new MemoryStream("suffix = ' from file'"u8.ToArray()),
                "run.lua" => new MemoryStream("rmlui.contexts.hud.documents.menu.title = label .. suffix"u8.ToArray()),
                "append.lua" => new MemoryStream("suffix = ' updated'"u8.ToArray()),
                _ => null
            }).Build();
        Assert.True(ui.IsLuaEnabled);
        using var context = ui.CreateContext("hud", 640, 480);
        using var document = context.LoadDocumentFromMemory("""
            <rml>
              <head>
                <title>Before</title>
                <script>label = 'Hello'</script>
                <script src="setup.lua"></script>
              </head>
              <body id="menu"><button id="apply" onclick="document.title = label .. suffix"/></body>
            </rml>
            """, "views/main.rml").Show();
        document["apply"].Click();
        Assert.Equal("Hello from file", document.Title);
        Assert.Same(ui, ui.ExecuteLua("label = '東京'", "update-label").ExecuteLuaFile("run.lua"));
        Assert.Equal("東京 from file", document.Title);
        document.LoadInlineScript("label = 'C#'").LoadExternalScript("append.lua");
        document["apply"].Click();
        Assert.Equal("C# updated", document.Title);
        document.Title = "Managed";
        ui.ExecuteLua("assert(rmlui.contexts.hud.documents.menu.title == 'Managed')");
    }

    [Fact]
    public void ManagedDocumentScriptLoaderCanHandleRequestsAndDeferOthersToLua()
    {
        var scripts = new List<RmlDocumentScript>();
        var opened = new List<string>();
        var failure = new IOException("managed script loader failed");
        using var ui = RmlUi.CreateBuilder().WithLua().WithFileInterface(path =>
        {
            opened.Add(path);
            return new MemoryStream("document_script_order = document_script_order .. 'B'"u8.ToArray());
        }).WithDocumentScriptLoader(script =>
        {
            scripts.Add(script);
            if (script.SourcePath == "failed-inline")
                throw failure;
            return script.SourcePath.EndsWith(".managed", StringComparison.Ordinal) || script.SourcePath == "handled-inline";
        }).Build();
        using var context = ui.CreateContext("lua-script-loader", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head>
              <script>document_script_order = (document_script_order or '') .. 'A'</script>
              <script src="skip.managed"/>
              <script src="continue.lua"/>
            </head><body/></rml>
            """, "views/menu.rml");
        document.LoadInlineScript("document_script_order = 'unexpected'", "handled-inline")
            .LoadInlineScript("document_script_order = document_script_order .. 'C'");

        Assert.Same(failure, Assert.Throws<IOException>(() =>
            document.LoadInlineScript("document_script_order = 'unexpected'", "failed-inline")));
        ui.ExecuteLua("assert(document_script_order == 'ABC')");
        Assert.Equal(["views/continue.lua"], opened);
        Assert.Equal(["views/menu.rml", "views/skip.managed", "views/continue.lua", "handled-inline", "[inline]", "failed-inline"],
            scripts.Select(script => script.SourcePath));
    }

    [Fact]
    public void FailingManagedLoaderDiscardsLuaInitiatedDocumentsAndSkipsLaterScripts()
    {
        var scripts = new List<string?>();
        var failure = new IOException("loader failed during Lua document load");
        using var ui = RmlUi.CreateBuilder().WithLua().WithFileInterface(path => path switch
        {
            "outer.rml" => new MemoryStream("""
                <rml><head>
                  <script>nested = rmlui.contexts.loading:LoadDocument('inner.rml')</script>
                  <script>after_outer_failure = true</script>
                </head><body id="outer"/></rml>
                """u8.ToArray()),
            "inner.rml" => new MemoryStream("""
                <rml><head>
                  <script>fail</script>
                  <script>after_inner_failure = true</script>
                </head><body id="inner"/></rml>
                """u8.ToArray()),
            _ => null
        }).WithDocumentScriptLoader(script =>
        {
            scripts.Add(script.Content?.Trim());
            if (script.Content?.Trim() == "fail") throw failure;
            return false;
        }).Build();
        using var context = ui.CreateContext("loading", 200, 150);

        Assert.Same(failure, Assert.Throws<IOException>(() =>
            ui.ExecuteLua("outer_result = rmlui.contexts.loading:LoadDocument('outer.rml')")));
        Assert.Equal(0, context.DocumentCount);
        Assert.Equal(["nested = rmlui.contexts.loading:LoadDocument('inner.rml')", "fail"], scripts);
        ui.ExecuteLua("assert(nested == nil and outer_result == nil and after_inner_failure == nil and after_outer_failure == nil)");

        using var recovered = context.LoadDocumentFromMemory("<rml><head><script>recovered = true</script></head><body/></rml>");
        ui.ExecuteLua("assert(recovered == true)");
        Assert.Equal(1, context.DocumentCount);
    }

    [Fact]
    public void ProcessHeaderRunsInlineAndLinkedScriptsInNativeOrder()
    {
        var opened = new List<string>();
        using var ui = RmlUi.CreateBuilder().WithLua().WithFileInterface(path =>
        {
            opened.Add(path);
            return path == "ui/scripts/append.lua"
                ? new MemoryStream("header_order = header_order .. 'B'"u8.ToArray())
                : null;
        }).Build();
        using var context = ui.CreateContext("lua-header", 200, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body/></rml>").Show();
        document.ProcessHeader(new("ui/menu.rml", "Lua header", scripts:
            [
                RmlDocumentResource.Inline("header_order = 'A'", "ui/custom.lua", 25),
                RmlDocumentResource.External("scripts/append.lua"),
                RmlDocumentResource.Inline("header_order = header_order .. 'C'", sourceLine: 27)
            ]));

        ui.ExecuteLua("assert(header_order == 'ABC')");
        Assert.Equal(["ui/scripts/append.lua"], opened);
        Assert.False(document.IsVisible);
    }

    [Fact]
    public void TryExecuteLuaReturnsInterpreterStatusAndPreservesManagedErrors()
    {
        using (var plain = RmlUi.Create())
            Assert.Throws<InvalidOperationException>(() => plain.TryExecuteLua("x = 0"));

        var log = new Log();
        var failure = new IOException("Lua file callback failed.");
        using var ui = RmlUi.CreateBuilder().WithLua().WithSystemInterface(log)
            .WithFileInterface(_ => throw failure).Build();
        var state = ui.GetLuaState();
        int baseline = state.StackDepth;
        Assert.False(ui.TryExecuteLua("if", "invalid-syntax"));
        Assert.False(ui.TryExecuteLua("error('runtime failure')", "try-script"));
        Assert.Contains(log.Messages, line => line.Contains("runtime failure", StringComparison.Ordinal));
        Assert.Throws<ArgumentNullException>(() => ui.TryExecuteLua(null!));
        Assert.Throws<ArgumentException>(() => ui.TryExecuteLuaFile(" "));
        Assert.Same(failure, Assert.Throws<IOException>(() => ui.TryExecuteLuaFile("fail.lua")));
        Assert.True(ui.TryExecuteLua("answer = 42"));
        Assert.Equal(42d, Assert.IsType<double>(ui.GetLuaGlobalVariant("answer")));
        Assert.Equal(baseline, state.StackDepth);
    }

    private sealed class IncompleteLuaFile() : MemoryStream("incomplete_ran = true"u8.ToArray())
    {
        public override long Length => base.Length + 1;
    }

    [Fact]
    public void LuaRuntimeErrorDeliversEventsAlreadyRaisedByTheScript()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-event-on-error", 160, 90);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>").Show();
        var events = new List<RmlEvent>();
        using var subscription = document["target"].Subscribe("beforeerror", events.Add);
        const string script = """
            local doc = rmlui.contexts['lua-event-on-error'].documents[1]
            doc:GetElementById('target'):DispatchEvent('beforeerror', {})
            error('after dispatch')
            """;

        Assert.False(ui.TryExecuteLua(script));
        Assert.Single(events);
        Assert.True(ui.TryExecuteLua("local unrelated = true"));
        Assert.Single(events);
        Assert.Throws<RmlException>(() => ui.ExecuteLua(script));
        Assert.Equal(2, events.Count);
    }

    [Fact]
    public void TryExecuteLuaFileClosesEmptyAndIncompleteStreamsBeforeReturning()
    {
        using var empty = new MemoryStream();
        using var incomplete = new IncompleteLuaFile();
        var log = new Log();
        using var ui = RmlUi.CreateBuilder().WithLua().WithSystemInterface(log).WithFileInterface(path => path switch
        {
            "empty.lua" => empty,
            "incomplete.lua" => incomplete,
            "bad.lua" => new MemoryStream("if"u8.ToArray()),
            "good.lua" => new MemoryStream("assert(incomplete_ran == nil)"u8.ToArray()),
            _ => null
        }).Build();
        var state = ui.GetLuaState();
        int baseline = state.StackDepth;

        Assert.False(ui.TryExecuteLuaFile("missing.lua"));
        Assert.False(ui.TryExecuteLuaFile("empty.lua"));
        Assert.False(empty.CanRead);
        Assert.False(ui.TryExecuteLuaFile("incomplete.lua"));
        Assert.False(incomplete.CanRead);
        Assert.Contains(log.Messages, line => line.Contains("Incomplete read: incomplete.lua", StringComparison.Ordinal));
        Assert.False(ui.TryExecuteLuaFile("bad.lua"));
        Assert.True(ui.TryExecuteLuaFile("good.lua"));
        Assert.Equal(baseline, state.StackDepth);
    }

    [Fact]
    public void ScriptErrorsAreReportedWithoutLosingTheSession()
    {
        var log = new Log();
        using var ui = RmlUi.CreateBuilder().WithLua().WithSystemInterface(log).Build();
        Assert.Throws<RmlException>(() => ui.ExecuteLua("error('bad chunk')", "test"));
        Assert.Contains(log.Messages, line => line.Contains("bad chunk"));
        Assert.Throws<RmlException>(() => ui.ExecuteLua("if"));
        Assert.Throws<RmlException>(() => ui.ExecuteLuaFile("missing-script.lua"));
        Assert.Throws<ArgumentNullException>(() => ui.ExecuteLua(null!));
        Assert.Throws<ArgumentException>(() => ui.ExecuteLuaFile(" "));
        ui.ExecuteLua("assert(2 + 3 == 5)");
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => ui.ExecuteLua("assert(false)"));
    }

    [Fact]
    public void HostStateStaysAliveUntilShutdownAndDisabledSessionsRejectScripts()
    {
        using (var plain = RmlUi.Create())
        {
            Assert.False(plain.IsLuaEnabled);
            Assert.Throws<InvalidOperationException>(() => plain.ExecuteLua("x = 0"));
        }
        using var state = RmlLuaState.Create();
        Assert.False(state.IsInvalid);
        using (var ui = RmlUi.CreateBuilder().WithLua(state).Build())
        {
            state.Dispose();
            ui.ExecuteLua("assert(type(rmlui) ~= 'nil')");
        }
        Assert.True(state.IsClosed);
        Assert.Throws<ObjectDisposedException>(() => RmlUi.CreateBuilder().WithLua(state).Build());
        Assert.Throws<ArgumentNullException>(() => RmlUi.CreateBuilder().WithLua(null!));
        using var next = RmlUi.CreateBuilder().WithLua().Build();
        Assert.StartsWith("Lua", LuaExtensions.LuaVersion);
        Assert.True(next.IsLuaEnabled);
    }

    [Fact]
    public void HostStateCanAttachOnceEvenIfAnEarlierBuildFailedBeforeAttachment()
    {
        using var state = RmlLuaState.Create();
        var builder = RmlUi.CreateBuilder().WithLua(state);
        using (var active = RmlUi.Create())
            Assert.Throws<InvalidOperationException>(() => builder.Build());

        using (var first = builder.Build())
            first.ExecuteLua("assert(type(rmlui) ~= 'nil')");

        Assert.False(state.IsClosed);
        var reuse = Assert.Throws<InvalidOperationException>(() => RmlUi.CreateBuilder().WithLua(state).Build());
        Assert.Contains("Create a new RmlLuaState", reuse.Message);

        using var newState = RmlLuaState.Create();
        using var next = RmlUi.CreateBuilder().WithLua(newState).Build();
        next.ExecuteLua("assert(type(rmlui) ~= 'nil')");
    }

    [Fact]
    public void TryCompileLuaReturnsNullForRejectedSourceAndPreservesTheStack()
    {
        var log = new Log();
        using var ui = RmlUi.CreateBuilder().WithLua().WithSystemInterface(log).Build();
        var state = ui.GetLuaState();
        int depth = state.StackDepth;

        Assert.False(ui.TryCompileLua("compiled_ran = true; if", out var rejected, "@reload-menu.lua"));
        Assert.Null(rejected);
        Assert.Contains(log.Messages, line => line.Contains("reload-menu.lua", StringComparison.Ordinal));
        Assert.Null(ui.GetLuaGlobalScalar("compiled_ran"));
        Assert.Equal(depth, state.StackDepth);

        Assert.True(ui.TryCompileLua("compiled_ran = true; return 'ready'", out var compiled));
        Assert.Null(ui.GetLuaGlobalScalar("compiled_ran"));
        using (compiled)
            Assert.Equal("ready", Assert.IsType<string>(Assert.Single(compiled.Invoke([], 1))));
        Assert.Equal(true, ui.GetLuaGlobalScalar("compiled_ran"));
        Assert.Equal(depth, state.StackDepth);
        Assert.Throws<ObjectDisposedException>(() => compiled.Invoke([]));
    }

    [Fact]
    public void TryCompileLuaPropagatesManagedCallbackExceptionsAndCanRecover()
    {
        var failure = new RmlException("Managed Lua compile logger failed.");
        using var ui = RmlUi.CreateBuilder().WithLua().WithSystemInterface(new FailingCompileLog(failure)).Build();
        var state = ui.GetLuaState();
        int depth = state.StackDepth;

        var actual = Assert.Throws<RmlException>(() => ui.TryCompileLua("if", out _, "@callback-compile.lua"));
        Assert.Same(failure, actual);
        Assert.Equal(depth, state.StackDepth);
        Assert.Throws<ArgumentNullException>(() => ui.TryCompileLua(null!, out _));
        Assert.Throws<ArgumentException>(() => ui.TryCompileLua("return 1", out _, " "));

        Assert.True(ui.TryCompileLua("return 'recovered'", out var compiled));
        using (compiled)
            Assert.Equal("recovered", Assert.IsType<string>(Assert.Single(compiled.Invoke([], 1))));
        Assert.Equal(depth, state.StackDepth);
    }

    private sealed class FailingCompileLog(RmlException failure) : IRmlSystemInterface
    {
        public bool? LogMessage(RmlLogType type, string message) =>
            message.Contains("callback-compile.lua", StringComparison.Ordinal) ? throw failure : true;
    }

    [Fact]
    public void CompiledChunksRunOnlyWhenCalledAndReturnOwnedTypedValues()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var chunk = ui.CompileLua("""
            calls = (calls or 0) + 1
            local flag, absent, label, count = ...
            return flag, absent, label, count, 3.25, calls
            """);
        ui.ExecuteLua("assert(calls == nil)");
        var first = chunk.Invoke([true, null, "東京\0pad", 42], 7);
        Assert.True(Assert.IsType<bool>(first[0]));
        Assert.Null(first[1]);
        Assert.Equal("東京\0pad", Assert.IsType<string>(first[2]));
#if LUA51 || LUA52 || LUAJIT
        Assert.Equal(42.0, Assert.IsType<double>(first[3]));
        Assert.Equal(1.0, Assert.IsType<double>(first[5]));
#else
        Assert.Equal(42L, Assert.IsType<long>(first[3]));
        Assert.Equal(1L, Assert.IsType<long>(first[5]));
#endif
        Assert.Equal(3.25, Assert.IsType<double>(first[4]));
        Assert.Null(first[6]);
        Assert.Equal(new object?[] { false }, chunk.Invoke([false], 1));
        ui.ExecuteLua("assert(calls == 2)");
        Assert.Equal("東京\0pad", Assert.IsType<string>(first[2]));
        chunk.Dispose();
        Assert.Throws<ObjectDisposedException>(() => chunk.Invoke([], 0));
    }

    [Fact]
    public void CapturedLuaFunctionRetainsItsClosureAndDoesNotResolveGlobalsAgain()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        ui.ExecuteLua("""
            local total = 0
            _G['counter:東京'] = function(value)
                if value == 'fail' then error('protected capture test') end
                total = total + value
                return tostring(total)
            end
            callable_table = setmetatable({}, { __call = function() return true end })
            capture_lookup_calls = 0
            setmetatable(_G, { __index = function()
                capture_lookup_calls = capture_lookup_calls + 1
                return function() return 'synthetic global' end
            end })
            """);
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        Assert.False(ui.TryCaptureLuaFunction("missing", out var missing));
        Assert.Null(missing);
        Assert.False(ui.TryCaptureLuaFunction("callable_table", out var table));
        Assert.Null(table);
        Assert.Throws<RmlException>(() => ui.CaptureLuaFunction("missing"));
        ui.ExecuteLua("assert(capture_lookup_calls == 0)");
        Assert.Equal(depth, state.StackDepth);

        using var original = ui.CaptureLuaFunction("counter:東京");
        ui.ExecuteLua("_G['counter:東京'] = function() return 'replacement' end");
        using var replacement = ui.CaptureLuaFunction("counter:東京");
        Assert.Equal("2", Assert.Single(original.Invoke([2], 1)));
        Assert.False(original.TryInvoke(["fail"], out var failed, 1));
        Assert.Null(failed);
        Assert.Equal(depth, state.StackDepth);
        Assert.Equal("5", Assert.Single(original.Invoke([3], 1)));
        Assert.Equal("replacement", Assert.Single(replacement.Invoke([], 1)));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void LuaFunctionCaptureRejectsMalformedUtf16WithoutResolvingAReplacementCharacter()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        ui.ExecuteLua("_G['lookup:�'] = function() return 'real global' end");
        Assert.Throws<System.Text.EncoderFallbackException>(() => ui.TryCaptureLuaFunction("lookup:\uD800", out _));
        using var found = ui.CaptureLuaFunction("lookup:�");
        Assert.Equal("real global", Assert.Single(found.Invoke([], 1)));
    }

    [Fact]
    public void LuaTableFunctionCaptureFollowsLiteralKeysWithoutRunningMetamethods()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        ui.ExecuteLua("""
            table_lookup_calls = 0
            local function missing()
                table_lookup_calls = table_lookup_calls + 1
                return function() return 'synthetic function' end
            end
            local meta = { __index = missing }
            local count = 0
            local call = function(increment)
                count = count + increment
                return tostring(count)
            end
            member_weak = setmetatable({ call }, { __mode = 'v' })
            local api = setmetatable({
                ['call:東京'] = call,
                ['replacement:�'] = function() return 'replacement character key' end,
                [''] = function() return 'empty key' end
            }, meta)
            _G['module.v1'] = setmetatable({ ['api.core'] = api, value = 12 }, meta)
            literal_function = function() return 'literal global' end
            setmetatable(_G, meta)
            """);
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        Assert.False(ui.TryCaptureLuaFunction("missing_module", ["call"], out var missingGlobal));
        Assert.Null(missingGlobal);
        Assert.False(ui.TryCaptureLuaFunction("module.v1", ["missing", "call"], out var missingTable));
        Assert.Null(missingTable);
        Assert.False(ui.TryCaptureLuaFunction("module.v1", ["api.core", "missing"], out var missingFunction));
        Assert.Null(missingFunction);
        Assert.False(ui.TryCaptureLuaFunction("module.v1", ["value", "call"], out _));
        Assert.False(ui.TryCaptureLuaFunction("module.v1", ["api.core"], out _));
        Assert.Throws<RmlException>(() => ui.CaptureLuaFunction("module.v1", ["api", "core", "call:東京"]));
        Assert.Throws<System.Text.EncoderFallbackException>(() =>
            ui.TryCaptureLuaFunction("module.v1", ["api.core", "replacement:\uD800"], out _));
        ui.ExecuteLua("assert(table_lookup_calls == 0)");
        Assert.Equal(depth, state.StackDepth);

        using var emptyKey = ui.CaptureLuaFunction("module.v1", ["api.core", ""]);
        using var unicode = ui.CaptureLuaFunction("module.v1", ["api.core", "replacement:�"]);
        using var literal = ui.CaptureLuaFunction("literal_function", []);
        Assert.Equal("empty key", Assert.Single(emptyKey.Invoke([], 1)));
        Assert.Equal("replacement character key", Assert.Single(unicode.Invoke([], 1)));
        Assert.Equal("literal global", Assert.Single(literal.Invoke([], 1)));
        using var original = ui.CaptureLuaFunction("module.v1", ["api.core", "call:東京"]);
        Assert.Equal("2", Assert.Single(original.Invoke([2], 1)));
        ui.ExecuteLua("""
            _G['module.v1'] = { ['api.core'] = { ['call:東京'] = function() return 'new function' end } }
            collectgarbage()
            assert(member_weak[1] ~= nil)
            """);
        using var replacement = ui.CaptureLuaFunction("module.v1", ["api.core", "call:東京"]);
        Assert.Equal("5", Assert.Single(original.Invoke([3], 1)));
        original.Dispose();
        ui.ExecuteLua("collectgarbage(); assert(member_weak[1] == nil)");
        Assert.Equal("new function", Assert.Single(replacement.Invoke([], 1)));
        Assert.Equal(depth, state.StackDepth);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LuaReferenceMutationsSurviveErrorsInProtectedReturnHooks(bool fromTable)
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var state = ui.GetLuaState();
        ui.ExecuteLua("""
            first = function() return 'first' end
            blocked = function() return 'blocked' end
            blocked_weak = setmetatable({ blocked }, { __mode = 'v' })
            second = function() return 'second' end
            capture_members = { blocked = blocked, second = second }
            harmless_hook = function() end
            return_hook_failed = false
            failing_hook = function()
                local frame = debug.getinfo(2, 'S')
                if frame and frame.what == 'C' and not debug.getinfo(3, 'S') then
                    return_hook_failed = true
                    error('reference return hook failed')
                end
            end
            """);
        using var first = ui.CaptureLuaFunction("first");
        using var compiled = ui.CompileLua("return 'compiled'");
        int depth = state.StackDepth;
        ui.ExecuteLua("debug.sethook(harmless_hook, 'r')");
        try
        {
            using var hooked = ui.CaptureLuaFunction("second");
            using var hookedChunk = ui.CompileLua("return 'hooked'");
            Assert.Equal("second", Assert.Single(hooked.Invoke([], 1)));
        }
        finally
        {
            ui.ExecuteLua("local hook = debug.gethook(); debug.sethook(); assert(hook == harmless_hook)");
        }

        bool captureSucceeded;
        ui.ExecuteLua("debug.sethook(failing_hook, 'r')");
        try
        {
            // Some interpreters do not dispatch a return hook from a C function
            // passed directly to the C API's protected call.
            captureSucceeded = fromTable
                ? ui.TryCaptureLuaFunction("capture_members", ["blocked"], out var captured)
                : ui.TryCaptureLuaFunction("blocked", out captured);
            if (captureSucceeded)
            {
                Assert.IsType<RmlLuaFunction>(captured).Dispose();
            }
            else
            {
                Assert.Null(captured);
                Assert.False(ui.TryCompileLua("return 'blocked'", out var rejectedChunk));
                Assert.Null(rejectedChunk);
                Assert.Throws<RmlException>(first.Dispose);
                Assert.Throws<ObjectDisposedException>(() => first.Invoke([], 1));
            }
            Assert.Equal(depth, state.StackDepth);
        }
        finally
        {
            ui.ExecuteLua("local hook = debug.gethook(); debug.sethook(); assert(hook == failing_hook)");
        }

        Assert.Equal(!captureSucceeded, ui.GetLuaGlobalScalar("return_hook_failed"));
        ui.ExecuteLua("blocked = nil; capture_members.blocked = nil; collectgarbage(); assert(blocked_weak[1] == nil)");
        using var second = fromTable
            ? ui.CaptureLuaFunction("capture_members", ["second"])
            : ui.CaptureLuaFunction("second");
        Assert.Equal("second", Assert.Single(second.Invoke([], 1)));
        Assert.Equal("compiled", Assert.Single(compiled.Invoke([], 1)));
        first.Dispose();
        compiled.Dispose();
        Assert.Throws<ObjectDisposedException>(() => first.Invoke([], 1));
        Assert.Throws<ObjectDisposedException>(() => compiled.Invoke([], 1));
        Assert.Equal("second", Assert.Single(second.Invoke([], 1)));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void CapturedLuaFunctionReleasesItsRegistryReferenceBeforeTheHostStateCloses()
    {
        using var state = RmlLuaState.Create();
        RmlLuaFunction oldFunction;
        using (var ui = RmlUi.CreateBuilder().WithLua(state).Build())
        {
            ui.ExecuteLua("""
                captured = function() return 'first session' end
                capture_weak = setmetatable({ captured }, { __mode = 'v' })
                """);
            using (var temporary = ui.CaptureLuaFunction("captured"))
            {
                ui.ExecuteLua("captured = nil; collectgarbage(); assert(capture_weak[1] ~= nil)");
                Assert.Equal("first session", Assert.Single(temporary.Invoke([], 1)));
                temporary.Dispose();
                Assert.Throws<ObjectDisposedException>(() => temporary.Invoke([], 0));
                ui.ExecuteLua("collectgarbage(); assert(capture_weak[1] == nil)");
            }

            ui.ExecuteLua("""
                captured = function() return 'retained until shutdown' end
                capture_weak[1] = captured
                """);
            oldFunction = ui.CaptureLuaFunction("captured");
            ui.ExecuteLua("captured = nil; collectgarbage(); assert(capture_weak[1] ~= nil)");
            state.Dispose();
            Assert.Equal("retained until shutdown", Assert.Single(oldFunction.Invoke([], 1)));
        }

        Assert.True(state.IsClosed);
        using var next = RmlUi.CreateBuilder().WithLua().Build();
        next.ExecuteLua("captured = function() return 'second session' end");
        using var active = next.CaptureLuaFunction("captured");
        Assert.Throws<ObjectDisposedException>(() => oldFunction.Invoke([], 1));
        oldFunction.Dispose();
        Assert.Equal("second session", Assert.Single(active.Invoke([], 1)));
    }

    [Fact]
    public void FailedCompileAndProtectedCallsLeaveTheHostStateUsable()
    {
        var log = new Log();
        using var state = RmlLuaState.Create();
        using (var ui = RmlUi.CreateBuilder().WithLua(state).WithSystemInterface(log).Build())
        {
            Assert.Throws<RmlException>(() => ui.CompileLua("if", "broken-source"));
            using var broken = ui.CompileLua("error('broken protected call')");
            Assert.Throws<RmlException>(() => broken.Invoke([], 0));
            Assert.Contains(log.Messages, line => line.Contains("broken protected call", StringComparison.Ordinal));
            using var unsupported = ui.CompileLua("return {}");
            Assert.Throws<RmlException>(() => unsupported.Invoke([], 1));
            using var live = ui.CompileLua("return ...");
            Assert.Throws<ArgumentException>(() => live.Invoke([new object()], 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => live.Invoke([], -1));
#if LUA51 || LUA52 || LUAJIT
            Assert.Throws<RmlException>(() => live.Invoke([long.MaxValue], 1));
#else
            Assert.Equal(long.MaxValue, Assert.IsType<long>(Assert.Single(live.Invoke([long.MaxValue], 1))));
#endif
            state.Dispose();
            Assert.Equal("after errors", Assert.IsType<string>(Assert.Single(live.Invoke(["after errors"], 1))));
            ui.Dispose();
            Assert.Throws<ObjectDisposedException>(() => live.Invoke([], 0));
        }
        Assert.True(state.IsClosed);
        using var next = RmlUi.CreateBuilder().WithLua().Build();
        using var chunk = next.CompileLua("return true");
        Assert.True(Assert.IsType<bool>(Assert.Single(chunk.Invoke([], 1))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TryInvokeDiscardsFailedResultsAndDeliversPriorEvents(bool runtimeError)
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-try-invoke", 160, 90);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>").Show();
        var events = new List<RmlEvent>();
        using var subscription = document["target"].Subscribe("beforeerror", events.Add);
        using var chunk = ui.CompileLua("""
            local mode = ...
            if mode == 'success' then return 'ready', true end
            local document = rmlui.contexts['lua-try-invoke'].documents[1]
            document:GetElementById('target'):DispatchEvent('beforeerror', {})
            if mode == 'runtime' then error('after dispatch') end
            return 'copied first', {}
            """);
        var state = ui.GetLuaState();
        int depth = state.StackDepth;

        Assert.False(chunk.TryInvoke([runtimeError ? "runtime" : "unsupported"], out var rejected, 2));
        Assert.Null(rejected);
        Assert.Single(events);
        Assert.Equal(depth, state.StackDepth);

        Assert.True(chunk.TryInvoke(["success"], out var results, 2));
        Assert.Equal(new object?[] { "ready", true }, results);
        Assert.Single(events);
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void TryInvokePropagatesManagedCallbackExceptionsAndChecksDisposedChunks()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var failure = new RmlException("Managed Lua invocation callback failed.");
        ui.BindLuaObject("failing_host", new object(), new RmlLuaObject<object>()
            .Method("fail", (_, _) => throw failure));
        using var chunk = ui.CompileLua("""
            if ... then
                assert(not pcall(function() failing_host:fail() end))
            end
            return 'recovered'
            """);
        var state = ui.GetLuaState();
        int depth = state.StackDepth;

        Assert.Same(failure, Assert.Throws<RmlException>(() => chunk.TryInvoke([true], out _, 1)));
        Assert.Equal(depth, state.StackDepth);
        Assert.Throws<ArgumentException>(() => chunk.TryInvoke([new object()], out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => chunk.TryInvoke([], out _, -1));

        Assert.True(chunk.TryInvoke([false], out var results, 1));
        Assert.Equal("recovered", Assert.IsType<string>(Assert.Single(results)));
        Assert.Equal(depth, state.StackDepth);

        chunk.Dispose();
        Assert.Throws<ObjectDisposedException>(() => chunk.TryInvoke([], out _));
    }

    [Fact]
    public void CompiledChunksEnforcePortableFixedResultLimit()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var chunk = ui.CompileLua("return true");
        var maximum = chunk.Invoke([], 250);
        Assert.Equal(250, maximum.Length);
        Assert.True(Assert.IsType<bool>(maximum[0]));
        Assert.All(maximum.Skip(1), Assert.Null);

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => chunk.Invoke([], 251));
        Assert.Equal("resultCount", error.ParamName);
        Assert.True(Assert.IsType<bool>(Assert.Single(chunk.Invoke([], 1))));
    }

    private sealed class Log : IRmlSystemInterface
    {
        public List<string> Messages { get; } = [];
        public bool? LogMessage(RmlLogType type, string message) { Messages.Add(message); return true; }
    }

    [Theory]
    [InlineData("rmlui-debug-log")]
    [InlineData("rmlui-debug-data-models")]
    public void DebuggerMenuUnloadCanLogWhileAnotherDebuggerDocumentIsBeingDestroyed(string documentId)
    {
        var log = new Log();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(log).WithLua().Build();
        using var host = ui.CreateContext("debug-host", 640, 480);
        using var debugger = RmlDebugger.Initialize(host);
        ui.ExecuteLua("""
            local menu = assert(rmlui.contexts['debug-host'].documents['rmlui-debug-menu'])
            menu:AddEventListener('unload', function()
                Log.Message(Log.logtype.warning, 'during debugger menu unload')
            end)
            """);

        var document = Assert.IsType<RmlDocument>(host.GetDocument(documentId));
        document.Close();
        Assert.DoesNotContain("during debugger menu unload", log.Messages);
        host.Update();
        Assert.Contains("during debugger menu unload", log.Messages);
        Assert.Null(host.GetDocument("rmlui-debug-menu"));
        ui.LogMessage(RmlLogType.Warning, "after external debugger close");
        Assert.Contains("after external debugger close", log.Messages);

        debugger.Dispose();
        Assert.Equal(0, host.DocumentCount);
        using var replacement = RmlDebugger.Initialize(host);
        Assert.NotNull(host.GetDocument(documentId));
    }

    [Fact]
    public void NamedGlobalLengthUsesPinnedMetamethodsAndRestoresTheStack()
    {
        var log = new Log();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(log).WithLua().Build();
        var state = ui.GetLuaState();
        int baseline = state.StackDepth;
        ui.ExecuteLua("""
            binary = '航空' .. string.char(0) .. 'x'
            sequential = { 10, 20, 30 }
            sized = setmetatable({}, { __len = function() return 27 end })
            broken = setmetatable({}, { __len = function() error('length failed') end })
            noninteger = setmetatable({}, { __len = function() return 'bad' end })
            setmetatable(_G, { __index = function() error('global lookup should be raw') end })
            """);

        Assert.Equal(8L, ui.GetLuaGlobalLength("binary"));
        Assert.Equal(3L, ui.GetLuaGlobalLength("sequential"));
        Assert.Equal(27L, ui.GetLuaGlobalLength("sized"));
        Assert.Throws<RmlException>(() => ui.GetLuaGlobalLength("broken"));
        Assert.Contains(log.Messages, message => message.Contains("length failed", StringComparison.Ordinal));
        Assert.Throws<RmlException>(() => ui.GetLuaGlobalLength("noninteger"));
        Assert.Throws<RmlException>(() => ui.GetLuaGlobalLength("missing"));
        Assert.DoesNotContain(log.Messages, message => message.Contains("global lookup should be raw", StringComparison.Ordinal));
        Assert.Equal(baseline, state.StackDepth);
        Assert.Equal(27L, ui.GetLuaGlobalLength("sized"));
        Assert.Equal(baseline, state.StackDepth);
    }
}
