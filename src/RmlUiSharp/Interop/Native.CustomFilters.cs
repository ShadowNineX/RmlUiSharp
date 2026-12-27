using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_register_filter_instancer", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterFilterInstancer(string name, long token, nuint properties, nuint count,
        RmlShorthandType shorthand, nuint create, nuint release, nuint compile, nuint overflow);
}
