using System.Numerics;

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
