using System.Runtime.InteropServices;

namespace RmlUiSharp.OpenGL;

internal static partial class Native
{
    private const string Library = "rmlui_opengl";
    [LibraryImport(Library, EntryPoint = "sharp_gl2_create")] internal static partial nint Gl2Create();
    [LibraryImport(Library, EntryPoint = "sharp_gl2_destroy")] internal static partial void Gl2Destroy(nint handle);
    [LibraryImport(Library, EntryPoint = "sharp_gl2_begin")] internal static partial int Gl2Begin(nint handle, int width, int height);
    [LibraryImport(Library, EntryPoint = "sharp_gl2_end")] internal static partial int Gl2End(nint handle);
    [LibraryImport(Library, EntryPoint = "sharp_gl3_create")] internal static partial nint Gl3Create();
    [LibraryImport(Library, EntryPoint = "sharp_gl3_destroy")] internal static partial void Gl3Destroy(nint handle);
    [LibraryImport(Library, EntryPoint = "sharp_gl3_begin")] internal static partial int Gl3Begin(nint handle, int width, int height, int x, int y);
    [LibraryImport(Library, EntryPoint = "sharp_gl3_end")] internal static partial int Gl3End(nint handle);
}
