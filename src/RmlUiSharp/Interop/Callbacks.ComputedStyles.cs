using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    // RmlUi sends borrowed UTF-8 strings and operands only during these synchronous transfers.
    private class TransformPrimitiveTransfer
    {
        internal List<RmlComputedTransformPrimitive> Transform { get; } = [];
    }

    private sealed class ComputedMotionTransfer : TransformPrimitiveTransfer
    {
        internal List<RmlComputedAnimation> Animations { get; } = [];
        internal List<RmlComputedTransition> Transitions { get; } = [];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ComputedAnimationData
    {
        public byte* Name, Tween;
        public float Duration, Delay;
        public int Iterations, Alternate, Paused;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ComputedTransitionData
    {
        public byte* Tween;
        public float Duration, Delay, ReverseAdjustmentFactor;
        public int Id;
    }

    internal static (IReadOnlyList<RmlComputedAnimation> Animations, RmlComputedTransitionList Transitions, IReadOnlyList<RmlComputedTransformPrimitive> Transform)
        SnapshotComputedMotion(RmlUi ui, long element)
    {
        var transfer = new ComputedMotionTransfer();
        using var handle = new GCHandle<TransformPrimitiveTransfer>(transfer);
        var mode = (RmlComputedTransitionMode)ui.Check(Native.ComputedStyleMotion(element, (nuint)GCHandle<TransformPrimitiveTransfer>.ToIntPtr(handle),
            (nuint)(delegate* unmanaged[Cdecl]<nint, ComputedAnimationData*, int>)&WriteComputedAnimation,
            (nuint)(delegate* unmanaged[Cdecl]<nint, ComputedTransitionData*, int>)&WriteComputedTransition,
            WriteTransformCallback));
        return (transfer.Animations.AsReadOnly(), new(mode, transfer.Transitions.AsReadOnly()), transfer.Transform.AsReadOnly());
    }

    private static nuint WriteTransformCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<nint, RmlTransformPrimitiveKind, RmlNumericValue*, int, int>)&WriteTransform;

    internal static bool TrySnapshotParsedTransform(RmlUi ui, long property,
        [NotNullWhen(true)] out IReadOnlyList<RmlComputedTransformPrimitive>? transform)
    {
        var transfer = new TransformPrimitiveTransfer();
        using var handle = new GCHandle<TransformPrimitiveTransfer>(transfer);
        var result = ui.Check(Native.ParsedPropertyTransform(property, (nuint)GCHandle<TransformPrimitiveTransfer>.ToIntPtr(handle),
            WriteTransformCallback));
        transform = result == 0 ? null : transfer.Transform.AsReadOnly();
        return transform is not null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteComputedAnimation(nint destination, ComputedAnimationData* data)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var transfer = (ComputedMotionTransfer)GCHandle<TransformPrimitiveTransfer>.FromIntPtr(destination).Target!;
            transfer.Animations.Add(new(Utf8(data->Name), data->Duration, data->Delay, ReadComputedTween(Utf8(data->Tween)),
                data->Iterations, data->Alternate != 0, data->Paused != 0));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteComputedTransition(nint destination, ComputedTransitionData* data)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var transfer = (ComputedMotionTransfer)GCHandle<TransformPrimitiveTransfer>.FromIntPtr(destination).Target!;
            transfer.Transitions.Add(new((RmlPropertyId)data->Id, data->Duration, data->Delay, ReadComputedTween(Utf8(data->Tween)),
                data->ReverseAdjustmentFactor));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteTransform(nint destination, RmlTransformPrimitiveKind kind, RmlNumericValue* values, int count)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var transfer = GCHandle<TransformPrimitiveTransfer>.FromIntPtr(destination).Target!;
            var operands = new ReadOnlySpan<RmlNumericValue>(values, count);
            transfer.Transform.Add(kind == RmlTransformPrimitiveKind.DecomposedMatrix4
                ? new(kind, [], Decompose(operands))
                : new(kind, Array.AsReadOnly(operands.ToArray())));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    private static RmlDecomposedTransform Decompose(ReadOnlySpan<RmlNumericValue> x) => new(
        new(x[0].Number, x[1].Number, x[2].Number, x[3].Number), new(x[4].Number, x[5].Number, x[6].Number, x[7].Number),
        new(x[8].Number, x[9].Number, x[10].Number), new(x[11].Number, x[12].Number, x[13].Number), new(x[14].Number, x[15].Number, x[16].Number));

    private static RmlComputedTween ReadComputedTween(string name)
    {
        if (name == "none") return new(name, default(RmlTween));
        var terms = name.Split('-');
        if (!Enum.TryParse<RmlTweenCurve>(terms[0], true, out var first) || !Enum.IsDefined(first)) return new(name, null);
        RmlTween? tween = terms switch
        {
            [_, "in"] => new RmlTween(first, RmlTweenDirection.In),
            [_, "out"] => new RmlTween(first, RmlTweenDirection.Out),
            [_, "in", "out"] => new RmlTween(first, RmlTweenDirection.InOut),
            [_, "in", var ending, "out"] when Enum.TryParse<RmlTweenCurve>(ending, true, out var second) && Enum.IsDefined(second)
                => new RmlTween(first, second),
            _ => null
        };
        return new(name, tween);
    }
}
