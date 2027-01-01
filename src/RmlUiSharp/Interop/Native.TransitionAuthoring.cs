using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct TransitionAuthoringEntry(int PropertyId, float Duration, float Delay,
        float ReverseAdjustmentFactor, int Incoming, int Outgoing);

    [LibraryImport(Library, EntryPoint = "rml_create_transition_property")]
    internal static partial long CreateTransitionProperty(RmlComputedTransitionMode mode,
        ReadOnlySpan<TransitionAuthoringEntry> entries, nuint count, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_create_transition_property_with_tweens")]
    internal static partial long CreateTransitionPropertyWithTweens(RmlComputedTransitionMode mode,
        ReadOnlySpan<TransitionAuthoringEntry> entries, nuint count, ReadOnlySpan<nuint> callbacks, nuint callbackCount,
        nuint destination);
}
