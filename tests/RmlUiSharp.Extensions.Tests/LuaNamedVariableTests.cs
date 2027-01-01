using System.Numerics;
using System.Text;

namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class LuaNamedVariableTests
{
    [Fact]
    public void NamedLuaRootRefreshRendersNewBackingRowsAndClearsTheDirtyBit()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("named-dirty", 240, 100);
        using var other = ui.CreateContext("named-dirty-other", 240, 100);
        const string modelName = "Räksmörgås";
        ui.ExecuteLua("""
            local context = rmlui.contexts['named-dirty']
            local other = rmlui.contexts['named-dirty-other']
            backing_rows = {'First'}
            assert(context:OpenDataModel('Räksmörgås', {rows = backing_rows, title = 'Keep'}))
            assert(other:OpenDataModel('Räksmörgås', {rows = {'Other'}}))
            """);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model='Räksmörgås'>
                <p data-for='row : rows'><span class='entry'>{{row}}</span></p>
            </body></rml>
            """).Show();
        context.Update();
        other.Update();

        ui.ExecuteLua("backing_rows[2] = 'Second'");
        Assert.Equal(2, context.GetDataModelVariable(modelName, "rows").GetLuaTableRawLength());
        context.Update();
        Assert.Equal("First", Assert.Single(document.QueryAll(".entry")).TextContent);

        Assert.False(context.IsDataModelVariableDirty(modelName, "rows"));
        Assert.False(context.DirtyDataModelVariable("räksmörgås", "rows"));
        Assert.False(context.DirtyDataModelVariable(modelName, "Rows"));
        Assert.False(context.DirtyDataModelVariable(modelName, "rows[0]"));
        Assert.Throws<EncoderFallbackException>(() => context.DirtyDataModelVariable("\uD800", "rows"));
        Assert.True(context.DirtyDataModelVariable(modelName, "rows"));
        Assert.True(context.IsDataModelVariableDirty(modelName, "rows"));
        Assert.False(context.IsDataModelVariableDirty(modelName, "title"));
        Assert.False(other.IsDataModelVariableDirty(modelName, "rows"));
        context.Update();
        Assert.Equal(new[] { "First", "Second" }, document.QueryAll(".entry").Select(row => row.TextContent));
        Assert.False(context.IsDataModelVariableDirty(modelName, "rows"));

        Assert.True(context.RemoveNativeDataModel(modelName));
        Assert.False(context.IsDataModelVariableDirty(modelName, "rows"));
        Assert.False(context.DirtyDataModelVariable(modelName, "rows"));
        Assert.True(other.DirtyDataModelVariable(modelName, "rows"));
    }

    [Fact]
    public void NamedLuaWritesUpdateOnlyTheMaterializedLeafOfTheAddressedRoot()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-leaf-write", 240, 100);
        using var managed = context.CreateDataModel("model").Bind("sibling", "Managed");
        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-leaf-write']
            backing = { item = {title = 'Before', unused = 'Uncached', ['�'] = 'Keep'}, sequence = {7} }
            local linked = {}
            model = assert(context:OpenDataModel('model', {settings = backing, mirror = backing, linked = linked}))
            local original = model.settings.item
            linked.foreign = original
            assert(original.title == 'Before' and original['�'] == 'Keep' and model.mirror.item.title == 'Before')
            assert(model.linked.foreign.title == 'Before' and model.settings.sequence[1] == 7)
            """);

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model='model'>
                <p id='output'>{{settings.item.title}}</p><p id='mirror'>{{mirror.item.title}}</p>
            </body></rml>
            """).Show();
        context.Update();

        var root = context.GetWritableDataModelVariable("model", "settings");
        var title = root.Member("item").Member("title");
        var unused = root.Member("item").Member("unused");
        Assert.True(unused.TryGetValue(out var uncached));
        Assert.Equal("Uncached", uncached);
        Assert.False(unused.TrySetValue("Do not create a slot"));
        Assert.False(root.Member("item").TrySetValue("Do not replace a table"));
        var foreign = context.GetWritableDataModelVariable("model", "linked").Member("foreign").Member("title");
        Assert.True(foreign.TryGetValue(out var alias));
        Assert.Equal("Before", alias);
        Assert.False(foreign.TrySetValue("Wrong root"));
        Assert.False(title.TrySetValue(new Vector3(1, 2, 3)));
        Assert.False(title.TrySetValue(null));
        Assert.Throws<EncoderFallbackException>(() => title.TrySetValue("\uD800"));
        Assert.Throws<EncoderFallbackException>(() =>
            managed.Variable("settings").Member("item").Member("\uD800").TrySetValue("Wrong encoded key"));
        Assert.False(managed.IsDirty("sibling"));

        Assert.True(title.TrySetValue("Updated"));
        var sequence = managed.Variable("settings").Member("sequence").At(0);
        Assert.False(sequence.TrySetValue(double.NaN));
        Assert.True(sequence.TrySetValue(8.5d));
        Assert.True(sequence.TryGetValue(out var numeric));
        Assert.Equal(8.5d, Assert.IsType<double>(numeric));
        Assert.False(managed.IsDirty("sibling"));
        context.Update();
        Assert.Equal("Updated", document["output"].TextContent);
        Assert.Equal("Before", document["mirror"].TextContent);
        ui.ExecuteLua("""
            assert(model.settings.item.title == 'Updated' and model.settings.sequence[1] == 8.5)
            assert(model.mirror.item.title == 'Before' and backing.item.title == 'Before')
            assert(backing.sequence[1] == 7 and backing.item.unused == 'Uncached' and model.settings.item['�'] == 'Keep')
            """);
    }

    [Fact]
    public void NamedLuaScalarMaterializationKeepsRawValuesAndOnlyCreatesTheAddressedSlot()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-materialization", 240, 100);
        using var managed = context.CreateDataModel("model").Bind("managed_title", "Managed");
        int hookCalls = 0;
        ui.BindLuaObject("recorder", new object(), new RmlLuaObject<object>()
            .Method("record", (_, _) =>
            {
                hookCalls++;
                return null;
            }));
        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-materialization']
            local function unexpected()
                error('expected a raw table lookup')
            end
            backing = setmetatable({item = setmetatable({
                'Original', title = 'Before', bytes = 'a' .. string.char(0) .. 'b',
                live = true, object = {}, overwritten = 'Hidden'
            }, {__index = unexpected}), fresh = {title = 'Later'}}, {__index = unexpected})
            local linked = {}
            model = assert(context:OpenDataModel('model', {settings = backing, mirror = backing, linked = linked}))
            local parent = model.settings.item
            linked.foreign = parent
            assert(model.linked.foreign == parent)
            assert(parent.overwritten == 'Hidden')
            parent.overwritten = nil
            assert(parent.overwritten == nil)
            """);
        context.Update();
        ui.ExecuteLua("""
            hook = function() recorder:record() end
            debug.sethook(hook, 'cr', 73)
            """);

        var root = context.GetWritableDataModelVariable("model", "settings");
        var parent = root.Member("item");
        var title = parent.Member("title");
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        int beforeMaterialization = hookCalls;

        Assert.False(root.TryMaterializeLuaScalar());
        Assert.False(root.Member("fresh").Member("title").TryMaterializeLuaScalar());
        Assert.False(parent.Member("missing").TryMaterializeLuaScalar());
        Assert.False(parent.Member("object").TryMaterializeLuaScalar());
        Assert.False(parent.Member("overwritten").TryMaterializeLuaScalar());
        Assert.False(context.GetWritableDataModelVariable("model", "linked")
            .Member("foreign").Member("title").TryMaterializeLuaScalar());
        Assert.False(context.GetWritableDataModelVariable("model", "managed_title").TryMaterializeLuaScalar());
        Assert.Throws<EncoderFallbackException>(() => parent.Member("\uD800").TryMaterializeLuaScalar());

        Assert.True(title.TryGetValue(out var original));
        Assert.Equal("Before", original);
        Assert.False(title.TrySetValue("Uncached"));
        Assert.True(title.TryMaterializeLuaScalar());
        Assert.True(title.TryMaterializeLuaScalar());
        Assert.True(parent.At(0).TryMaterializeLuaScalar());
        Assert.True(parent.Member("bytes").TryMaterializeLuaScalar());
        Assert.True(parent.Member("live").TryMaterializeLuaScalar());
        Assert.False(context.IsDataModelVariableDirty("model", "settings"));
        Assert.Equal(beforeMaterialization, hookCalls);
        Assert.Equal(depth, state.StackDepth);

        ui.ExecuteLua("""
            local current, mask, count = debug.gethook()
            debug.sethook()
            assert(current == hook and mask == 'cr' and count == 73)
            backing.item.title = 'Backing changed'
            backing.item[1] = 'Backing index changed'
            backing.item.bytes = 'Backing bytes changed'
            backing.item.live = false
            assert(model.settings.item.title == 'Before' and model.settings.item[1] == 'Original')
            assert(model.settings.item.bytes == 'a' .. string.char(0) .. 'b' and model.settings.item.live)
            assert(model.mirror.item.title == 'Backing changed' and model.mirror.item[1] == 'Backing index changed')
            """);
        Assert.True(title.TrySetValue("Written"));
        Assert.True(context.IsDataModelVariableDirty("model", "settings"));
        Assert.False(context.IsDataModelVariableDirty("model", "mirror"));
        Assert.False(context.IsDataModelVariableDirty("model", "managed_title"));
        ui.ExecuteLua("assert(model.settings.item.title == 'Written' and backing.item.title == 'Backing changed')");
        Assert.True(context.RemoveNativeDataModel("model"));
        Assert.False(title.TryMaterializeLuaScalar());
    }

    [Fact]
    public void NamedLuaWritesConvertScalarTypesAfterExplicitMaterialization()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-materialized-conversions", 240, 100);
        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-materialized-conversions']
            local function unexpected()
                error('expected a raw table lookup')
            end
            backing = {child = setmetatable({value = 7}, {__index = unexpected, __newindex = unexpected})}
            model = assert(context:OpenDataModel('model', {settings = backing, mirror = backing}))
            assert(model.settings.child)
            """);
        var child = context.GetWritableDataModelVariable("model", "settings").Member("child");
        var leaf = child.Member("value");
        var state = ui.GetLuaState();
        int depth = state.StackDepth;

        Assert.False(child.Member("absent").TryMaterializeLuaScalar());
        Assert.False(leaf.TrySetValue(int.MaxValue));
        Assert.False(leaf.TrySetValue(float.PositiveInfinity));
        Assert.False(context.IsDataModelVariableDirty("model", "settings"));
        ui.ExecuteLua("backing.child.value = 17");
        Assert.True(leaf.TryGetValue(out var raw));
        Assert.Equal(17d, Assert.IsType<double>(raw));

        Assert.True(leaf.TryMaterializeLuaScalar());
        Assert.False(leaf.TrySetValue(double.NegativeInfinity));
        Assert.Throws<ArgumentException>(() => leaf.TrySetValue("a\0b"));
        Assert.False(context.IsDataModelVariableDirty("model", "settings"));
        ui.ExecuteLua("backing.child.value = 19");
        Assert.True(leaf.TryGetValue(out var cached));
        Assert.Equal(17d, Assert.IsType<double>(cached));

        Assert.True(leaf.TrySetValue(int.MaxValue));
        Assert.True(context.IsDataModelVariableDirty("model", "settings"));
        ui.ExecuteLua("""
            assert(model.settings.child.value == 2147483647)
            if math.type then assert(math.type(model.settings.child.value) == 'integer') end
            """);

        const float fraction = 0.1f;
        Assert.True(leaf.TrySetValue(fraction));
        Assert.True(leaf.TryGetValue(out var number));
        Assert.Equal((double)fraction, Assert.IsType<double>(number));
        ui.ExecuteLua("if math.type then assert(math.type(model.settings.child.value) == 'float') end");

        Assert.True(leaf.TrySetValue(false));
        Assert.True(leaf.TryGetValue(out var boolean));
        Assert.False(Assert.IsType<bool>(boolean));
        Assert.False(context.IsDataModelVariableDirty("model", "mirror"));
        Assert.Equal(depth, state.StackDepth);
        ui.ExecuteLua("assert(model.settings.child.value == false and backing.child.value == 19 and model.mirror.child.value == 19)");
    }

    [Fact]
    public void NamedLuaScalarMaterializationHandlesAPathBeyondTheMinimumLuaStack()
    {
        const int depth = 12;
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-materialization-deep", 240, 100);
        ui.ExecuteLua($$"""
            local context = rmlui.contexts['native-model-materialization-deep']
            backing_leaf = {value = 'Before'}
            local backing = backing_leaf
            for i = 1, {{depth}} do backing = {child = backing} end
            local model = assert(context:OpenDataModel('model', {tree = backing}))
            leaf_proxy = model.tree
            for i = 1, {{depth}} do leaf_proxy = assert(leaf_proxy.child) end
            """);

        var parent = context.GetWritableDataModelVariable("model", "tree");
        for (int i = 0; i < depth; i++)
            parent = parent.Member("child");
        var leaf = parent.Member("value");
        var state = ui.GetLuaState();
        int stackDepth = state.StackDepth;

        Assert.False(leaf.TrySetValue("Uncached"));
        Assert.True(leaf.TryMaterializeLuaScalar());
        Assert.True(leaf.TryMaterializeLuaScalar());
        Assert.False(context.IsDataModelVariableDirty("model", "tree"));
        Assert.True(leaf.TrySetValue("Written"));
        Assert.Equal(stackDepth, state.StackDepth);

        ui.ExecuteLua("assert(leaf_proxy.value == 'Written' and backing_leaf.value == 'Before')");
    }

    [Fact]
    public void NamedLuaScalarMaterializationRejectsReentryFromACoroutineCallback()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-materialization-reentry", 240, 100);
        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-materialization-reentry']
            assert(context:OpenDataModel('model', {settings = {title = 'Before'}}))
            """);
        var title = context.GetWritableDataModelVariable("model", "settings").Member("title");
        Exception? callbackError = null;
        ui.BindLuaObject("materializer", new object(), new RmlLuaObject<object>()
            .Method("run", (_, _) =>
            {
                callbackError = Record.Exception(() => title.TryMaterializeLuaScalar());
                return null;
            }));

        ui.ExecuteLua("assert(coroutine.resume(coroutine.create(function() materializer:run() end)))");

        Assert.IsType<InvalidOperationException>(callbackError);
        Assert.False(title.TrySetValue("Uncached"));
        Assert.True(title.TryMaterializeLuaScalar());
        Assert.True(title.TrySetValue("Written"));
    }

    [Fact]
    public void NamedLuaLeafWritesFollowCachedAncestorReplacementAndPreserveDebugHooks()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-leaf-replace", 220, 100);
        int hookCalls = 0;
        ui.BindLuaObject("recorder", new object(), new RmlLuaObject<object>()
            .Method("record", (_, _) =>
            {
                hookCalls++;
                return null;
            }));
        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-leaf-replace']
            model = assert(context:OpenDataModel('model', {items = {{title = 'Original'}}}))
            original = model.items[1]
            assert(original.title == 'Original')
            leaf_hook = function() recorder:record() end
            debug.sethook(leaf_hook, 'cr', 73)
            """);

        var address = context.GetWritableDataModelVariable("model", "items").At(0).Member("title");
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        int beforeWrite = hookCalls;
        Assert.True(address.TrySetValue("First write"));
        Assert.Equal(beforeWrite, hookCalls);

        ui.ExecuteLua("""
            local hook, mask, count = debug.gethook()
            debug.sethook()
            assert(hook == leaf_hook and mask == 'cr' and count == 73)
            model.items[1] = {title = 'Replacement'}
            """);
        Assert.True(hookCalls > beforeWrite);
        Assert.True(address.TryGetValue(out var replacement));
        Assert.Equal("Replacement", replacement);
        Assert.False(address.TrySetValue("Not materialized"));
        ui.ExecuteLua("assert(original.title == 'First write' and model.items[1].title == 'Replacement')");
        Assert.True(address.TrySetValue("Second write"));
        ui.ExecuteLua("assert(original.title == 'First write' and model.items[1].title == 'Second write'); model.items[1].title = nil");
        Assert.False(address.TrySetValue("Cannot fill a nil slot"));
        Assert.False(address.TryGetValue(out _));
        Assert.Equal(depth, state.StackDepth);
        ui.ExecuteLua("rmlui.contexts['native-model-leaf-replace']:CloseDataModel('model')");
        Assert.False(address.TrySetValue("Removed model"));
    }

    [Fact]
    public void ManagedMapLeavesRemainWritableBesideLuaRootsAndRetireWithTheModel()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-map-lua", 100, 50);
        using var model = context.CreateDataModel("shared")
            .BindMap("settings", new Dictionary<string, object?> { ["title"] = "Managed" })
            .BindMapRows("rows", [new Dictionary<string, object?> { ["title"] = "Initial row" }]);
        ui.ExecuteLua("""
            local context = rmlui.contexts['native-map-lua']
            mixed = assert(context:OpenDataModel('shared', {lua_title = 'Lua', group = {key = 'Keep'}}))
            """);

        var title = context.GetWritableDataModelVariable("shared", "settings").Member("title");
        var owning = model.Variable("settings").Member("title");
        var rowTitle = context.GetWritableDataModelVariable("shared", "rows").At(0).Member("title");
        Assert.True(title.TrySetValue("Updated"));
        Assert.True(owning.TryGetValue(out var updated));
        Assert.Equal("Updated", updated);
        Assert.True(rowTitle.TrySetValue("Updated row"));
        Assert.True(model.Variable("rows").At(0).Member("title").TryGetValue(out var updatedRow));
        Assert.Equal("Updated row", updatedRow);
        Assert.False(context.GetWritableDataModelVariable("shared", "group").TrySetValue("overwrite"));
        Assert.Throws<RmlException>(() => model.BindMap("lua_title", new Dictionary<string, object?>()));
        ui.ExecuteLua("assert(mixed.group.key == 'Keep' and mixed.lua_title == 'Lua')");

        ui.ExecuteLua("rmlui.contexts['native-map-lua']:CloseDataModel('shared')");
        Assert.Throws<ObjectDisposedException>(() => owning.TryGetValue(out _));
        Assert.False(title.TryGetValue(out _));
        Assert.False(rowTitle.TryGetValue(out _));
    }

    [Fact]
    public void NamedLuaProxyInspectionReadsExistingLeavesWithoutPopulatingTheCache()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-proxy-read", 220, 100);
        using var managed = context.CreateDataModel("shared").Bind("managed_title", "Managed");
        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-proxy-read']
            metamethod_calls = 0
            local function unexpected()
                metamethod_calls = metamethod_calls + 1
                error('proxy inspection should not invoke a metamethod')
            end
            backing = setmetatable({
                'first', true, ['1'] = 'named key', size = 27,
                detail = {count = 2.5, label = '飛行'}, draft = 'before',
                binary = 'a' .. string.char(0) .. 'b'
            }, {__index = unexpected, __len = unexpected})
            proxy_model = assert(context:OpenDataModel('shared', {settings = backing}))
            """);

        var root = context.GetDataModelVariable("shared", "settings");
        var writable = context.GetWritableDataModelVariable("shared", "settings");
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        Assert.Equal(RmlDataVariableKind.Scalar, root.GetDefinition()?.Kind);
        Assert.Null(root.GetArraySize());
        Assert.Equal(2, root.GetLuaTableRawLength());
        Assert.Equal(2, writable.GetLuaTableRawLength());
        Assert.True(root.At(0).TryGetValue(out var first));
        Assert.Equal("first", first);
        Assert.True(root.At(1).TryGetValue(out var second));
        Assert.True(Assert.IsType<bool>(second));
        Assert.True(root.Member("1").TryGetValue(out var named));
        Assert.Equal("named key", named);
        Assert.True(root.Member("size").TryGetValue(out var size));
        Assert.Equal(27d, Assert.IsType<double>(size));
        Assert.True(root.Member("detail").Member("count").TryGetValue(out var count));
        Assert.Equal(2.5d, Assert.IsType<double>(count));
        Assert.True(managed.Variable("settings").Member("detail").Member("label").TryGetValue(out var label));
        Assert.Equal("飛行", label);
        Assert.True(context.GetDataModelVariable("shared", "managed_title").TryGetValue(out var title));
        Assert.Equal("Managed", title);
        Assert.False(root.At(9).TryGetValue(out _));
        Assert.False(root.Member("missing").TryGetValue(out _));
        Assert.False(root.Member("binary").TryGetValue(out _));
        Assert.Null(root.Member("detail").GetLuaTableRawLength());
        Assert.False(writable.At(0).TrySetValue("replace"));
        Assert.False(managed.Variable("settings").Member("detail").Member("label").TrySetValue("replace"));

        var draft = root.Member("draft");
        Assert.True(draft.TryGetValue(out var before));
        ui.ExecuteLua("backing.draft = 'after'");
        Assert.True(draft.TryGetValue(out var after));
        Assert.Equal("before", before);
        Assert.Equal("after", after);
        ui.ExecuteLua("proxy_model.settings.draft = 'cached'; proxy_model.settings[3] = 'proxy-only'; backing.draft = 'unused'");
        Assert.True(draft.TryGetValue(out var cached));
        Assert.Equal("cached", cached);
        Assert.True(root.At(2).TryGetValue(out var third));
        Assert.Equal("proxy-only", third);
        Assert.Equal(2, root.GetLuaTableRawLength());
        ui.ExecuteLua("proxy_model.settings.draft = nil; assert(proxy_model.settings.detail)");
        Assert.False(draft.TryGetValue(out _));
        Assert.Equal(0, root.Member("detail").GetLuaTableRawLength());
        Assert.Equal(depth, state.StackDepth);
        ui.ExecuteLua("assert(metamethod_calls == 0)");
    }

    [Fact]
    public void CapturedLuaFunctionEvaluatesProxyWhileNamedInspectionRemainsRaw()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-proxy-evaluate", 220, 100);
        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-proxy-evaluate']
            index_calls, length_calls = 0, 0
            backing = setmetatable({'raw'}, {
                __index = function(_, key)
                    index_calls = index_calls + 1
                    if key == 'broken' then error('lookup failed') end
                    return 'computed ' .. key
                end,
                __len = function()
                    length_calls = length_calls + 1
                    return 27
                end
            })
            local model = assert(context:OpenDataModel('Lua', {items = backing}))
            function evaluate_item(key)
                return model.items[key]
            end
            """);

        var root = context.GetDataModelVariable("Lua", "items");
        var item = root.Member("label");
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        using var evaluate = ui.CaptureLuaFunction("evaluate_item");
        Assert.False(item.TryGetValue(out _));
        Assert.Equal(1, root.GetLuaTableRawLength());
        ui.ExecuteLua("assert(index_calls == 0 and length_calls == 0)");

        Assert.Equal("computed label", evaluate.Invoke(["label"], resultCount: 1)[0]);
        Assert.Equal(27L, ui.GetLuaGlobalLength("backing"));
        Assert.True(item.TryGetValue(out var cached));
        Assert.Equal("computed label", cached);
        Assert.Equal(1, root.GetLuaTableRawLength());
        ui.ExecuteLua("assert(index_calls == 1 and length_calls == 1)");

        Assert.False(evaluate.TryInvoke(["broken"], out _, resultCount: 1));
        Assert.Equal(depth, state.StackDepth);
        Assert.Equal("computed label", evaluate.Invoke(["label"], resultCount: 1)[0]);
        ui.ExecuteLua("assert(index_calls == 2 and length_calls == 1)");
    }

    [Fact]
    public void NamedLuaProxyInspectionPreservesDebugHooksAndFollowsTheLiveRoot()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-proxy-hook", 220, 100);
        int hookCalls = 0;
        ui.BindLuaObject("recorder", new object(), new RmlLuaObject<object>()
            .Method("record", (_, _) =>
            {
                hookCalls++;
                return null;
            }));
        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-proxy-hook']
            proxy_model = assert(context:OpenDataModel('Table', {entries = {{value = 'original'}}}))
            saved_proxy_hook = function() recorder:record() end
            debug.sethook(saved_proxy_hook, 'cr', 73)
            """);

        var root = context.GetDataModelVariable("Table", "entries");
        var leaf = root.At(0).Member("value");
        int beforeInspection = hookCalls;
        Assert.Equal(1, root.GetLuaTableRawLength());
        Assert.True(leaf.TryGetValue(out var original));
        Assert.Equal("original", original);
        Assert.Equal(beforeInspection, hookCalls);

        ui.ExecuteLua("""
            local hook, mask, count = debug.gethook()
            debug.sethook()
            assert(hook == saved_proxy_hook and mask == 'cr' and count == 73)
            proxy_model.entries = {{value = 'replacement'}}
            """);
        Assert.True(hookCalls > beforeInspection);
        Assert.True(leaf.TryGetValue(out var replacement));
        Assert.Equal("replacement", replacement);

        ui.ExecuteLua("rmlui.contexts['native-model-proxy-hook']:CloseDataModel('Table')");
        Assert.False(leaf.TryGetValue(out _));
        Assert.Null(root.GetLuaTableRawLength());
        ui.ExecuteLua("assert(rmlui.contexts['native-model-proxy-hook']:OpenDataModel('Table', {entries = {{value = 'new model'}}}))");
        Assert.True(leaf.TryGetValue(out var newModel));
        Assert.Equal("new model", newModel);
        Assert.Equal("original", original);
    }

    [Fact]
    public void MixedModelWritesDispatchByTheResolvedVariableDefinition()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("mixed-model-write", 240, 100);
        var managedTitle = "Managed";
        using var model = context.CreateDataModel("shared")
            .BindFunc("managed_title", () => managedTitle, value => managedTitle = value);
        ui.ExecuteLua("""
            local context = rmlui.contexts['mixed-model-write']
            mixed = assert(context:OpenDataModel('shared', {lua_title = 'Lua', group = {key = 'Keep'}}))
            """);

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model='shared'>
                <p id='managed'>{{managed_title}}</p><p id='lua'>{{lua_title}}</p><p id='group'>{{group.key}}</p>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("Managed", document["managed"].TextContent);
        Assert.Equal("Lua", document["lua"].TextContent);
        Assert.Equal("Keep", document["group"].TextContent);

        var group = context.GetWritableDataModelVariable("shared", "group");
        var luaTitle = context.GetWritableDataModelVariable("shared", "lua_title");
        Assert.False(group.TrySetValue("overwrite"));
        Assert.False(model.Variable("group").TrySetValue("overwrite"));
        Assert.False(luaTitle.TrySetValue(new Vector3(1, 2, 3)));
        Assert.False(model.Variable("lua_title").TrySetValue(null));
        Assert.Throws<EncoderFallbackException>(() => luaTitle.TrySetValue("\uD800"));
        Assert.Throws<EncoderFallbackException>(() => model.Variable("lua_title").TrySetValue("\uD800"));
        Assert.False(model.IsDirty("managed_title"));
        ui.ExecuteLua("assert(mixed.group.key == 'Keep' and mixed.lua_title == 'Lua')");

        Assert.True(luaTitle.TrySetValue("Named"));
        Assert.False(model.IsDirty("managed_title"));
        context.Update();
        Assert.Equal("Named", document["lua"].TextContent);
        Assert.Equal("Managed", document["managed"].TextContent);

        var managed = context.GetWritableDataModelVariable("shared", "managed_title");
        Assert.True(managed.TrySetValue("Managed update"));
        Assert.Equal("Managed update", managedTitle);
        Assert.True(model.IsDirty("managed_title"));
        Assert.True(model.Variable("lua_title").TrySetValue("Direct"));
        context.Update();
        Assert.Equal("Managed update", document["managed"].TextContent);
        Assert.Equal("Direct", document["lua"].TextContent);
        Assert.Equal("Keep", document["group"].TextContent);
        ui.ExecuteLua("assert(mixed.group.key == 'Keep' and mixed.lua_title == 'Direct')");

        Assert.True(model.Variable("managed_title").TrySetValue("\uD800"));
        Assert.Equal("\uFFFD", managedTitle);
    }

    [Fact]
    public void NamedLuaWritePreservesTheUserDebugHookWithoutInvokingIt()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-write-hook", 200, 80);
        var title = context.GetWritableDataModelVariable("Hud", "title");
        int hookCalls = 0;
        ui.BindLuaObject("recorder", new object(), new RmlLuaObject<object>()
            .Method("record", (_, _) =>
            {
                hookCalls++;
                return null;
            }));
        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-write-hook']
            local model = assert(context:OpenDataModel('Hud', {title = 'Before'}))
            hook_armed = true
            saved_write_hook = function(event)
                recorder:record()
                if event == 'return' and hook_armed and model.title == 'Updated' then
                    pcall(function() context:CloseDataModel('Hud') end)
                    error('a debug hook observed the internal named write')
                end
            end
            debug.sethook(saved_write_hook, 'cr', 73)
            """);

        int beforeWrite = hookCalls;
        Assert.True(title.TrySetValue("Updated"));
        Assert.Equal(beforeWrite, hookCalls);

        ui.ExecuteLua("""
            hook_armed = false
            local hook, mask, count = debug.gethook()
            debug.sethook()
            assert(hook == saved_write_hook and mask == 'cr' and count == 73)
            """);
        Assert.True(hookCalls > beforeWrite);
        Assert.True(title.TryGetValue(out var current));
        Assert.Equal("Updated", current);
    }

    [Fact]
    public void NamedWritesReachLuaStorageAndDirtyNativeDataViews()
    {
        using var state = RmlLuaState.Create();
        using var ui = RmlUi.CreateBuilder().WithLua(state).Build();
        using var context = ui.CreateContext("native-model-write", 200, 80);
        using var other = ui.CreateContext("native-model-write-other", 200, 80);
        var title = context.GetWritableDataModelVariable("Hud", "title");
        var count = context.GetWritableDataModelVariable("Hud", "count");
        var active = context.GetWritableDataModelVariable("Hud", "active");
        var readOnlyTitle = context.GetDataModelVariable("Hud", "title");
        Assert.False(title.TrySetValue("missing"));

        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-write']
            local other = rmlui.contexts['native-model-write-other']
            named = assert(context:OpenDataModel('Hud', {title = 'Ready', count = 2, active = true}))
            assert(other:OpenDataModel('Hud', {title = 'Other'}))
            """);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model='Hud'><p id='text'>{{title}} {{count}} {{active ? 'on' : 'off'}}</p></body></rml>
            """).Show();
        context.Update();
        Assert.Equal("Ready 2 on", document["text"].TextContent);

        var interpreter = ui.GetLuaState();
        int stackDepth = interpreter.StackDepth;
        Assert.True(title.TrySetValue("飛行"));
        Assert.True(count.TrySetValue(12));
        Assert.True(active.TrySetValue(false));
        Assert.Equal(stackDepth, interpreter.StackDepth);
        Assert.True(readOnlyTitle.TryGetValue(out var current));
        Assert.Equal("飛行", current);
        Assert.True(title.TryGetValue(out var throughWriteAddress));
        Assert.Equal("飛行", throughWriteAddress);
        Assert.Equal(RmlDataVariableKind.Scalar, title.GetDefinition()?.Kind);
        Assert.Null(title.GetArraySize());
        Assert.True(other.GetDataModelVariable("Hud", "title").TryGetValue(out var otherTitle));
        Assert.Equal("Other", otherTitle);
        ui.ExecuteLua("assert(named.title == '飛行' and named.count == 12 and named.active == false)");
        context.Update();
        Assert.Equal("飛行 12 off", document["text"].TextContent);

        Assert.True(count.TrySetValue(2.5d));
        Assert.True(count.TryGetValue(out var fraction));
        Assert.Equal(2.5d, Assert.IsType<double>(fraction));
        context.Update();
        Assert.Equal("飛行 2.5 off", document["text"].TextContent);
    }

    [Fact]
    public void NamedLuaWritesRejectUnsupportedValuesAndFollowReplacements()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("native-model-write-replacement", 200, 80);
        var title = context.GetWritableDataModelVariable("Hud", "title");
        ui.ExecuteLua("""
            local context = rmlui.contexts['native-model-write-replacement']
            local function unexpected() error('unexpected table lookup') end
            named = assert(context:OpenDataModel('Hud', {
                title = 'Ready', group = setmetatable({key = 'Keep', 'First'}, {__index = unexpected}),
                point = Vector2f.new(1, 2)
            }))
            """);

        var group = context.GetWritableDataModelVariable("Hud", "group");
        var interpreter = ui.GetLuaState();
        int stackDepth = interpreter.StackDepth;
        Assert.False(title.TrySetValue(new Vector3(1, 2, 3)));
        Assert.False(title.TrySetValue(null));
        Assert.False(title.TrySetValue(double.NaN));
        Assert.False(title.TrySetValue(long.MaxValue));
        Assert.False(group.TrySetValue("overwrite"));
        Assert.False(group.Member("key").TrySetValue("overwrite"));
        Assert.False(group.At(0).TrySetValue("overwrite"));
        Assert.False(context.GetWritableDataModelVariable("Hud", "point").TrySetValue("overwrite"));
        Assert.False(context.GetWritableDataModelVariable("hud", "title").TrySetValue("overwrite"));
        Assert.False(context.GetWritableDataModelVariable("Hud", "Title").TrySetValue("overwrite"));
        Assert.Throws<NotSupportedException>(() => title.TrySetValue(new Version(1, 0)));
        Assert.Throws<EncoderFallbackException>(() => title.TrySetValue("\uD800"));
        Assert.Equal(stackDepth, interpreter.StackDepth);
        ui.ExecuteLua("assert(named.title == 'Ready' and named.group.key == 'Keep' and named.group[1] == 'First' and named.point.x == 1)");

        ui.ExecuteLua("rmlui.contexts['native-model-write-replacement']:CloseDataModel('Hud')");
        Assert.False(title.TrySetValue("missing"));
        using (var replacement = context.CreateDataModel("Hud").Bind("title", "Managed"))
        {
            Assert.True(title.TrySetValue("Managed replacement"));
            Assert.Equal("Managed replacement", replacement.GetString("title"));
        }

        ui.ExecuteLua("named = assert(rmlui.contexts['native-model-write-replacement']:OpenDataModel('Hud', {title = 'New Lua model'}))");
        Assert.True(title.TrySetValue("Lua replacement"));
        ui.ExecuteLua("assert(named.title == 'Lua replacement')");
        context.Dispose();
        Assert.Throws<ObjectDisposedException>(() => title.TrySetValue("Disposed"));
    }
}
