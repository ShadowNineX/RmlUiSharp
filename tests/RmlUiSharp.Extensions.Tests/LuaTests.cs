namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class LuaTests
{
    [Fact]
    public void InlineListenerRegistrationCannotReplaceLua()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        Assert.Throws<InvalidOperationException>(() => ui.RegisterEventListenerInstancer(_ => null));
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
}
