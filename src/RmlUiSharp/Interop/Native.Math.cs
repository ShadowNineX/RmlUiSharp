using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_random_real")]
    internal static partial float MathRandomReal(float maximum);

    [LibraryImport(Library, EntryPoint = "rml_random_integer")]
    internal static partial int MathRandomInteger(int maximum);

    [LibraryImport(Library, EntryPoint = "rml_random_bool")]
    internal static partial byte MathRandomBool();
}
