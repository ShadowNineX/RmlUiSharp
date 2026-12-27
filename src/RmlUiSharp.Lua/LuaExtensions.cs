using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]

namespace RmlUiSharp;

/// <summary>A host-owned Lua interpreter created by the selected RmlUiSharp Lua package.</summary>
/// <remarks>Dispose on the creating thread after disposing the UI. The standard libraries are available.</remarks>
public sealed class RmlLuaState : SafeHandle
{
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

    /// <inheritdoc />
    protected override bool ReleaseHandle()
    {
        LuaExtensions.CloseState(handle);
        return true;
    }
}

/// <summary>Enables the upstream RmlUi Lua plugin and its interpreter for trusted scripts.</summary>
public static partial class LuaExtensions
{
#if LUA51
    private const string Library = "rmlui_lua51";
#elif LUA52
    private const string Library = "rmlui_lua52";
#elif LUA53
    private const string Library = "rmlui_lua53";
#elif LUA55
    private const string Library = "rmlui_lua55";
#elif LUAJIT
    private const string Library = "rmlui_luajit";
#else
    private const string Library = "rmlui_lua";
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

    /// <summary>Gets the interpreter version compiled into the selected native plugin.</summary>
    public static string LuaVersion => Marshal.PtrToStringUTF8(Version())!;

    extension(RmlUiBuilder builder)
    {
        /// <summary>Enables a session-owned Lua interpreter for trusted documents.</summary>
        /// <remarks>Lua has access to its standard libraries, including file and operating system APIs.</remarks>
        public RmlUiBuilder WithLua() => builder.Register("Lua", InitializeLua);

        /// <summary>Enables Lua using a state owned by the host. The state remains alive until the UI shuts down.</summary>
        /// <param name="state">A state created by this package's <see cref="RmlLuaState.Create"/>.</param>
        public RmlUiBuilder WithLua(RmlLuaState state)
        {
            ArgumentNullException.ThrowIfNull(state);
            return builder.Register("Lua", () => InitializeState(RmlUi.Current.RetainPluginHandle(state)));
        }
    }

    extension(RmlUi ui)
    {
        /// <summary>Gets whether Lua was initialized for this session.</summary>
        public bool IsLuaEnabled => ui.HasPlugin("Lua");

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

    private static RmlUi Complete(RmlUi ui, int status, string name)
    {
        if (ui.Check(status) == 0)
            throw new RmlException($"Lua could not execute '{name}'. See the RmlUi log for details.");
        ui.DispatchEvents();
        return ui;
    }
}
