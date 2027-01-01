namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class LuaFunctionArgumentTests
{
    [Fact]
    public void LuaCanRetainTheOriginalFunctionAndCompiledChunkAfterTheWrappersAreDisposed()
    {
        using var state = RmlLuaState.Create();
        using var ui = RmlUi.CreateBuilder().WithLua(state).Build();
        var interpreter = ui.GetLuaState();
        int depth = interpreter.StackDepth;
        ui.ExecuteLua("""
            local total = 0
            api = { add = function(n) total = total + n; return tostring(total) end }
            function register(callback, other, apply)
                assert(rawequal(callback, other) and not rawequal(callback, api.add))
                saved_callback, saved_apply = callback, apply
                weak_pair = setmetatable({ callback, apply }, { __mode = 'v' })
                return apply(callback, 2)
            end
            """);
        using var register = ui.CaptureLuaFunction("register");
        using (var callback = ui.CaptureLuaFunction("api", ["add"]))
        using (var apply = ui.CompileLua("local fn, n = ...; return fn(n)"))
        {
            ui.ExecuteLua("api.add = function() return 'replacement' end");
            Assert.Equal("2", Assert.Single(register.Invoke([callback, callback, apply], 1)));
            Assert.Equal("5", Assert.Single(callback.Invoke([3], 1)));
            Assert.True(apply.TryInvoke([callback, 4], out var result, 1));
            Assert.Equal("9", Assert.Single(result));
        }

        ui.ExecuteLua("""
            collectgarbage()
            assert(saved_apply(saved_callback, 1) == '10')
            saved_apply, saved_callback = nil, nil
            collectgarbage()
            assert(weak_pair[1] == nil and weak_pair[2] == nil)
            """);
        Assert.Equal(depth, interpreter.StackDepth);
    }

    [Fact]
    public void FunctionArgumentsRequireLiveWrappersFromTheCallingSessionBeforeDispatch()
    {
        RmlLuaFunction staleFunction;
        RmlLuaChunk staleChunk;
        using (var previous = RmlUi.CreateBuilder().WithLua().Build())
        {
            previous.ExecuteLua("function echo(value) return value end");
            staleFunction = previous.CaptureLuaFunction("echo");
            staleChunk = previous.CompileLua("return ...");
        }
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        ui.ExecuteLua("function echo(value) return value end");
        using var active = ui.CaptureLuaFunction("echo");
        using var invoke = ui.CompileLua("called = true; local fn = ...; return fn('ok')");
        var interpreter = ui.GetLuaState();
        int depth = interpreter.StackDepth;
        Assert.Throws<ObjectDisposedException>(() => invoke.Invoke([staleFunction]));
        Assert.Throws<ObjectDisposedException>(() => invoke.TryInvoke([staleChunk], out _));
        staleFunction.Dispose();
        staleChunk.Dispose();
        var disposedFunction = ui.CaptureLuaFunction("echo");
        var disposedChunk = ui.CompileLua("return ...");
        disposedFunction.Dispose();
        disposedChunk.Dispose();
        Assert.Throws<ObjectDisposedException>(() => invoke.TryInvoke([active, "allocated", disposedFunction], out _));
        Assert.Throws<ObjectDisposedException>(() => invoke.Invoke([active, disposedChunk]));
        ui.ExecuteLua("assert(called == nil)");
        Assert.Equal("ok", Assert.Single(invoke.Invoke([active], 1)));
        Assert.Equal(depth, interpreter.StackDepth);
    }

    [Fact]
    public void FunctionArgumentsKeepTheStackBalancedAndOtherValueTransfersUnchanged()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var interpreter = ui.GetLuaState();
        int depth = interpreter.StackDepth;
        ui.ExecuteLua("function echo(value) return value end");
        using var echo = ui.CaptureLuaFunction("echo");
        using var fail = ui.CompileLua("error('callback failed')");
        using var apply = ui.CompileLua("local fn, value = ...; return fn(value)");
        Assert.False(apply.TryInvoke([fail, "ignored"], out var failed, 1));
        Assert.Null(failed);
        Assert.False(echo.TryInvoke([apply], out var unsupported, 1));
        Assert.Null(unsupported);
        Assert.Throws<ArgumentException>(() => ui.SetLuaGlobalVariant("invalid_global", echo));
        ui.BindLuaObject("host", new object(), new RmlLuaObject<object>().Method("get", (_, _) => apply));
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("pcall(function() return host:get() end)"));
        Assert.Equal(depth, interpreter.StackDepth);
        using var many = ui.CompileLua("""
            local callbacks = {...}
            assert(#callbacks == 80)
            for i = 1, #callbacks do assert(rawequal(callbacks[i], echo)) end
            return callbacks[80]('still live')
            """);
        Assert.Equal("still live", Assert.Single(many.Invoke(Enumerable.Repeat<object?>(echo, 80).ToArray(), 1)));
        Assert.Equal(depth, interpreter.StackDepth);
    }
}
