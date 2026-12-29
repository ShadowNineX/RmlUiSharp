using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct AnimationAuthoringEntry(int NameOffset, int NameLength, float Duration, float Delay,
        int Iterations, int Incoming, int Outgoing, int Alternate, int Paused);

    [LibraryImport(Library, EntryPoint = "rml_create_animation_property")]
    internal static partial long CreateAnimationProperty(ReadOnlySpan<AnimationAuthoringEntry> entries, nuint count,
        ReadOnlySpan<byte> names, nuint namesSize, nuint destination);
}
