using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_compile_manager_shader", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long CompileManagerShader(string context, long manager, string name, nuint parameters);

    [LibraryImport(Library, EntryPoint = "rml_release_manager_shader")]
    internal static partial long ReleaseManagerShader(long manager, long shader);

    [LibraryImport(Library, EntryPoint = "rml_draw_decorator_texture_with_shader")]
    // Both UTF-8 byte spans are pinned by the caller for this synchronous draw.
    internal static unsafe partial int DrawDecoratorTextureWithShader(nint writer, int index, long shader, long manager, // sonda-ignore: cs/unsafe-code
        long texture, byte* source, nuint sourceLength, byte* definition, nuint definitionLength, float x, float y);
}
