using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]

namespace RmlUiSharp;

/// <summary>A host-owned Lua interpreter created by the selected RmlUiSharp Lua package.</summary>
/// <remarks>Attach to one RmlUi session. Dispose on the creating thread after disposing the UI. The standard libraries are available.</remarks>
public sealed class RmlLuaState : SafeHandle
{
    private bool _disposed;

    private RmlLuaState(nint state) : base(nint.Zero, ownsHandle: true) => SetHandle(state);

    /// <summary>Gets whether the native Lua state pointer is null.</summary>
    public override bool IsInvalid => handle == nint.Zero;

    /// <summary>Creates a Lua state using the library shipped in this package.</summary>
    public static RmlLuaState Create()
    {
        var state = LuaExtensions.CreateState();
        if (state == 0) throw new RmlException("Could not create the Lua interpreter.");
        return new(state);
    }

    // A session lease can keep the native handle open after the host calls Dispose.
    internal void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) || IsClosed, this);

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        Volatile.Write(ref _disposed, true);
        base.Dispose(disposing);
    }

    /// <inheritdoc />
    protected override bool ReleaseHandle()
    {
        LuaExtensions.CloseState(handle);
        return true;
    }
}

/// <summary>Provides read-only access to the Lua interpreter installed in an RmlUi session.</summary>
/// <remarks>Use the view on the session's creating thread. Its lifetime ends when the session is disposed.</remarks>
public sealed class RmlLuaStateView
{
    private readonly RmlUi _ui;

    internal RmlLuaStateView(RmlUi ui) => _ui = ui;

    /// <summary>Gets the current number of values on the session interpreter's main stack.</summary>
    /// <exception cref="ObjectDisposedException">The session is disposed.</exception>
    /// <exception cref="InvalidOperationException">The caller is on another thread or inside a native callback.</exception>
    public int StackDepth => LuaExtensions.ReadStackDepth(_ui);

    /// <summary>Checks whether the session uses the supplied host-owned interpreter.</summary>
    /// <param name="state">A live state created by the selected RmlUiSharp Lua package.</param>
    /// <returns>True when the two states identify the same native interpreter.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">The session or supplied state is disposed.</exception>
    /// <exception cref="InvalidOperationException">The caller is on another thread or inside a native callback.</exception>
    public bool IsState(RmlLuaState state) => LuaExtensions.MatchesState(_ui, state);
}

/// <summary>A compiled trusted Lua chunk owned by one RmlUi session.</summary>
/// <remarks>Use and dispose the chunk on the session thread. The session releases any chunks still registered at shutdown.</remarks>
public sealed class RmlLuaChunk : IDisposable
{
    private readonly RmlUi _ui;
    private readonly string _name;
    private int _reference;

    internal RmlLuaChunk(RmlUi ui, string name, int reference) => (_ui, _name, _reference) = (ui, name, reference);

    /// <summary>Runs this compiled chunk with an isolated Lua stack frame.</summary>
    /// <param name="arguments">Nil, Boolean, UTF-8 string, <see cref="int"/>, <see cref="long"/>, or <see cref="double"/> values.</param>
    /// <param name="resultCount">The number of results to return, from zero to 250. Lua pads missing results with nil and discards extra results.</param>
    /// <returns>Owned nil, Boolean, string or number values. Lua 5.3 and later return integral values as <see cref="long"/> when tagged as integers.</returns>
    /// <exception cref="RmlException">Lua failed to execute the chunk or could not represent a value.</exception>
    public object?[] Invoke(ReadOnlySpan<object?> arguments, int resultCount = 0)
    {
        ObjectDisposedException.ThrowIf(_reference == 0 || _ui.IsDisposed, this);
        return LuaExtensions.InvokeChunk(_ui, _reference, _name, arguments, resultCount);
    }

    /// <summary>Releases the compiled Lua chunk.</summary>
    public void Dispose()
    {
        if (_reference == 0) return;
        if (!_ui.IsDisposed) LuaExtensions.ReleaseChunk(_ui, _reference);
        _reference = 0;
    }
}

/// <summary>Enables the upstream RmlUi Lua plugin and its interpreter for trusted scripts.</summary>
public static partial class LuaExtensions
{
    private const int StateAlreadyAttached = 2;

#if LUA51
    internal const string Library = "rmlui_lua51";
#elif LUA52
    internal const string Library = "rmlui_lua52";
#elif LUA53
    internal const string Library = "rmlui_lua53";
#elif LUA55
    internal const string Library = "rmlui_lua55";
#elif LUAJIT
    internal const string Library = "rmlui_luajit";
#else
    internal const string Library = "rmlui_lua";
#endif

    [LibraryImport(Library, EntryPoint = "rmlui_initialize_lua")]
    private static partial int InitializeLua();
    [LibraryImport(Library, EntryPoint = "rmlui_initialize_lua_state")]
    private static partial int InitializeState(nint state);
    [LibraryImport(Library, EntryPoint = "rmlui_lua_create_state")]
    internal static partial nint CreateState();
    [LibraryImport(Library, EntryPoint = "rmlui_lua_close_state")]
    internal static partial void CloseState(nint state);
    [LibraryImport(Library, EntryPoint = "rmlui_lua_version")]
    private static partial nint Version();
    [LibraryImport(Library, EntryPoint = "rmlui_lua_do_string", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int DoString(string code, string name);
    [LibraryImport(Library, EntryPoint = "rmlui_lua_load_file", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int LoadFile(string path);
    [LibraryImport(Library, EntryPoint = "rmlui_lua_stack_depth")]
    private static partial int StackDepth();
    [LibraryImport(Library, EntryPoint = "rmlui_lua_matches_state")]
    private static partial int IsSameState(RmlLuaState state);
    /// <summary>Gets the interpreter version compiled into the selected native plugin.</summary>
    public static string LuaVersion => Marshal.PtrToStringUTF8(Version())!;

    extension(RmlUiBuilder builder)
    {
        /// <summary>Enables a session-owned Lua interpreter for trusted documents.</summary>
        /// <remarks>Lua has access to its standard libraries, including file and operating system APIs.</remarks>
        public RmlUiBuilder WithLua() => builder.Register("Lua", InitializeLua);

        /// <summary>Enables Lua using a state owned by the host. The state remains alive until the UI shuts down.</summary>
        /// <param name="state">A state created by this package's <see cref="RmlLuaState.Create"/>.</param>
        /// <exception cref="InvalidOperationException">Building the session fails if this state has already attached to an RmlUi session.</exception>
        public RmlUiBuilder WithLua(RmlLuaState state)
        {
            ArgumentNullException.ThrowIfNull(state);
            return builder.Register("Lua", () =>
            {
                state.ThrowIfDisposed();
                var status = InitializeState(RmlUi.Current.RetainPluginHandle(state));
                if (status == StateAlreadyAttached)
                    throw new InvalidOperationException("This Lua state has already attached to an RmlUi session. Create a new RmlLuaState for each session.");
                return status;
            });
        }
    }

    extension(RmlUi ui)
    {
        /// <summary>Gets whether Lua was initialized for this session.</summary>
        public bool IsLuaEnabled => ui.HasPlugin("Lua");

        /// <summary>Gets a read-only view of the session's Lua interpreter.</summary>
        /// <returns>A view tied to this session.</returns>
        /// <exception cref="InvalidOperationException">Lua is disabled, or the caller is on another thread or inside a native callback.</exception>
        /// <exception cref="ObjectDisposedException">The session is disposed.</exception>
        public RmlLuaStateView GetLuaState()
        {
            ReadStackDepth(ui);
            return new(ui);
        }

        /// <summary>Compiles trusted Lua source without executing it or modifying the caller's Lua stack.</summary>
        /// <param name="code">Lua source text.</param>
        /// <param name="name">Chunk name used in Lua diagnostics.</param>
        /// <returns>A reusable chunk tied to this session.</returns>
        public RmlLuaChunk CompileLua(string code, string name = "managed")
        {
            EnsureLua(ui);
            int reference = LuaChunkInterop.CompileChunk(RmlUi.Text(code), RmlUi.Name(name));
            try
            {
                if (ui.Check(reference) == 0)
                    throw new RmlException($"Lua could not compile '{name}'. See the RmlUi log for details.");
                return new(ui, name, reference);
            }
            catch
            {
                if (reference > 0) LuaChunkInterop.FreeChunk(reference);
                throw;
            }
        }

        /// <summary>Writes a scalar RmlUi variant to a named global in this session's Lua interpreter.</summary>
        /// <param name="name">The exact global name.</param>
        /// <param name="value">Nil, Boolean, UTF-8 string, <see cref="int"/>, <see cref="long"/>, or <see cref="double"/>.</param>
        /// <returns>This session.</returns>
        /// <exception cref="ArgumentException">The name or managed value type is unsupported.</exception>
        /// <exception cref="RmlException">The interpreter could not represent the value or complete the write.</exception>
        public RmlUi SetLuaGlobalVariant(string name, object? value)
        {
            EnsureLua(ui);
            CheckGlobal(ui, LuaChunkInterop.WriteGlobalVariant(RmlUi.Name(name), value), name);
            return ui;
        }

        /// <summary>Reads a named Lua global using RmlUi's variant conversion rules.</summary>
        /// <param name="name">The exact global name.</param>
        /// <returns>A Boolean, double, string or null. Nil, an absent global, and non-scalar Lua values return null.</returns>
        /// <remarks>String snapshots end at the first NUL byte, as in RmlUi's native variant reader.</remarks>
        /// <exception cref="RmlException">The interpreter could not copy the value, or the global holds a native pointer.</exception>
        public object? GetLuaGlobalVariant(string name)
        {
            EnsureLua(ui);
            CheckGlobal(ui, LuaChunkInterop.ReadGlobal(RmlUi.Name(name), false, out var value), name);
            return value;
        }

        /// <summary>Writes a zero-based index as a one-based Lua integer in a named global.</summary>
        /// <param name="name">The exact global name.</param>
        /// <param name="index">A zero-based index. Minus one is written as zero.</param>
        /// <returns>This session.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is less than minus one or cannot be incremented.</exception>
        public RmlUi SetLuaGlobalIndex(string name, int index)
        {
            EnsureLua(ui);
            ArgumentOutOfRangeException.ThrowIfLessThan(index, -1);
            ArgumentOutOfRangeException.ThrowIfEqual(index, int.MaxValue);
            CheckGlobal(ui, LuaChunkInterop.WriteGlobalIndex(RmlUi.Name(name), index), name);
            return ui;
        }

        /// <summary>Reads a one-based integer Lua global as a zero-based index.</summary>
        /// <param name="name">The exact global name.</param>
        /// <returns>The zero-based index, or minus one for a Lua value of zero.</returns>
        /// <exception cref="RmlException">The global does not hold a whole number between zero and <see cref="int.MaxValue"/>.</exception>
        public int GetLuaGlobalIndex(string name)
        {
            EnsureLua(ui);
            CheckGlobal(ui, LuaChunkInterop.ReadGlobal(RmlUi.Name(name), true, out var value), name);
            return (int)value!;
        }

        /// <summary>Runs a trusted Lua chunk in this session's interpreter.</summary>
        /// <param name="code">Lua source code.</param>
        /// <param name="name">Chunk name to include in Lua diagnostics.</param>
        /// <exception cref="RmlException">Lua failed to compile or run the chunk.</exception>
        public RmlUi ExecuteLua(string code, string name = "managed")
        {
            EnsureLua(ui);
            return Complete(ui, DoString(RmlUi.Text(code), RmlUi.Name(name)), name);
        }

        /// <summary>Runs a trusted Lua file through the active RmlUi file interface.</summary>
        /// <exception cref="RmlException">Lua failed to open, compile or run the file.</exception>
        public RmlUi ExecuteLuaFile(string path)
        {
            EnsureLua(ui);
            return Complete(ui, LoadFile(RmlUi.Name(path)), path);
        }
    }

    private static void EnsureLua(RmlUi ui)
    {
        if (!ui.IsLuaEnabled)
            throw new InvalidOperationException("Enable Lua on the builder with WithLua() before running scripts.");
    }

    internal static int ReadStackDepth(RmlUi ui)
    {
        EnsureLua(ui);
        return RequireInterpreter(StackDepth());
    }

    internal static bool MatchesState(RmlUi ui, RmlLuaState state)
    {
        EnsureLua(ui);
        ArgumentNullException.ThrowIfNull(state);
        state.ThrowIfDisposed();
        // The generated P/Invoke holds the SafeHandle alive through the identity comparison.
        return RequireInterpreter(IsSameState(state)) != 0;
    }

    private static int RequireInterpreter(int result) =>
        result >= 0 ? result : throw new RmlException("RmlUi has no active Lua interpreter.");

    private static void CheckGlobal(RmlUi ui, int status, string name)
    {
        if (ui.Check(status) == 0)
            throw new RmlException($"Lua could not convert global '{name}'. Check the value type and the interpreter's numeric range.");
    }

    internal static object?[] InvokeChunk(RmlUi ui, int reference, string name, ReadOnlySpan<object?> arguments, int resultCount)
    {
        EnsureLua(ui);
        Complete(ui, LuaChunkInterop.InvokeChunk(reference, arguments, resultCount, out var values), name);
        return values;
    }

    internal static void ReleaseChunk(RmlUi ui, int reference)
    {
        EnsureLua(ui);
        if (ui.Check(LuaChunkInterop.FreeChunk(reference)) == 0) throw new RmlException("Lua could not release the compiled chunk.");
    }

    private static RmlUi Complete(RmlUi ui, int status, string name)
    {
        if (ui.Check(status) == 0)
            throw new RmlException($"Lua could not execute '{name}'. See the RmlUi log for details.");
        ui.DispatchEvents();
        return ui;
    }
}

// Native Lua owns the result pointers only until the callback returns. Keep the pinned input
// and immediate result copies in this adapter so no pointer or borrowed value reaches the public API.
internal static unsafe partial class LuaChunkInterop // sonda-ignore: cs/unsafe-code
{
    private const int MaxResultCount = 250;

    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_compile_chunk", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int CompileChunk(string code, string name);
    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_call_chunk")]
    private static partial int CallChunk(int reference, LuaWireValue* values, int count, int results, nint destination,
        delegate* unmanaged[Cdecl]<nint, int, LuaWireValue*, int> write);
    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_release_chunk")]
    internal static partial int FreeChunk(int reference);
    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_set_global", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int SetGlobal(string name, in LuaWireValue value);
    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_get_global", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int GetGlobal(string name, byte readIndex, nint destination,
        delegate* unmanaged[Cdecl]<nint, int, LuaWireValue*, int> write);

    private enum LuaValueKind { Nil, Boolean, Integer, Number, String, Index }

    [StructLayout(LayoutKind.Sequential)]
    private struct LuaWireValue
    {
        public nint Text;
        public nuint Length;
        public long Integer;
        public double Number;
        public LuaValueKind Kind;
    }

    internal static int WriteGlobalVariant(string name, object? value)
    {
        var wire = MakeArgument(value);
        try { return SetGlobal(name, in wire); }
        finally { if (wire.Text != 0) Marshal.FreeCoTaskMem(wire.Text); }
    }

    internal static int WriteGlobalIndex(string name, int value)
    {
        var wire = new LuaWireValue { Kind = LuaValueKind.Index, Integer = value };
        return SetGlobal(name, in wire);
    }

    internal static int ReadGlobal(string name, bool readIndex, out object? value)
    {
        var result = new object?[1];
        using var destination = new GCHandle<object?[]>(result);
        int status = GetGlobal(name, readIndex ? (byte)1 : (byte)0, GCHandle<object?[]>.ToIntPtr(destination), &WriteResult);
        value = result[0];
        return status;
    }

    internal static int InvokeChunk(int reference, ReadOnlySpan<object?> arguments, int resultCount, out object?[] values)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(resultCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(resultCount, MaxResultCount);
        var wire = new LuaWireValue[arguments.Length];
        values = new object?[resultCount];
        using var destination = new GCHandle<object?[]>(values);
        try
        {
            for (int i = 0; i < arguments.Length; i++) wire[i] = MakeArgument(arguments[i]);
            int status;
            fixed (LuaWireValue* input = wire)
                status = CallChunk(reference, input, wire.Length, resultCount, GCHandle<object?[]>.ToIntPtr(destination), &WriteResult);
            return status;
        }
        finally
        {
            foreach (var value in wire) if (value.Text != 0) Marshal.FreeCoTaskMem(value.Text);
        }
    }

    private static LuaWireValue MakeArgument(object? value)
    {
        if (value is string text)
        {
            nuint length = (nuint)Encoding.UTF8.GetByteCount(text);
            return new() { Kind = LuaValueKind.String, Text = Marshal.StringToCoTaskMemUTF8(text), Length = length };
        }
        return value switch
        {
            null => default,
            bool flag => new() { Kind = LuaValueKind.Boolean, Integer = flag ? 1 : 0 },
            int integer => new() { Kind = LuaValueKind.Integer, Integer = integer },
            long integer => new() { Kind = LuaValueKind.Integer, Integer = integer },
            double number => new() { Kind = LuaValueKind.Number, Number = number },
            _ => throw new ArgumentException($"Unsupported Lua argument type {value.GetType()}.", nameof(value))
        };
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteResult(nint destination, int index, LuaWireValue* wire)
    {
        var ui = RmlUi.Current;
        using var scope = ui.EnterCallback();
        try
        {
            var results = GCHandle<object?[]>.FromIntPtr(destination).Target!;
            results[index] = wire->Kind switch
            {
                LuaValueKind.Nil => null,
                LuaValueKind.Boolean => wire->Integer != 0,
                LuaValueKind.Integer => wire->Integer,
                LuaValueKind.Index => checked((int)wire->Integer),
                LuaValueKind.Number => wire->Number,
                LuaValueKind.String => Marshal.PtrToStringUTF8(wire->Text, checked((int)wire->Length)),
                _ => throw new RmlException("Lua returned an unsupported value.")
            };
            return 1;
        }
        catch (Exception ex) { ui.Capture(ex); return 0; }
    }

}
