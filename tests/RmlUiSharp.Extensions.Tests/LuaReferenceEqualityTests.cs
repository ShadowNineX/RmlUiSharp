using System.Runtime.CompilerServices;

namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class LuaReferenceEqualityTests
{
    [Fact]
    public void EqualManagedViewsKeepDistinctSchemasMethodReceiversAndTableKeys()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var state = ui.GetLuaState();
        int depth = state.StackDepth;
        var original = new Player("Miles");
        var copy = new Player("Miles");
        var edit = new RmlLuaObject<Player>().UseReferenceEquality()
            .Method("rename", (player, args) => player.Name = (string)args[0]!);
        var read = new RmlLuaObject<object>().UseReferenceEquality()
            .Property("name", value => ((Player)value).Name);
        ui.BindLuaObject("editor", original, edit)
            .BindLuaObject("reader", original, read)
            .BindLuaObject("copy", copy, read);

        ui.ExecuteLua("""
            assert(editor == reader and reader == editor)
            assert(not rawequal(editor, reader))
            assert(reader ~= copy and copy ~= reader and editor ~= copy)
            assert(debug.getmetatable(editor).__eq == debug.getmetatable(reader).__eq)
            local keys = { [editor] = 'edit', [reader] = 'read' }
            assert(keys[editor] == 'edit' and keys[reader] == 'read')
            assert(editor.name == nil and reader.rename == nil)
            saved_editor, saved_method = editor, editor.rename
            assert(not pcall(saved_method, reader, 'wrong receiver'))
            assert(reader.name == 'Miles')
            assert(saved_method(saved_editor, 'Pilot') == 'Pilot')
            assert(reader.name == 'Pilot' and copy.name == 'Miles')
            """);
        ui.BindLuaObject("editor", copy, edit);
        ui.ExecuteLua("""
            assert(editor == copy and editor ~= saved_editor and saved_editor == reader)
            assert(rawequal(reader, reader) and not pcall(saved_method, editor, 'wrong receiver'))
            assert(saved_method(saved_editor, 'Ace') == 'Ace' and reader.name == 'Ace')
            """);
        Assert.Equal("Ace", original.Name);
        Assert.Equal("Miles", copy.Name);
        Assert.Equal(0, original.ValueComparisons);
        Assert.Equal(0, copy.ValueComparisons);
        Assert.Equal(depth, state.StackDepth);
    }

    [Fact]
    public void BothBindingsMustOptInAndRemainLiveForReferenceEquality()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var player = new Player("Pilot");
        var schema = new RmlLuaObject<Player>().Property("name", value => value.Name);
        ui.BindLuaObject("plain", player, schema).BindLuaObject("another", player, schema);
        Assert.Same(schema, schema.UseReferenceEquality());
        ui.BindLuaObject("left", player, schema).BindLuaObject("right", player, schema);
        ui.ExecuteLua("""
            local alias = plain
            assert(alias == plain and rawequal(alias, plain))
            assert(plain ~= another and plain ~= left and left ~= plain)
            assert(debug.getmetatable(plain).__eq == nil)
            local meta = debug.getmetatable(left)
            assert(left == right and meta.__eq(left, right))
            assert(not meta.__eq(plain, right) and not meta.__eq(right, plain))
            assert(not meta.__eq(left, Vector2f.new(1, 2)) and not meta.__eq({}, right))
            -- A metatable change alone cannot opt a previously registered object in.
            local original = debug.getmetatable(plain)
            debug.setmetatable(plain, meta)
            assert(plain ~= right and right ~= plain)
            debug.setmetatable(plain, original)
            meta.__gc(left)
            assert(left ~= right and right ~= left)
            assert(not pcall(function() return left.name end))
            assert(right.name == 'Pilot' and plain.name == 'Pilot')
            """);
        Assert.Equal(0, player.ValueComparisons);
    }

    [Fact]
    public void EqualBindingsReleaseIndependentlyAndDoNotRootTheObjectAfterSessionShutdown()
    {
        using var state = RmlLuaState.Create();
        using var ui = RmlUi.CreateBuilder().WithLua(state).Build();
        var collected = BindPair(ui);
        ui.ExecuteLua("""
            assert(first == second)
            local weak = setmetatable({ first }, { __mode = 'v' })
            first = nil
            collectgarbage()
            collectgarbage()
            assert(weak[1] == nil and second:read() == 'Pilot')
            saved = second.read
            second = nil
            collectgarbage()
            """);
        Assert.False(WasCollected(collected));
        ui.ExecuteLua("saved = nil; collectgarbage(); collectgarbage()");
        Assert.True(WasCollected(collected));

        var retained = BindPair(ui);
        ui.ExecuteLua("assert(first == second)");
        ui.Dispose();
        Assert.False(state.IsClosed);
        Assert.True(WasCollected(retained));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<Player> BindPair(RmlUi ui)
    {
        var player = new Player("Pilot");
        var schema = new RmlLuaObject<Player>().UseReferenceEquality().Method("read", static (value, _) => value.Name);
        ui.BindLuaObject("first", player, schema).BindLuaObject("second", player, schema);
        return new(player);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool WasCollected(WeakReference<Player> reference)
    {
        GC.Collect();
        return !reference.TryGetTarget(out _);
    }

    private sealed class Player(string name)
    {
        public string Name { get; set; } = name;
        public int ValueComparisons { get; private set; }

        public override bool Equals(object? obj)
        {
            ValueComparisons++;
            return obj is Player player && player.Name == Name;
        }

        public override int GetHashCode()
        {
            ValueComparisons++;
            return StringComparer.Ordinal.GetHashCode(Name);
        }
    }
}
