using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using RmlUiSharp.Interop;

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

    internal int GetArgumentReference(RmlUi ui)
    {
        ObjectDisposedException.ThrowIf(_reference == 0 || _ui.IsDisposed, this);
        if (!ReferenceEquals(ui, _ui)) throw new ArgumentException("The Lua function belongs to another RmlUi session.");
        return _reference;
    }

    /// <summary>Runs this compiled chunk with an isolated Lua stack frame.</summary>
    /// <param name="arguments">Nil, Boolean, UTF-8 string, <see cref="int"/>, <see cref="long"/>, <see cref="double"/>,
    /// <see cref="Vector2"/>, <c>(int X, int Y)</c>, <see cref="RmlColor"/> or <see cref="RmlColorF"/> values.
    /// Each vector and color is copied into independently owned Lua userdata. A live <see cref="RmlLuaFunction"/>
    /// or <see cref="RmlLuaChunk"/> from the same session passes the original Lua function, which Lua can retain.</param>
    /// <param name="resultCount">The number of results to return, from zero to 250. Lua pads missing results with nil and discards extra results.</param>
    /// <returns>Owned nil, Boolean, string, number, <see cref="Vector2"/>, <c>(int X, int Y)</c>, <see cref="RmlColor"/> or <see cref="RmlColorF"/> values.
    /// Lua 5.3 and later return numbers tagged as integers as <see cref="long"/>.</returns>
    /// <exception cref="RmlException">Lua failed to execute the chunk or could not represent a value.</exception>
    public object?[] Invoke(ReadOnlySpan<object?> arguments, int resultCount = 0) =>
        TryInvoke(arguments, out var results, resultCount) ? results : throw LuaExtensions.ExecutionFailure(_name);

    /// <summary>Attempts to run this compiled chunk with an isolated Lua stack frame.</summary>
    /// <param name="arguments">Supported scalars, vectors, colors and live Lua functions or chunks from this session.</param>
    /// <param name="results">The owned results on success, or null if execution or value transfer fails.</param>
    /// <param name="resultCount">The number of results to return, from zero to 250.</param>
    /// <returns>True when Lua ran the chunk and all requested results were copied.</returns>
    /// <remarks>Argument, session and managed callback errors propagate. Events raised before a Lua error are delivered
    /// after execution or by the active event drain.</remarks>
    public bool TryInvoke(ReadOnlySpan<object?> arguments, [NotNullWhen(true)] out object?[]? results, int resultCount = 0)
    {
        ObjectDisposedException.ThrowIf(_reference == 0 || _ui.IsDisposed, this);
        return LuaExtensions.TryInvokeChunk(_ui, _reference, arguments, resultCount, out results);
    }

    /// <summary>Releases the compiled Lua chunk.</summary>
    /// <remarks>A Lua debug hook may report an error after the reference has been released.</remarks>
    public void Dispose()
    {
        if (_reference == 0) return;
        if (_ui.IsDisposed) _reference = 0;
        else LuaExtensions.ReleaseChunk(_ui, ref _reference);
    }
}

/// <summary>A captured Lua function owned by one RmlUi session.</summary>
/// <remarks>Use and dispose the function on the session thread. The function retains its original closure when
/// the Lua global is replaced. The session releases remaining function references at shutdown.</remarks>
public sealed class RmlLuaFunction : IDisposable
{
    private readonly RmlLuaChunk _call;

    internal RmlLuaFunction(RmlUi ui, string name, int reference) => _call = new(ui, name, reference);
    internal int GetArgumentReference(RmlUi ui) => _call.GetArgumentReference(ui);

    /// <inheritdoc cref="RmlLuaChunk.Invoke"/>
    public object?[] Invoke(ReadOnlySpan<object?> arguments, int resultCount = 0) => _call.Invoke(arguments, resultCount);

    /// <inheritdoc cref="RmlLuaChunk.TryInvoke"/>
    public bool TryInvoke(ReadOnlySpan<object?> arguments, [NotNullWhen(true)] out object?[]? results, int resultCount = 0) =>
        _call.TryInvoke(arguments, out results, resultCount);

    /// <summary>Releases the captured Lua function.</summary>
    /// <remarks>A Lua debug hook may report an error after the reference has been released.</remarks>
    public void Dispose() => _call.Dispose();
}

/// <summary>Invokes a managed method from Lua with its receiver and the supplied arguments.</summary>
/// <typeparam name="T">The type of the object bound to Lua.</typeparam>
/// <param name="instance">The object associated with the Lua userdata.</param>
/// <param name="arguments">A borrowed span of scalar values and, when enabled, owned vector and color copies.</param>
/// <returns>A scalar, <see cref="Vector2"/>, <c>(int X, int Y)</c>, <see cref="RmlColor"/>, <see cref="RmlColorF"/> or null for nil.</returns>
public delegate object? RmlLuaObjectMethod<T>(T instance, ReadOnlySpan<object?> arguments) where T : class;

/// <summary>Contains the ordered results of an opt-in managed Lua method.</summary>
public readonly struct RmlLuaResults
{
    internal const int Limit = 32;
    private readonly object?[]? _values;

    private RmlLuaResults(object?[] values) => _values = values;

    /// <summary>Returns no values to Lua.</summary>
    public static RmlLuaResults Empty => default;

    /// <summary>Copies up to 32 Lua results. A null element represents nil at that position.</summary>
    /// <param name="values">Scalars, vectors or colors accepted by ordinary managed Lua methods.</param>
    /// <returns>The results to emit in order.</returns>
    public static RmlLuaResults From(ReadOnlySpan<object?> values)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(values.Length, Limit, nameof(values));
        return values.IsEmpty ? Empty : new(values.ToArray());
    }

    internal ReadOnlySpan<object?> Values => _values;
}

/// <summary>Invokes a managed Lua method that can return zero or more values.</summary>
/// <typeparam name="T">The type of the object bound to Lua.</typeparam>
/// <param name="instance">The object associated with the Lua userdata.</param>
/// <param name="arguments">A borrowed span of scalar values and, when enabled, owned vector and color copies.</param>
/// <returns>The ordered results to return to Lua.</returns>
public delegate RmlLuaResults RmlLuaObjectResultsMethod<T>(T instance, ReadOnlySpan<object?> arguments) where T : class;

/// <summary>Defines the named members that Lua can access on a managed object.</summary>
/// <typeparam name="T">The type of the object bound to Lua.</typeparam>
public sealed class RmlLuaObject<T> where T : class
{
    private readonly Dictionary<string, Member> _members = new(StringComparer.Ordinal);
    internal bool AcceptsVectorAndColorArguments { get; private set; }
    internal bool UsesReferenceEquality { get; private set; }

    /// <summary>Lets Lua compare future bindings by managed object identity using <c>==</c> and <c>~=</c>.</summary>
    /// <returns>This schema.</returns>
    /// <remarks>Both bindings must opt in and belong to the same session. Distinct bindings retain separate members,
    /// method receivers and table keys. Lua <c>rawequal</c> continues to compare the userdata themselves.</remarks>
    public RmlLuaObject<T> UseReferenceEquality()
    {
        UsesReferenceEquality = true;
        return this;
    }

    /// <summary>Allows methods and setters on future bindings to receive copies of owned Lua vector and color values.</summary>
    /// <returns>This schema.</returns>
    /// <remarks>Lua Vector2f, Vector2i, Colourb and Colourf map to <see cref="Vector2"/>, <c>(int X, int Y)</c>, <see cref="RmlColor"/> and
    /// <see cref="RmlColorF"/>. Other userdata remain unsupported. Existing bindings keep their original settings.</remarks>
    public RmlLuaObject<T> AllowVectorAndColorArguments()
    {
        AcceptsVectorAndColorArguments = true;
        return this;
    }

    internal sealed record Member(Func<T, object?>? Get, Action<T, object?>? Set, RmlLuaObjectMethod<T>? Call,
        RmlLuaObjectResultsMethod<T>? CallWithResults = null);

    /// <summary>Adds a readable property with an optional setter.</summary>
    /// <param name="name">The property name used in Lua.</param>
    /// <param name="get">Returns a scalar, <see cref="Vector2"/>, <c>(int X, int Y)</c>, <see cref="RmlColor"/> or <see cref="RmlColorF"/>.</param>
    /// <param name="set">Applies an accepted Lua assignment, or null for a read-only property.</param>
    /// <returns>This schema.</returns>
    public RmlLuaObject<T> Property(string name, Func<T, object?> get, Action<T, object?>? set = null)
    {
        ArgumentNullException.ThrowIfNull(get);
        _members.Add(RmlUi.Utf8Name(name), new(get, set, null));
        return this;
    }

    /// <summary>Adds a method called with Lua colon syntax.</summary>
    /// <param name="name">The method name used in Lua.</param>
    /// <param name="call">Invokes the method on its receiver.</param>
    /// <returns>This schema.</returns>
    public RmlLuaObject<T> Method(string name, RmlLuaObjectMethod<T> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        _members.Add(RmlUi.Utf8Name(name), new(null, null, call));
        return this;
    }

    /// <summary>Adds a method called with Lua colon syntax that returns zero or more results.</summary>
    /// <param name="name">The method name used in Lua.</param>
    /// <param name="call">Invokes the method on its receiver and supplies the results.</param>
    /// <returns>This schema.</returns>
    public RmlLuaObject<T> MethodWithResults(string name, RmlLuaObjectResultsMethod<T> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        _members.Add(RmlUi.Utf8Name(name), new(null, null, null, call));
        return this;
    }

    internal Dictionary<string, Member> Snapshot() => new(_members, StringComparer.Ordinal);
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
    [LibraryImport(Library, EntryPoint = "rmlui_lua_data_variable_writer")]
    private static partial nuint DataVariableWriter();
    [LibraryImport(Library, EntryPoint = "rmlui_lua_data_variable_inspector")]
    private static partial nuint DataVariableInspector();
    [LibraryImport(Library, EntryPoint = "rmlui_lua_data_variable_path_writer")]
    private static partial nuint DataVariablePathWriter();
    [LibraryImport(Library, EntryPoint = "rmlui_lua_data_variable_path_materializer")]
    private static partial nuint DataVariablePathMaterializer();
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
    [LibraryImport(Library, EntryPoint = "rmlui_lua_get_global_length", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int ReadGlobalLength(string name, out long length);
    [LibraryImport(Library, EntryPoint = "rmlui_lua_stack_depth")]
    private static partial int StackDepth();
    [LibraryImport(Library, EntryPoint = "rmlui_lua_matches_state")]
    private static partial int IsSameState(RmlLuaState state);
    /// <summary>Gets the interpreter version compiled into the selected native plugin.</summary>
    public static string LuaVersion => Marshal.PtrToStringUTF8(Version())!;

    private static void RegisterDataModelOperations()
    {
        var ui = RmlUi.Current;
        ui.Check(Native.RegisterLuaDataVariableWriter(DataVariableWriter()));
        ui.Check(Native.RegisterLuaDataVariableInspector(DataVariableInspector()));
        ui.Check(Native.RegisterLuaDataVariablePathWriter(DataVariablePathWriter()));
        ui.Check(Native.RegisterLuaDataVariablePathMaterializer(DataVariablePathMaterializer()));
    }

    extension(RmlUiBuilder builder)
    {
        /// <summary>Enables a session-owned Lua interpreter for trusted documents.</summary>
        /// <remarks>Lua has access to its standard libraries, including file and operating system APIs.</remarks>
        public RmlUiBuilder WithLua() => builder.Register("Lua", () =>
        {
            var status = InitializeLua();
            if (status == 1) RegisterDataModelOperations();
            return status;
        });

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
                if (status == 1) RegisterDataModelOperations();
                return status;
            });
        }
    }

    extension(RmlUi ui)
    {
        /// <summary>Publishes a managed object as a Lua global using an explicit member schema.</summary>
        /// <typeparam name="T">The managed object's type.</typeparam>
        /// <param name="name">The global name to set directly without invoking a global table metamethod.</param>
        /// <param name="instance">The object to keep alive while its Lua userdata is reachable.</param>
        /// <param name="schema">The properties and methods exposed on this object. The binding takes a snapshot.</param>
        /// <returns>This session.</returns>
        /// <remarks>Lua also retains the object through aliases or a stored method. The association ends at
        /// garbage collection or session shutdown. Callbacks run on the session thread and cannot re-enter RmlUi.
        /// Methods accept up to 32 arguments with colon syntax. Setters take one value. Both accept scalars
        /// by default. Call <c>schema.AllowVectorAndColorArguments()</c> before binding to include vector and color copies.
        /// Lua 5.3 and later pass Lua integers as long. Earlier versions pass numbers as double.
        /// Methods and getters may return null, Boolean, string, int, long, double, <see cref="Vector2"/>, <c>(int X, int Y)</c>,
        /// <see cref="RmlColor"/> or <see cref="RmlColorF"/>. Lua owns a fresh copy of each vector and color.
        /// A managed callback exception still reaches the outer managed caller if Lua catches its error with <c>pcall</c>.</remarks>
        public RmlUi BindLuaObject<T>(string name, T instance, RmlLuaObject<T> schema) where T : class
        {
            EnsureLua(ui);
            ArgumentNullException.ThrowIfNull(instance);
            ArgumentNullException.ThrowIfNull(schema);
            LuaChunkInterop.BindHostObject(ui, RmlUi.Utf8Name(name), instance, schema);
            return ui;
        }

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
        public RmlLuaChunk CompileLua(string code, string name = "managed") =>
            ui.TryCompileLua(code, out var chunk, name)
                ? chunk
                : throw new RmlException($"Lua could not compile '{name}'. See the RmlUi log for details.");

        /// <summary>Attempts to compile trusted Lua source for later invocation.</summary>
        /// <param name="code">Lua source text.</param>
        /// <param name="chunk">The reusable chunk on success. Dispose it on the session thread after use.</param>
        /// <param name="name">Chunk name used in Lua diagnostics.</param>
        /// <returns>True when Lua compiled the source. If Lua rejects it, returns false and sets <paramref name="chunk"/> to null.</returns>
        /// <remarks>Compilation preserves the caller's Lua stack. Argument, session and managed callback errors propagate.</remarks>
        public bool TryCompileLua(string code, [NotNullWhen(true)] out RmlLuaChunk? chunk, string name = "managed")
        {
            chunk = null;
            EnsureLua(ui);
            int reference = LuaChunkInterop.CompileChunk(RmlUi.Text(code), RmlUi.Name(name));
            try
            {
                if (ui.Check(reference) == 0)
                    return false;
                chunk = new(ui, name, reference);
                return true;
            }
            catch
            {
                if (reference > 0) LuaChunkInterop.DiscardChunk(reference);
                throw;
            }
        }

        /// <summary>Captures a function from an exact Lua global name for reusable typed calls.</summary>
        /// <param name="name">The exact global name.</param>
        /// <returns>A reusable reference tied to this session.</returns>
        /// <exception cref="RmlException">Lua could not capture a function with the supplied name.</exception>
        public RmlLuaFunction CaptureLuaFunction(string name) =>
            ui.TryCaptureLuaFunction(name, out var function)
                ? function
                : throw new RmlException($"Lua could not capture a function from global '{name}'.");

        /// <summary>Attempts to capture a Lua function from an exact global name without invoking it.</summary>
        /// <param name="name">The exact global name.</param>
        /// <param name="function">The captured function on success. Dispose it on the session thread.</param>
        /// <returns>True when a function was captured. A missing or non-function global returns false.</returns>
        /// <remarks>Global lookup bypasses Lua metamethods and leaves the caller's Lua stack intact.</remarks>
        public bool TryCaptureLuaFunction(string name, [NotNullWhen(true)] out RmlLuaFunction? function)
        {
            function = null;
            EnsureLua(ui);
            int reference = LuaChunkInterop.CaptureGlobalFunction(RmlUi.Utf8Text(RmlUi.Name(name), nameof(name)));
            return CompleteFunctionCapture(ui, name, reference, out function);
        }

        /// <summary>Captures a Lua function through exact string keys in a global table.</summary>
        /// <param name="globalName">The literal global name.</param>
        /// <param name="memberPath">The table keys to follow in order. An empty path refers to the global itself.</param>
        /// <returns>A reusable function reference tied to this session.</returns>
        public RmlLuaFunction CaptureLuaFunction(string globalName, ReadOnlySpan<string> memberPath) =>
            ui.TryCaptureLuaFunction(globalName, memberPath, out var function)
                ? function
                : throw new RmlException($"Lua could not capture a function at the supplied path in global '{globalName}'.");

        /// <summary>Attempts to capture a Lua function through exact string keys in a global table.</summary>
        /// <param name="globalName">The literal global name.</param>
        /// <param name="memberPath">The table keys to follow in order. An empty path refers to the global itself.</param>
        /// <param name="function">The captured function on success. Dispose it on the session thread.</param>
        /// <returns>True when a function was captured. A missing key, non-table intermediate value, or non-function final value returns false.</returns>
        /// <remarks>Each lookup bypasses Lua metamethods and leaves the caller's Lua stack intact. Calls use only the supplied arguments.</remarks>
        public bool TryCaptureLuaFunction(string globalName, ReadOnlySpan<string> memberPath,
            [NotNullWhen(true)] out RmlLuaFunction? function)
        {
            function = null;
            EnsureLua(ui);
            var name = RmlUi.Utf8Text(RmlUi.Name(globalName), nameof(globalName));
            int reference = memberPath.IsEmpty
                ? LuaChunkInterop.CaptureGlobalFunction(name)
                : LuaChunkInterop.CaptureTableFunction(name, memberPath);
            return CompleteFunctionCapture(ui, name, reference, out function);
        }

        /// <summary>Writes a scalar, vector, or color to a named global in this session's Lua interpreter.</summary>
        /// <param name="name">The exact global name.</param>
        /// <param name="value">Nil, Boolean, UTF-8 string, <see cref="int"/>, <see cref="long"/>, <see cref="double"/>,
        /// <see cref="Vector2"/>, <c>(int X, int Y)</c>, <see cref="RmlColor"/> or <see cref="RmlColorF"/>.</param>
        /// <remarks>Lua owns a copy of each vector or color.</remarks>
        /// <returns>This session.</returns>
        /// <exception cref="ArgumentException">The name or managed value type is unsupported.</exception>
        /// <exception cref="RmlException">The interpreter could not represent the value or complete the write.</exception>
        public RmlUi SetLuaGlobalVariant(string name, object? value)
        {
            EnsureLua(ui);
            CheckGlobal(ui, LuaChunkInterop.WriteGlobalVariant(RmlUi.Utf8Name(name), value), name);
            return ui;
        }

        /// <summary>Reads a named Lua global using RmlUi's scalar variant rules and copies supported owned userdata.</summary>
        /// <param name="name">The exact global name.</param>
        /// <returns>A Boolean, double, string, <see cref="Vector2"/>, <c>(int X, int Y)</c>, <see cref="RmlColor"/> or <see cref="RmlColorF"/>.
        /// An absent global, nil and values such as tables or foreign userdata return null.</returns>
        /// <remarks>String snapshots end at the first NUL byte, as in RmlUi's native variant reader.</remarks>
        /// <exception cref="RmlException">The interpreter could not copy the value, or the global holds a native pointer.</exception>
        public object? GetLuaGlobalVariant(string name)
        {
            EnsureLua(ui);
            CheckGlobal(ui, LuaChunkInterop.ReadGlobal(RmlUi.Utf8Name(name), LuaChunkInterop.GlobalRead.Variant, out var value), name);
            return value;
        }

        /// <summary>Copies a scalar from a named Lua global.</summary>
        /// <param name="name">The exact global name. Lookup bypasses global table metamethods.</param>
        /// <returns>Null for a missing global or nil, a Boolean, a UTF-8 string including embedded NULs,
        /// a <see cref="long"/> for a Lua integer on Lua 5.3 or later, or a <see cref="double"/> for other numbers.</returns>
        /// <exception cref="RmlException">The value is a table, function, userdata, thread or other unsupported type.</exception>
        public object? GetLuaGlobalScalar(string name)
        {
            EnsureLua(ui);
            CheckGlobal(ui, LuaChunkInterop.ReadGlobal(RmlUi.Utf8Name(name), LuaChunkInterop.GlobalRead.Scalar, out var value), name);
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
            CheckGlobal(ui, LuaChunkInterop.WriteGlobalIndex(RmlUi.Utf8Name(name), index), name);
            return ui;
        }

        /// <summary>Reads a one-based integer Lua global as a zero-based index.</summary>
        /// <param name="name">The exact global name.</param>
        /// <returns>The zero-based index, or minus one for a Lua value of zero.</returns>
        /// <exception cref="RmlException">The global does not hold a whole number between zero and <see cref="int.MaxValue"/>.</exception>
        public int GetLuaGlobalIndex(string name)
        {
            EnsureLua(ui);
            CheckGlobal(ui, LuaChunkInterop.ReadGlobal(RmlUi.Utf8Name(name), LuaChunkInterop.GlobalRead.Index, out var value), name);
            return (int)value!;
        }

        /// <summary>Evaluates the Lua length of a named global and returns its integer result.</summary>
        /// <param name="name">Name to look up directly in the global table.</param>
        /// <returns>The string's byte length, the table's Lua length or the result of its supported length metamethod.</returns>
        /// <exception cref="RmlException">The length operation failed or did not return an integer accepted by the interpreter.</exception>
        /// <remarks>The lookup bypasses global table metamethods. The length operation itself can invoke
        /// the value's <c>__len</c> metamethod. Use on the session thread with trusted Lua code.</remarks>
        public long GetLuaGlobalLength(string name)
        {
            EnsureLua(ui);
            if (ui.Check(ReadGlobalLength(RmlUi.Utf8Name(name), out long length)) == 0)
                throw new RmlException($"Lua could not determine the length of global '{name}'.");
            return length;
        }

        /// <summary>Runs a trusted Lua chunk in this session's interpreter.</summary>
        /// <param name="code">Lua source code.</param>
        /// <param name="name">Chunk name to include in Lua diagnostics.</param>
        /// <exception cref="RmlException">Lua failed to compile or run the chunk.</exception>
        public RmlUi ExecuteLua(string code, string name = "managed") =>
            ui.TryExecuteLua(code, name) ? ui : throw ExecutionFailure(name);

        /// <summary>Runs a trusted Lua chunk and returns the interpreter's success status.</summary>
        /// <param name="code">Lua source code.</param>
        /// <param name="name">Chunk name to include in Lua diagnostics.</param>
        /// <returns>False for a Lua compilation or runtime error. See the RmlUi log for details.</returns>
        /// <remarks>Argument, session and managed callback errors still throw. Events raised before a Lua error are delivered after execution or by the active event drain.</remarks>
        public bool TryExecuteLua(string code, string name = "managed")
        {
            EnsureLua(ui);
            return TryComplete(ui, DoString(RmlUi.Text(code), RmlUi.Name(name)));
        }

        /// <summary>Runs a trusted Lua file through the active RmlUi file interface.</summary>
        /// <exception cref="RmlException">Lua failed to open, compile or run the file.</exception>
        public RmlUi ExecuteLuaFile(string path) =>
            ui.TryExecuteLuaFile(path) ? ui : throw ExecutionFailure(path);

        /// <summary>Runs a trusted Lua file through the active RmlUi file interface.</summary>
        /// <param name="path">Path supplied to the file interface.</param>
        /// <returns>False if the file is missing, empty, incomplete or fails to compile or run.</returns>
        /// <remarks>Argument, session and managed callback errors still throw. Events raised before a Lua error are delivered after execution or by the active event drain.</remarks>
        public bool TryExecuteLuaFile(string path)
        {
            EnsureLua(ui);
            return TryComplete(ui, LoadFile(RmlUi.Name(path)));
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

    private static bool CompleteFunctionCapture(RmlUi ui, string name, int reference,
        [NotNullWhen(true)] out RmlLuaFunction? function)
    {
        function = null;
        try
        {
            if (ui.Check(reference) == 0)
                return false;
            function = new(ui, name, reference);
            return true;
        }
        catch
        {
            if (reference > 0) LuaChunkInterop.DiscardChunk(reference);
            throw;
        }
    }

    private static void CheckGlobal(RmlUi ui, int status, string name)
    {
        if (ui.Check(status) == 0)
            throw new RmlException($"Lua could not convert global '{name}'. Check the value type and the interpreter's numeric range.");
    }

    internal static bool TryInvokeChunk(RmlUi ui, int reference, ReadOnlySpan<object?> arguments, int resultCount,
        [NotNullWhen(true)] out object?[]? results)
    {
        results = null;
        EnsureLua(ui);
        if (!TryComplete(ui, LuaChunkInterop.InvokeChunk(ui, reference, arguments, resultCount, out var values)))
            return false;
        results = values;
        return true;
    }

    internal static void ReleaseChunk(RmlUi ui, ref int reference)
    {
        EnsureLua(ui);
        int status = LuaChunkInterop.FreeChunk(reference);
        // The native slot may already have been deleted when a return hook fails.
        if (status > 0) reference = 0;
        if (ui.Check(status) != 1) throw new RmlException("Lua could not release the function reference.");
    }

    internal static RmlException ExecutionFailure(string name) =>
        new($"Lua could not execute '{name}'. See the RmlUi log for details.");

    private static bool TryComplete(RmlUi ui, int status)
    {
        var succeeded = ui.Check(status) != 0;
        ui.DispatchEvents();
        return succeeded;
    }
}

// Native Lua owns the result pointers only until the callback returns. Keep the pinned input
// and immediate result copies in this adapter so no pointer or borrowed value reaches the public API.
internal static unsafe partial class LuaChunkInterop // sonda-ignore: cs/unsafe-code
{
    private const int MaxResultCount = 250;

    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_compile_chunk", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int CompileChunk(string code, string name);
    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_capture_global_function", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int CaptureGlobalFunction(string name);
    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_capture_table_function", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int CaptureTableFunction(string name, LuaWireValue* members, int count);
    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_call_chunk")]
    private static partial int CallChunk(int reference, LuaWireValue* values, int count, int results, nint destination,
        delegate* unmanaged[Cdecl]<nint, int, LuaWireValue*, int> write);
    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_release_chunk")]
    internal static partial int FreeChunk(int reference);
    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_discard_chunk")]
    internal static partial void DiscardChunk(int reference);
    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_set_global", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int SetGlobal(string name, in LuaWireValue value);
    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_get_global", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int GetGlobal(string name, GlobalRead mode, nint destination,
        delegate* unmanaged[Cdecl]<nint, int, LuaWireValue*, int> write);

    internal enum GlobalRead : byte { Variant, Index, Scalar }

    // Matches sharp_lua::Kind. Only Invoke accepts FunctionReference in the integer field.
    private enum LuaValueKind { Nil, Boolean, Integer, Number, String, Index, Vector2, Color, ColorF, IntegerVector2, FunctionReference = 10 }

    // Matches sharp_lua::HostOperation. Construct is entered only through the factory export.
    private enum HostOperation { Read, Write, Call, Collect, Shutdown, Compare, CallMany, Construct }

    private interface IHostRegistration
    {
        RmlUi Owner { get; }
    }

    private interface IHostBinding : IHostRegistration
    {
        object? ReferenceTarget { get; }
        bool AcceptsVectorAndColorArguments { get; }
        int Invoke(HostOperation operation, string name, ReadOnlySpan<object?> arguments, out object? result);
    }

    private interface IHostFactory : IHostRegistration
    {
        IHostBinding CreateBinding();
    }

    private sealed class HostBinding<T>(RmlUi owner, T instance, Dictionary<string, RmlLuaObject<T>.Member> members,
        bool acceptsVectorAndColorArguments, bool referenceEquality) : IHostBinding
        where T : class
    {
        public RmlUi Owner => owner;
        public object? ReferenceTarget => referenceEquality ? instance : null;
        public bool AcceptsVectorAndColorArguments => acceptsVectorAndColorArguments;

        public int Invoke(HostOperation operation, string name, ReadOnlySpan<object?> arguments, out object? result)
        {
            result = null;
            if (!members.TryGetValue(name, out var member))
            {
                if (operation == HostOperation.Read) return 0;
                throw new InvalidOperationException($"Unknown Lua object member '{name}'.");
            }
            switch (operation)
            {
                case HostOperation.Read:
                    if (member.Get is not { } get) return member.CallWithResults is null ? 2 : 3;
                    result = get(instance);
                    break;
                case HostOperation.Write:
                    if (member.Set is not { } set)
                        throw new InvalidOperationException($"Lua object member '{name}' is read-only.");
                    set(instance, arguments[0]);
                    break;
                case HostOperation.Call:
                    if (member.Call is not { } call)
                        throw new InvalidOperationException($"Lua object member '{name}' is not a method.");
                    result = call(instance, arguments);
                    break;
                case HostOperation.CallMany:
                    if (member.CallWithResults is not { } callWithResults)
                        throw new InvalidOperationException($"Lua object member '{name}' does not return multiple values.");
                    result = callWithResults(instance, arguments);
                    break;
                default:
                    throw new InvalidOperationException("Unsupported Lua object operation.");
            }
            return 1;
        }
    }

    private sealed class HostFactory<T>(RmlUi owner, Func<T> create, Dictionary<string, RmlLuaObject<T>.Member> members,
        bool acceptsVectorAndColorArguments, bool referenceEquality) : IHostFactory
        where T : class
    {
        public RmlUi Owner => owner;

        public IHostBinding CreateBinding()
        {
            var instance = create() ?? throw new InvalidOperationException("The Lua factory returned null.");
            return new HostBinding<T>(owner, instance, members, acceptsVectorAndColorArguments, referenceEquality);
        }
    }

    [ThreadStatic] private static Dictionary<long, IHostRegistration>? s_hostObjects;
    private static long s_nextHostObject;
    private static readonly UTF8Encoding StrictMemberEncoding = new(false, true);

    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_bind_object", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int BindObject(string name, long id,
        delegate* unmanaged[Cdecl]<long, HostOperation, byte*, nuint, LuaWireValue*, int, LuaWireValue*, int> invoke,
        delegate* unmanaged[Cdecl]<nint, void> freeResult);

    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_bind_object_with_reference_equality", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int BindObjectWithReferenceEquality(string name, long id,
        delegate* unmanaged[Cdecl]<long, HostOperation, byte*, nuint, LuaWireValue*, int, LuaWireValue*, int> invoke,
        delegate* unmanaged[Cdecl]<nint, void> freeResult);

    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_bind_object_with_results", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int BindObjectWithResults(string name, long id, int referenceEquality,
        delegate* unmanaged[Cdecl]<long, HostOperation, byte*, nuint, LuaWireValue*, int, LuaWireValue*, int> invoke,
        delegate* unmanaged[Cdecl]<nint, void> freeResult);

    [LibraryImport(LuaExtensions.Library, EntryPoint = "rmlui_lua_bind_factory", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int BindFactory(string name, long id, int referenceEquality,
        delegate* unmanaged[Cdecl]<long, HostOperation, byte*, nuint, LuaWireValue*, int, LuaWireValue*, int> invoke,
        delegate* unmanaged[Cdecl]<nint, void> freeResult);

    private static long NewHostIdentity()
    {
        var id = Interlocked.Increment(ref s_nextHostObject);
        return id > 0 ? id : throw new OverflowException("No Lua object identities remain.");
    }

    internal static void BindHostObject<T>(RmlUi ui, string name, T instance, RmlLuaObject<T> schema) where T : class
    {
        var id = NewHostIdentity();
        var objects = s_hostObjects ??= [];
        bool referenceEquality = schema.UsesReferenceEquality;
        var members = schema.Snapshot();
        objects.Add(id, new HostBinding<T>(ui, instance, members, schema.AcceptsVectorAndColorArguments, referenceEquality));
        int status = 0;
        try
        {
            if (members.Values.Any(member => member.CallWithResults is not null))
                status = BindObjectWithResults(name, id, referenceEquality ? 1 : 0, &InvokeHostObject, &FreeHostResult);
            else
                status = referenceEquality
                    ? BindObjectWithReferenceEquality(name, id, &InvokeHostObject, &FreeHostResult)
                    : BindObject(name, id, &InvokeHostObject, &FreeHostResult);
            if (ui.Check(status) == 0) throw new RmlException($"Lua could not bind managed object '{name}'.");
        }
        finally
        {
            if (status != 1) objects.Remove(id);
        }
    }

    internal static void BindHostFactory<T>(RmlUi ui, string name, Func<T> create, RmlLuaObject<T> schema) where T : class
    {
        var id = NewHostIdentity();
        var objects = s_hostObjects ??= [];
        bool referenceEquality = schema.UsesReferenceEquality;
        objects.Add(id, new HostFactory<T>(ui, create, schema.Snapshot(), schema.AcceptsVectorAndColorArguments, referenceEquality));
        int status = 0;
        try
        {
            try
            {
                status = BindFactory(name, id, referenceEquality ? 1 : 0, &InvokeHostObject, &FreeHostResult);
            }
            catch (EntryPointNotFoundException ex)
            {
                throw new NotSupportedException("Typed Lua factories require the native Lua module from this RmlUiSharp package.", ex);
            }
            if (ui.Check(status) == 0) throw new RmlException($"Lua could not bind managed factory '{name}'.");
        }
        finally
        {
            if (status != 1) objects.Remove(id);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int InvokeHostObject(long id, HostOperation operation, byte* name, nuint length,
        LuaWireValue* arguments, int count, LuaWireValue* result)
    {
        var ui = RmlUi.Current;
        try
        {
            if (operation == HostOperation.Shutdown)
            {
                s_hostObjects = null;
                return 1;
            }
            if (operation == HostOperation.Collect)
            {
                s_hostObjects?.Remove(id);
                return 1;
            }
            var objects = s_hostObjects;
            if (ui is null || objects is null || !objects.TryGetValue(id, out var registration) || !ReferenceEquals(ui, registration.Owner))
                return -1;
            using var scope = ui.EnterCallback();
            if (operation == HostOperation.Construct)
            {
                if (ui.IsDisposed || registration is not IHostFactory factory || count != 0 || result == null)
                    return -1;
                var instance = factory.CreateBinding();
                var instanceId = NewHostIdentity();
                objects.Add(instanceId, instance);
                // Native has already allocated the userdata. Only transfer its identity.
                *result = new() { Kind = LuaValueKind.Integer, Integer = instanceId };
                return 1;
            }
            if (registration is not IHostBinding binding)
                return -1;
            if (operation == HostOperation.Compare)
            {
                // The peer is a private binding ID, never a Lua number or a managed member argument.
                if (ui.IsDisposed || binding.ReferenceTarget is not { } target || count != 1 || arguments == null ||
                    arguments->Kind != LuaValueKind.Integer || arguments->Integer <= 0 ||
                    objects.GetValueOrDefault(arguments->Integer) is not IHostBinding peer || !ReferenceEquals(ui, peer.Owner))
                    return 0;
                return ReferenceEquals(target, peer.ReferenceTarget) ? 1 : 0;
            }
            // Lua string keys can contain arbitrary bytes. Invalid names cannot match a schema member.
            string memberName;
            try { memberName = StrictMemberEncoding.GetString(new ReadOnlySpan<byte>(name, checked((int)length))); }
            catch (DecoderFallbackException) { return 0; }
            var values = new object?[count];
            for (int i = 0; i < count; i++)
            {
                var argument = arguments + i;
                if (!binding.AcceptsVectorAndColorArguments &&
                    argument->Kind is LuaValueKind.Vector2 or LuaValueKind.IntegerVector2 or LuaValueKind.Color or LuaValueKind.ColorF)
                    return -2; // Preserve the scalar-only Lua error without invoking the user's callback.
                values[i] = ReadWire(argument);
            }
            int status = binding.Invoke(operation, memberName, values, out var value);
            if (status != 1) return status;
            if (operation != HostOperation.CallMany)
            {
                *result = MakeValueForLua(value);
                return 1;
            }

            var results = ((RmlLuaResults)value!).Values;
            // Native releases each written slot, including when a later conversion fails.
            for (int i = 0; i < results.Length; i++)
                result[i] = MakeValueForLua(results[i]);
            return results.Length + 1;
        }
        catch (Exception ex) { ui?.Capture(ex); return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void FreeHostResult(nint result) => Marshal.FreeCoTaskMem(result);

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
        switch (value)
        {
            case Vector2 vector:
                return WriteComponents<float>(name, LuaValueKind.Vector2, [vector.X, vector.Y]);
            case ValueTuple<int, int> vector:
                return WriteComponents<int>(name, LuaValueKind.IntegerVector2, [vector.Item1, vector.Item2]);
            case RmlColor color:
                return WriteComponents<byte>(name, LuaValueKind.Color, [color.Red, color.Green, color.Blue, color.Alpha]);
            case RmlColorF colorF:
                return WriteComponents<float>(name, LuaValueKind.ColorF, [colorF.Red, colorF.Green, colorF.Blue, colorF.Alpha]);
        }

        var wire = MakeArgument(value);
        try { return SetGlobal(name, in wire); }
        finally { if (wire.Text != 0) Marshal.FreeCoTaskMem(wire.Text); }
    }

    private static int WriteComponents<T>(string name, LuaValueKind kind, ReadOnlySpan<T> components) where T : unmanaged
    {
        // The global setter copies the borrowed bytes synchronously. Only scalar strings use CoTaskMem.
        var bytes = MemoryMarshal.AsBytes(components);
        fixed (byte* data = bytes)
        {
            var wire = new LuaWireValue { Kind = kind, Text = (nint)data, Length = (nuint)bytes.Length };
            return SetGlobal(name, in wire);
        }
    }

    internal static int WriteGlobalIndex(string name, int value)
    {
        var wire = new LuaWireValue { Kind = LuaValueKind.Index, Integer = value };
        return SetGlobal(name, in wire);
    }

    internal static int ReadGlobal(string name, GlobalRead mode, out object? value)
    {
        var result = new object?[1];
        using var destination = new GCHandle<object?[]>(result);
        int status = GetGlobal(name, mode, GCHandle<object?[]>.ToIntPtr(destination), &WriteResult);
        value = result[0];
        // Earlier native modules interpreted every nonzero mode as a zero-based index.
        return mode == GlobalRead.Scalar && value is int ? 0 : status;
    }

    internal static int CaptureTableFunction(string name, ReadOnlySpan<string> memberPath)
    {
        var wire = new LuaWireValue[memberPath.Length];
        try
        {
            for (int i = 0; i < memberPath.Length; i++)
                wire[i] = MakeArgument(RmlUi.Utf8Text(memberPath[i], nameof(memberPath)));
            fixed (LuaWireValue* input = wire)
                return CaptureTableFunction(name, input, wire.Length);
        }
        finally
        {
            foreach (var value in wire) if (value.Text != 0) Marshal.FreeCoTaskMem(value.Text);
        }
    }

    internal static int InvokeChunk(RmlUi ui, int reference, ReadOnlySpan<object?> arguments, int resultCount, out object?[] values)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(resultCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(resultCount, MaxResultCount);
        var wire = new LuaWireValue[arguments.Length];
        values = new object?[resultCount];
        using var destination = new GCHandle<object?[]>(values);
        try
        {
            for (int i = 0; i < arguments.Length; i++)
                wire[i] = arguments[i] switch
                {
                    RmlLuaFunction function => new() { Kind = LuaValueKind.FunctionReference, Integer = function.GetArgumentReference(ui) },
                    RmlLuaChunk chunk => new() { Kind = LuaValueKind.FunctionReference, Integer = chunk.GetArgumentReference(ui) },
                    var value => MakeValueForLua(value)
                };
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

    private static LuaWireValue MakeValueForLua(object? value) => value switch
    {
        Vector2 v => CopyComponents<float>(LuaValueKind.Vector2, [v.X, v.Y]),
        ValueTuple<int, int> v => CopyComponents<int>(LuaValueKind.IntegerVector2, [v.Item1, v.Item2]),
        RmlColor c => CopyComponents<byte>(LuaValueKind.Color, [c.Red, c.Green, c.Blue, c.Alpha]),
        RmlColorF c => CopyComponents<float>(LuaValueKind.ColorF, [c.Red, c.Green, c.Blue, c.Alpha]),
        _ => MakeArgument(value)
    };

    private static LuaWireValue CopyComponents<T>(LuaValueKind kind, ReadOnlySpan<T> components) where T : unmanaged
    {
        // InvokeChunk and FreeHostResult release component buffers just like UTF-8 strings.
        var bytes = MemoryMarshal.AsBytes(components);
        var data = Marshal.AllocCoTaskMem(bytes.Length);
        bytes.CopyTo(new Span<byte>((void*)data, bytes.Length));
        return new() { Kind = kind, Text = data, Length = (nuint)bytes.Length };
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
            results[index] = ReadWire(wire);
            return 1;
        }
        catch (Exception ex) { ui.Capture(ex); return 0; }
    }

    private static T ReadComponents<T>(LuaWireValue* wire) where T : unmanaged
    {
        if (wire->Text == 0 || wire->Length != (nuint)sizeof(T))
            throw new RmlException("Invalid Lua vector or color components.");
        return MemoryMarshal.Read<T>(new ReadOnlySpan<byte>((void*)wire->Text, sizeof(T)));
    }

    private static (int X, int Y) ReadIntegerVector(LuaWireValue* wire)
    {
        const int byteCount = 2 * sizeof(int);
        if (wire->Text == 0 || wire->Length != byteCount)
            throw new RmlException("Invalid Lua integer vector components.");
        var components = MemoryMarshal.Cast<byte, int>(new ReadOnlySpan<byte>((void*)wire->Text, byteCount));
        return (components[0], components[1]);
    }

    private static object? ReadWire(LuaWireValue* wire) => wire->Kind switch
    {
        LuaValueKind.Nil => null,
        LuaValueKind.Boolean => wire->Integer != 0,
        LuaValueKind.Integer => wire->Integer,
        LuaValueKind.Index => checked((int)wire->Integer),
        LuaValueKind.Number => wire->Number,
        LuaValueKind.String => Marshal.PtrToStringUTF8(wire->Text, checked((int)wire->Length)),
        LuaValueKind.Vector2 => ReadComponents<Vector2>(wire),
        LuaValueKind.IntegerVector2 => ReadIntegerVector(wire),
        LuaValueKind.Color => ReadComponents<RmlColor>(wire),
        LuaValueKind.ColorF => ReadComponents<RmlColorF>(wire),
        _ => throw new RmlException("Lua returned an unsupported value.")
    };

}
