using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

// Native borrows the pixel span for creation and the output pointers for the duration of a call.
internal static unsafe partial class Native // sonda-ignore: cs/unsafe-code
{
    [LibraryImport(Library, EntryPoint = "rml_make_pixel_callback_texture", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long MakePixelCallbackTexture(string context, long manager, byte* pixels, nuint length, int width, int height);

    [LibraryImport(Library, EntryPoint = "rml_make_factory_callback_texture", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long MakeFactoryCallbackTexture(string context, long manager, int renderer, nint state,
        delegate* unmanaged[Cdecl]<nint, int*, int*, nuint> generate, delegate* unmanaged[Cdecl]<nint, void> drop, out int accepted);

    [LibraryImport(Library, EntryPoint = "rml_make_context_callback_texture", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long MakeContextCallbackTexture(string context, long manager, int renderer, nint state,
        delegate* unmanaged[Cdecl]<nint, int, int, int*, int*, nuint> generate, delegate* unmanaged[Cdecl]<nint, void> drop, out int accepted);

    [LibraryImport(Library, EntryPoint = "rml_callback_texture_dimensions", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long CallbackTextureDimensions(string context, long manager, long texture, out int width, out int height);

    [LibraryImport(Library, EntryPoint = "rml_release_callback_texture")]
    internal static partial long ReleaseCallbackTexture(long manager, long texture);
}
