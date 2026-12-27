using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct EffectPropertyDescriptor(nint Name, nint Value, nint Parser, nint Parameters);
    [LibraryImport(Library, EntryPoint = "rml_register_decorator_instancer", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterDecoratorInstancer(string name, long token, nuint properties, nuint count,
        RmlShorthandType shorthand, nuint create, nuint release, nuint generate);
}
