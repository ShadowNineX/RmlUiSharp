using System.Runtime.InteropServices;

namespace RmlUiSharp.Direct3D11;

internal static partial class Native
{
    private const string Library = "rmlui_d3d11";
    [LibraryImport(Library, EntryPoint = "sharp_dx11_create")] internal static partial nint Create(nint device);
    [LibraryImport(Library, EntryPoint = "sharp_dx11_destroy")] internal static partial void Destroy(nint handle);
    [LibraryImport(Library, EntryPoint = "sharp_dx11_begin")] internal static partial int Begin(nint handle, int width, int height);
    [LibraryImport(Library, EntryPoint = "sharp_dx11_end")] internal static partial int End(nint handle, nint target);
}
