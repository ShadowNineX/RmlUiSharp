using System.Numerics;
using System.Text;

namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class LuaNamedVariableTests
{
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
