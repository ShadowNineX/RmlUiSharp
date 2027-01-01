using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_model_bind_event", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBindEvent(long id, string name, long token);

    [LibraryImport(Library, EntryPoint = "rml_model_register_transform", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelRegisterTransform(long id, string name, long token);

    [LibraryImport(Library, EntryPoint = "rml_model_invoke_transform", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelInvokeTransform(long id, string name, nuint transfer, nuint read, nuint write);

    [LibraryImport(Library, EntryPoint = "rml_registry_register_transform", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegistryRegisterTransform(long id, string name, long token);

    [LibraryImport(Library, EntryPoint = "rml_registry_invoke_transform", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegistryInvokeTransform(long id, string name, nuint transfer, nuint read, nuint write);
}
