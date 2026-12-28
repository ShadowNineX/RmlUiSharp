using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_apply_data_views_controllers")]
    internal static partial long ApplyDataViewsControllers(long id);
}
