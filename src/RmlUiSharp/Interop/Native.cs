using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: DisableRuntimeMarshalling]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]

namespace RmlUiSharp.Interop;

internal static unsafe partial class Native
{
    internal const string Library = "rmlui_rs";

    [LibraryImport(Library, EntryPoint = "rml_debugger_init", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long DebuggerInit(string name);
    [LibraryImport(Library, EntryPoint = "rml_debugger_shutdown")]
    internal static partial long DebuggerShutdown(long generation);
    [LibraryImport(Library, EntryPoint = "rml_debugger_context", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long DebuggerContext(long generation, string name);
    [LibraryImport(Library, EntryPoint = "rml_debugger_clear_context")]
    internal static partial long DebuggerClearContext(long generation);
    [LibraryImport(Library, EntryPoint = "rml_debugger_visible")]
    internal static partial long DebuggerVisible(long generation);
    [LibraryImport(Library, EntryPoint = "rml_debugger_set_visible")]
    internal static partial long DebuggerSetVisible(long generation, [MarshalAs(UnmanagedType.U1)] bool visible);
    [LibraryImport(Library, EntryPoint = "rml_create_document", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long CreateDocument(string name, string tag);
    [LibraryImport(Library, EntryPoint = "rml_theme", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Theme(string name, string theme, [MarshalAs(UnmanagedType.U1)] bool active);
    [LibraryImport(Library, EntryPoint = "rml_theme_active", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ThemeActive(string name, string theme);
    [LibraryImport(Library, EntryPoint = "rml_cursor", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Cursor(string name, [MarshalAs(UnmanagedType.U1)] bool enabled);
    [LibraryImport(Library, EntryPoint = "rml_mouse_interacting", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long MouseInteracting(string name);
    [LibraryImport(Library, EntryPoint = "rml_request_update", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RequestUpdate(string name, double delay);
    [LibraryImport(Library, EntryPoint = "rml_touch", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Touch(string name, int phase, nuint* ids, float* xs, float* ys, nuint length, int modifiers);
    [LibraryImport(Library, EntryPoint = "rml_context_info", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ContextInfo(string name, out int width, out int height, out float scale, out double delay);
    [LibraryImport(Library, EntryPoint = "rml_relative")]
    internal static partial long Relative(long id, int relation, int index);
    [LibraryImport(Library, EntryPoint = "rml_closest", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Closest(long id, string selector);
    [LibraryImport(Library, EntryPoint = "rml_matches", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Matches(long id, string selector);
    [LibraryImport(Library, EntryPoint = "rml_pseudo", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Pseudo(long id, string name);
    [LibraryImport(Library, EntryPoint = "rml_set_pseudo", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SetPseudo(long id, string name, [MarshalAs(UnmanagedType.U1)] bool enabled);
    [LibraryImport(Library, EntryPoint = "rml_scroll")]
    internal static partial long Scroll(long id, out float left, out float top);
    [LibraryImport(Library, EntryPoint = "rml_set_scroll")]
    internal static partial long SetScroll(long id, float left, float top);
    [LibraryImport(Library, EntryPoint = "rml_set_scroll_left")]
    internal static partial long SetScrollLeft(long id, float value);
    [LibraryImport(Library, EntryPoint = "rml_set_scroll_top")]
    internal static partial long SetScrollTop(long id, float value);

    [LibraryImport(Library, EntryPoint = "rml_start")]
    internal static partial long Start(in Callbacks callbacks, nuint size, [MarshalAs(UnmanagedType.U1)] bool customFonts);

    [LibraryImport(Library, EntryPoint = "rml_stop")]
    internal static partial long Stop();

    [LibraryImport(Library, EntryPoint = "rml_output")]
    private static partial nint Output();

    internal static string ReadOutput() => Marshal.PtrToStringUTF8(Output()) ?? string.Empty;

    [LibraryImport(Library, EntryPoint = "rml_load_font", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LoadFont(string path, byte* data, nuint length, string family, int style, int weight,
        [MarshalAs(UnmanagedType.U1)] bool fallback, int index);

    [LibraryImport(Library, EntryPoint = "rml_measure_text", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long MeasureText(string text, string family, int size, int style, int weight,
        string language, int direction, int kerning, float spacing, uint previous,
        out Callbacks.FontMetrics metrics, out int advance);

    [LibraryImport(Library, EntryPoint = "rml_query_all", StringMarshalling = StringMarshalling.Utf8)]
    private static partial long QueryAll(long id, string selector, int mode, out long* matches);

    [LibraryImport(Library, EntryPoint = "rml_query_tags_until", StringMarshalling = StringMarshalling.Utf8)]
    private static partial long QueryTagsUntil(long id, string tag, string stopTag, out long* matches);

    [LibraryImport(Library, EntryPoint = "rml_exact_element_id", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ExactElementId(long id, string value);

    [LibraryImport(Library, EntryPoint = "rml_element_scale")]
    internal static partial long ElementScale(long id, out float scale);

    // Rust owns the per-thread buffer until the next query. Consume it before returning to user code.
    internal static ReadOnlySpan<long> QueryMatches(RmlUi ui, long id, string query, int mode, string? stopTag)
    {
        var result = stopTag is null ? QueryAll(id, query, mode, out var matches) : QueryTagsUntil(id, query, stopTag, out matches);
        var count = checked((int)ui.Check(result));
        return new(matches, count);
    }

    [LibraryImport(Library, EntryPoint = "rml_bounds")]
    internal static partial long Bounds(long id, out float x, out float y, out float width, out float height);

    [LibraryImport(Library, EntryPoint = "rml_version")]
    internal static partial long Version();

    [LibraryImport(Library, EntryPoint = "rml_release_fonts")]
    internal static partial long ReleaseFonts();

    [LibraryImport(Library, EntryPoint = "rml_create", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Create(string name, int width, int height, int rendererId, [MarshalAs(UnmanagedType.U1)] bool customInput);

    [LibraryImport(Library, EntryPoint = "rml_remove", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Remove(string name);

    [LibraryImport(Library, EntryPoint = "rml_resize", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Resize(string name, int width, int height);

    [LibraryImport(Library, EntryPoint = "rml_scale", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Scale(string name, float ratio);

    [LibraryImport(Library, EntryPoint = "rml_update", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Update(string name);

    [LibraryImport(Library, EntryPoint = "rml_render", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Render(string name);

    [LibraryImport(Library, EntryPoint = "rml_mouse_move", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long MouseMove(string name, int x, int y, int modifiers);

    [LibraryImport(Library, EntryPoint = "rml_mouse_button", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long MouseButton(string name, int button, [MarshalAs(UnmanagedType.U1)] bool down, int modifiers);

    [LibraryImport(Library, EntryPoint = "rml_wheel", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Wheel(string name, float x, float y, int modifiers);

    [LibraryImport(Library, EntryPoint = "rml_mouse_leave", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long MouseLeave(string name);

    [LibraryImport(Library, EntryPoint = "rml_key", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Key(string name, int key, [MarshalAs(UnmanagedType.U1)] bool down, int modifiers);

    [LibraryImport(Library, EntryPoint = "rml_text_input", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long TextInput(string name, string text);

    [LibraryImport(Library, EntryPoint = "rml_load", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Load(string name, string source, string path, [MarshalAs(UnmanagedType.U1)] bool file);

    [LibraryImport(Library, EntryPoint = "rml_load_stream", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LoadStream(string name, byte* data, nuint length, string source);

    [LibraryImport(Library, EntryPoint = "rml_show")]
    internal static partial long Show(long id, RmlModalFlag modal, RmlFocusFlag focus, RmlScrollFlag scroll);

    [LibraryImport(Library, EntryPoint = "rml_hide")]
    internal static partial long Hide(long id);

    [LibraryImport(Library, EntryPoint = "rml_close")]
    internal static partial long Close(long id);

    [LibraryImport(Library, EntryPoint = "rml_title")]
    internal static partial long Title(long id);

    [LibraryImport(Library, EntryPoint = "rml_set_title", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SetTitle(long id, string title);

    [LibraryImport(Library, EntryPoint = "rml_reload_styles")]
    internal static partial long ReloadStyles(long id);

    [LibraryImport(Library, EntryPoint = "rml_query", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Query(long id, string query, [MarshalAs(UnmanagedType.U1)] bool byId);

    [LibraryImport(Library, EntryPoint = "rml_append", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Append(long id, string tag);

    [LibraryImport(Library, EntryPoint = "rml_tag")]
    internal static partial long Tag(long id);

    [LibraryImport(Library, EntryPoint = "rml_element_id")]
    internal static partial long ElementId(long id);

    [LibraryImport(Library, EntryPoint = "rml_markup")]
    internal static partial long Markup(long id);

    [LibraryImport(Library, EntryPoint = "rml_set_markup", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SetMarkup(long id, string value);

    [LibraryImport(Library, EntryPoint = "rml_set_text", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SetText(long id, string text);

    [LibraryImport(Library, EntryPoint = "rml_value")]
    internal static partial long Value(long id);

    [LibraryImport(Library, EntryPoint = "rml_set_value", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SetValue(long id, string value);

    [LibraryImport(Library, EntryPoint = "rml_has_class", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long HasClass(long id, string name);

    [LibraryImport(Library, EntryPoint = "rml_set_class", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SetClass(long id, string name, [MarshalAs(UnmanagedType.U1)] bool enabled);

    [LibraryImport(Library, EntryPoint = "rml_has_attribute", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long HasAttribute(long id, string name);

    [LibraryImport(Library, EntryPoint = "rml_attribute", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Attribute(long id, string name);

    [LibraryImport(Library, EntryPoint = "rml_set_attribute", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SetAttribute(long id, string name, string value);

    [LibraryImport(Library, EntryPoint = "rml_remove_attribute", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RemoveAttribute(long id, string name);

    [LibraryImport(Library, EntryPoint = "rml_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Property(long id, string name);

    [LibraryImport(Library, EntryPoint = "rml_set_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SetProperty(long id, string name, string value);

    [LibraryImport(Library, EntryPoint = "rml_remove_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RemoveProperty(long id, string name);

    [LibraryImport(Library, EntryPoint = "rml_blur")]
    internal static partial long Blur(long id);

    [LibraryImport(Library, EntryPoint = "rml_click")]
    internal static partial long Click(long id);

    [LibraryImport(Library, EntryPoint = "rml_listen", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Listen(long id, string owner, string kind, ulong token, [MarshalAs(UnmanagedType.U1)] bool capture);

    [LibraryImport(Library, EntryPoint = "rml_unlisten")]
    internal static partial long Unlisten(ulong token);
}
