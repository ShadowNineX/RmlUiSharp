using System.Numerics;
using System.Text;

namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed partial class LuaAttributeTests
{
    [RmlLuaObject]
    private sealed partial class Menu
    {
        [RmlLuaProperty] public string PageTitle { get; set; } = "Start";
        [RmlLuaProperty("label", Writable = true)] public string? Caption { get; set; }
        [RmlLuaProperty(Writable = true)] public int? Selection { get; set; }
        [RmlLuaProperty(Writable = true)] public Vector2 Offset { get; set; }
        public int Calls { get; private set; }

        [RmlLuaMethod("open")]
        public string OpenPage(string page, int selection, bool active)
        {
            Calls++;
            Selection = selection;
            return active ? page : PageTitle;
        }

        public void OpenPage(string page, double selection, bool active) => throw new InvalidOperationException();

        [RmlLuaMethod]
        public void ClearSelection() => Selection = null;

        [RmlLuaMethod]
        public long EchoId(long id) => id;

        [RmlLuaMethod]
        public double Scale(double amount) => amount * 2;

        [RmlLuaMethod]
        public (int X, int Y) Move((int X, int Y) point, RmlColor color, RmlColorF tint)
            => (point.X + color.Red, point.Y + (int)tint.Blue);
    }

    [RmlLuaObject]
    private sealed partial class Settings
    {
        [RmlLuaMethod]
        public RmlLuaResults TryRead(string key) => key == "theme"
            ? RmlLuaResults.From([true, "dark"])
            : RmlLuaResults.From([false, null]);

        [RmlLuaMethod]
        public void Clear() { }
    }

    private class BaseControl
    {
        [RmlLuaProperty(Writable = true)] public string Name { get; set; } = "Base";
        [RmlLuaMethod] public virtual string Describe() => "base " + Name;
        public string Hidden => "hidden";
    }

    [RmlLuaObject(IncludeInheritedMembers = true)]
    private sealed partial class InheritedControl : BaseControl
    {
        public new int Name => 12;
        public override string Describe() => "derived " + base.Name;
        [RmlLuaProperty] public bool Available => true;
    }

    [RmlLuaObject]
    private sealed partial class DeclaredControl : BaseControl
    {
        [RmlLuaProperty] public bool Available => true;
    }

    [Fact]
    public void InheritedAnnotatedMembersRequireOptInAndKeepVirtualDispatch()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var inherited = new InheritedControl();
        ui.BindLuaObject("inherited", inherited)
            .BindLuaObject("declared", new DeclaredControl());
        ui.ExecuteLua("""
            assert(inherited.name == 'Base' and inherited.available)
            inherited.name = 'Edited'
            assert(inherited:describe() == 'derived Edited' and inherited.hidden == nil)
            assert(declared.name == nil and declared.describe == nil and declared.available)
            """);

        Assert.Equal("Edited", ((BaseControl)inherited).Name);
        Assert.Equal(12, inherited.Name);
    }

    [Fact]
    public void AnnotatedMethodReturnsItsExplicitResultsAndVoidStillReturnsNil()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        ui.BindLuaObject("settings", new Settings());
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        ui.ExecuteLua("""
            local found, theme = settings:try_read('theme')
            assert(found == true and theme == 'dark')
            local absent, value = settings:try_read('missing')
            assert(absent == false and value == nil and select('#', settings:try_read('missing')) == 2)
            assert(settings:clear() == nil and select('#', settings:clear()) == 1)
            """);
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("settings:try_read(123)"));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void FluentMethodsReturnZeroOneAndManyResultsIncludingInteriorNil()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var menu = new Menu();
        var numbers = Enumerable.Range(1, 32).Select(value => (object?)value).ToArray();
        var all = RmlLuaResults.From(numbers);
        numbers[31] = 100;
        var schema = new RmlLuaObject<Menu>().UseReferenceEquality()
            .Method("ordinary", (_, _) => null)
            .MethodWithResults("empty", (_, _) => RmlLuaResults.Empty)
            .MethodWithResults("one_nil", (_, _) => RmlLuaResults.From([null]))
            .MethodWithResults("all", (_, _) => all)
            .MethodWithResults("mixed", (_, _) => RmlLuaResults.From(["a\0b", null, new Vector2(1.5f, 3), new RmlColorF(0, 0, 1, 1)]));
        ui.BindLuaObject("menu", menu, schema).BindLuaObject("alias", menu, schema);
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        ui.ExecuteLua("""
            assert(menu == alias and not rawequal(menu, alias))
            assert(select('#', menu:ordinary()) == 1 and menu:ordinary() == nil)
            assert(select('#', menu:empty()) == 0)
            assert(select('#', menu:one_nil()) == 1 and menu:one_nil() == nil)
            assert(select('#', menu:all()) == 32 and select(32, menu:all()) == 32)
            assert(select('#', menu:mixed()) == 4)
            local text, missing, point, tint = menu:mixed()
            assert(#text == 3 and string.byte(text, 2) == 0 and missing == nil)
            assert(point.x == 1.5 and point.y == 3 and tint.blue == 1)
            """);
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlLuaResults.From(new object?[33]));
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void MultipleResultFailuresLeaveTheStackReadyForAnotherCall()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var expected = new InvalidOperationException("result callback failed");
        var schema = new RmlLuaObject<Menu>()
            .MethodWithResults("fail", (_, _) => throw expected)
            .MethodWithResults("unsupported", (_, _) => RmlLuaResults.From(["a\0b", new Vector2(1, 2), new object()]))
            .MethodWithResults("imprecise", (_, _) => RmlLuaResults.From(["first", long.MaxValue]))
            .MethodWithResults("retry", (_, _) => RmlLuaResults.From([true, null, 17]));
        ui.BindLuaObject("menu", new Menu(), schema);
        var state = ui.GetLuaState();
        int depth = state.StackDepth;

        Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => ui.ExecuteLua("menu:fail()")));
        Assert.Equal(depth, state.StackDepth);
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("menu:unsupported()"));
        Assert.Equal(depth, state.StackDepth);
#if LUA51 || LUA52 || LUAJIT
        ui.ExecuteLua("assert(not pcall(function() menu:imprecise() end))");
        Assert.Equal(depth, state.StackDepth);
#endif
        ui.ExecuteLua("""
            local success, missing, count = menu:retry()
            assert(success and missing == nil and count == 17)
            """);
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void DocumentScriptsSeeOnlyAnnotatedMembersAndUseTheBoundReceiver()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var menu = new Menu();
        Assert.Same(ui, ui.BindLuaObject("menu", menu));
        using var context = ui.CreateContext("lua-attributes", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml>
              <head><script>
                assert(menu.calls == nil and menu.open_page == nil and menu.caption == nil)
                menu.label = menu.page_title
              </script></head>
              <body><button id="open" onclick="document.title = menu:open(menu.label, 12, true)"/></body>
            </rml>
            """).Show();
        Assert.Equal("Start", menu.Caption);
        menu.Caption = "Settings";
        document["open"].Click();
        Assert.Equal("Settings", document.Title);
        Assert.Equal(12, menu.Selection);
        Assert.Equal(1, menu.Calls);
        Assert.Throws<InvalidOperationException>(() => ui.ExecuteLua("menu.page_title = 'changed'"));
        Assert.Equal("Start", menu.PageTitle);
        ui.ExecuteLua("menu.label = nil; assert(menu:clear_selection() == nil and menu.selection == nil)");
        Assert.Null(menu.Caption);
        Assert.Null(menu.Selection);
    }

    [Fact]
    public void InvalidUtf16NamesCannotResolveAReplacementCharacterGlobal()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        const string invalid = "\uD800";
        const string exact = "\uFFFD";
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        var schema = new RmlLuaObject<Menu>();

        ui.SetLuaGlobalVariant(exact, "a\0b");
        Assert.Throws<EncoderFallbackException>(() => schema.Property(invalid, menu => menu.PageTitle));
        Assert.Throws<EncoderFallbackException>(() => schema.Method(invalid, (menu, _) => menu.PageTitle));
        Assert.Throws<EncoderFallbackException>(() => ui.BindLuaObject(invalid, new Menu(), schema));
        Assert.Throws<EncoderFallbackException>(() => ui.SetLuaGlobalVariant(invalid, "changed"));
        Assert.Throws<EncoderFallbackException>(() => ui.GetLuaGlobalVariant(invalid));
        Assert.Throws<EncoderFallbackException>(() => ui.GetLuaGlobalScalar(invalid));
        Assert.Throws<EncoderFallbackException>(() => ui.GetLuaGlobalLength(invalid));
        Assert.Equal("a\0b", ui.GetLuaGlobalScalar(exact));
        Assert.Equal(3, ui.GetLuaGlobalLength(exact));

        ui.SetLuaGlobalIndex(exact, 41);
        Assert.Throws<EncoderFallbackException>(() => ui.SetLuaGlobalIndex(invalid, 17));
        Assert.Throws<EncoderFallbackException>(() => ui.GetLuaGlobalIndex(invalid));
        Assert.Equal(41, ui.GetLuaGlobalIndex(exact));
        ui.BindLuaObject(exact, new Menu(), schema.Property("title", menu => menu.PageTitle));
        ui.ExecuteLua("assert(_G[string.char(239, 191, 189)].title == 'Start')");
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void MalformedLuaMemberKeysUseMemberMissBehaviorWithoutResolvingReplacementCharacter()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var menu = new Menu { Caption = "start" };
        var schema = new RmlLuaObject<Menu>()
            .Property("\uFFFD", value => value.Caption, (value, input) => value.Caption = Assert.IsType<string>(input));
        ui.BindLuaObject("menu", menu, schema);
        var state = ui.GetLuaState();
        int depth = state.StackDepth;

        ui.ExecuteLua("""
            local invalid = string.char(255)
            local exact = string.char(239, 191, 189)
            assert(menu[invalid] == nil)
            assert(menu[exact] == 'start')
            assert(not pcall(function() menu[invalid] = 'changed' end))
            assert(menu[exact] == 'start')
            menu[exact] = 'exact'
            """);
        Assert.Equal("exact", menu.Caption);
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void InvalidInputsFailBeforeInvokingTheSetterOrMethodAndPreserveTheStack()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var menu = new Menu { Selection = 5 };
        ui.BindLuaObject("menu", menu);
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("menu:open('a', 1)"));
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("menu:open('a', 1, true, nil)"));
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("menu:open(nil, 1, true)"));
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("menu:open('a', '1', true)"));
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("menu:open('a', 1, 0)"));
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("menu.selection = 0.25"));
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("menu.selection = 2147483648"));
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("menu.selection = 0/0"));
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("menu:echo_id(9007199254740994.0)"));
        Assert.Equal(0, menu.Calls);
        Assert.Equal(5, menu.Selection);
        ui.ExecuteLua("""
            menu.selection = -2147483648
            assert(menu.selection == -2147483648 and menu:echo_id(9007199254740992) == 9007199254740992)
            assert(menu:scale(2) == 4 and menu:scale(1.25) == 2.5)
            """);
#if !LUA51 && !LUA52 && !LUAJIT
        ui.ExecuteLua("assert(menu:echo_id(9223372036854775807) == 9223372036854775807)");
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("menu:scale(9007199254740993)"));
#endif
        Assert.Equal(int.MinValue, menu.Selection);
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void AnnotatedVectorAndColorInputsUseOwnedLuaCopies()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var menu = new Menu();
        ui.BindLuaObject("menu", menu).ExecuteLua("""
            local offset = Vector2f.new(1.5, 2)
            menu.offset = offset
            offset.x = 0
            local copy = menu.offset
            copy.y = 0
            local moved = menu:move(Vector2i.new(16777217, 3), Colourb.new(4, 3, 2, 1), Colourf.new(0, 0, 1, 1))
            assert(moved.x == 16777221 and moved.y == 4)
            """);
        Assert.Throws<ArgumentException>(() => ui.ExecuteLua("menu.offset = Vector2i.new(1, 2)"));
        Assert.Equal(new Vector2(1.5f, 2), menu.Offset);
    }
}
