using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace RmlUiSharp.Interop;

// Native list handles and copy callbacks are borrowed only during synchronous variant transfers.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct BoxShadowData(RmlColor Color, RmlNumericValue OffsetX, RmlNumericValue OffsetY,
        RmlNumericValue BlurRadius, RmlNumericValue SpreadDistance, int Inset)
    {
        internal BoxShadowData(RmlBoxShadow shadow) : this(shadow.PremultipliedColor, shadow.OffsetX, shadow.OffsetY,
            shadow.BlurRadius, shadow.SpreadDistance, shadow.IsInset ? 1 : 0) { }

        internal RmlBoxShadow Read() => new(Color, OffsetX, OffsetY, BlurRadius, SpreadDistance, Inset != 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TransitionSnapshotData
    {
        public int Id;
        public float Duration, Delay, ReverseAdjustmentFactor;
        private fixed byte _tween[64];

        public RmlComputedTransition Read()
        {
            fixed (byte* tween = _tween)
                return new((RmlPropertyId)Id, Duration, Delay, ReadComputedTween(Utf8(tween)), ReverseAdjustmentFactor);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AnimationSnapshotData
    {
        public byte* Name;
        public nuint NameLength;
        public byte* Tween;
        public float Duration, Delay;
        public int Iterations, Alternate, Paused;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AnimationSnapshotSink
    {
        public nint Destination;
        public delegate* unmanaged[Cdecl]<nint, AnimationSnapshotData*, int> Append;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StyleEffectDeclarationData
    {
        public byte* Type;
        public nint Arguments;
        public delegate* unmanaged[Cdecl]<nint, nuint, nuint, nuint, delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int>,
            Native.PropertyIds*, Native.LocalShorthandIds*, int> ReadArguments;
        public int PaintArea, NamedReference;

        public readonly RmlLocalPropertySnapshot SnapshotArguments()
        {
            using var properties = new StyleTransfer();
            using var custom = new StyleTransfer();
            using var shorthands = new StyleTransfer();
            Native.PropertyIds ids = default;
            Native.LocalShorthandIds shorthandIds = default;
            if (ReadArguments(Arguments, properties.Destination, custom.Destination, shorthands.Destination,
                &WriteStyleProperty, &ids, &shorthandIds) == 0)
                throw new RmlException("Could not copy native effect arguments.");
            return RmlLocalPropertyDictionary.ReadSnapshot(properties, custom, shorthands, ids, shorthandIds);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StyleEffectSnapshotSink
    {
        public nint Destination;
        public delegate* unmanaged[Cdecl]<nint, StyleEffectDeclarationData*, int> Append;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int AppendDecoratorDeclaration(nint destination, StyleEffectDeclarationData* data)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var list = GCHandle<List<RmlDecoratorDeclaration>>.FromIntPtr(destination).Target!;
            RmlBoxArea? area = data->PaintArea switch
            {
                >= (int)RmlBoxArea.Border and <= (int)RmlBoxArea.Content => (RmlBoxArea)data->PaintArea,
                -1 => null,
                _ => throw new RmlException("Invalid native decorator paint area.")
            };
            list.Add(new(Utf8(data->Type), data->NamedReference != 0, area, data->SnapshotArguments()));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int AppendFilterDeclaration(nint destination, StyleEffectDeclarationData* data)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var list = GCHandle<List<RmlFilterDeclaration>>.FromIntPtr(destination).Target!;
            list.Add(new(Utf8(data->Type), data->SnapshotArguments()));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    private static readonly UTF8Encoding AnimationSnapshotEncoding = new(false, true);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int AppendAuthoredAnimation(nint destination, AnimationSnapshotData* data)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var animations = GCHandle<List<RmlComputedAnimation>>.FromIntPtr(destination).Target!;
            var name = AnimationSnapshotEncoding.GetString(new ReadOnlySpan<byte>(data->Name, checked((int)data->NameLength)));
            animations.Add(new(name, data->Duration, data->Delay, ReadComputedTween(Utf8(data->Tween)), data->Iterations,
                data->Alternate != 0, data->Paused != 0));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    private partial struct VariantData
    {
        public readonly object? ReadStyleValue() => Type switch
        {
            'T' => ReadTransitions(),
            'A' => ReadAnimations(),
            'D' when CopyItems != null => ReadEffectDeclarations<RmlDecoratorDeclaration>(&AppendDecoratorDeclaration),
            'F' when CopyItems != null => ReadEffectDeclarations<RmlFilterDeclaration>(&AppendFilterDeclaration),
            _ => Read()
        };

        private readonly IReadOnlyList<T> ReadEffectDeclarations<T>(
            delegate* unmanaged[Cdecl]<nint, StyleEffectDeclarationData*, int> append)
        {
            if (ItemCount == 0) return Array.Empty<T>();
            var declarations = new List<T>(checked((int)ItemCount));
            using var handle = new GCHandle<List<T>>(declarations);
            var sink = new StyleEffectSnapshotSink { Destination = GCHandle<List<T>>.ToIntPtr(handle), Append = append };
            if (CopyItems(Items, &sink, ItemCount) == 0)
                throw new RmlException("Could not copy the native effect declarations.");
            return declarations.AsReadOnly();
        }

        private readonly IReadOnlyList<RmlComputedAnimation> ReadAnimations()
        {
            if (ItemCount == 0) return Array.Empty<RmlComputedAnimation>();
            var animations = new List<RmlComputedAnimation>(checked((int)ItemCount));
            using var handle = new GCHandle<List<RmlComputedAnimation>>(animations);
            var sink = new AnimationSnapshotSink
            {
                Destination = GCHandle<List<RmlComputedAnimation>>.ToIntPtr(handle),
                Append = &AppendAuthoredAnimation
            };
            if (CopyItems == null || CopyItems(Items, &sink, ItemCount) == 0)
                throw new InvalidOperationException("Could not copy the native animation list.");
            return animations.AsReadOnly();
        }

        private readonly RmlComputedTransitionList ReadTransitions()
        {
            var data = ReadItems<TransitionSnapshotData>();
            var transitions = new RmlComputedTransition[data.Length];
            for (var i = 0; i < data.Length; ++i)
                transitions[i] = data[i].Read();
            return new((RmlComputedTransitionMode)Integer, Array.AsReadOnly(transitions));
        }

        public readonly RmlColorStopList ReadColorStops() => new(ReadItems<RmlStyleColorStop>());

        public readonly RmlBoxShadowList ReadBoxShadows()
        {
            var data = ReadItems<BoxShadowData>();
            var shadows = new RmlBoxShadow[data.Length];
            for (int i = 0; i < data.Length; ++i)
                shadows[i] = data[i].Read();
            return new(shadows);
        }

        private readonly T[] ReadItems<T>() where T : unmanaged
        {
            var result = new T[checked((int)ItemCount)];
            if (result.Length == 0) return result;
            fixed (T* pointer = result)
            {
                if (CopyItems == null || CopyItems(Items, pointer, ItemCount) == 0)
                    throw new InvalidOperationException("Could not copy the native variant list.");
            }
            return result;
        }
    }

    private static int SendBoxShadows(RmlBoxShadowList list, VariantData item, nint destination,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int> assign) =>
        SendVariantItems<BoxShadowData>(CopyBoxShadowData(list), item, destination, assign);

    private static BoxShadowData[] CopyBoxShadowData(RmlBoxShadowList list)
    {
        var data = new BoxShadowData[list.Count];
        for (int i = 0; i < data.Length; ++i)
            data[i] = new(list[i]);
        return data;
    }

    private static int SendVariantItems<T>(ReadOnlySpan<T> span, VariantData item, nint destination,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int> assign) where T : unmanaged
    {
        fixed (T* pointer = span)
        {
            item.Items = pointer;
            item.ItemCount = (nuint)span.Length;
            return assign(destination, &item);
        }
    }
}
