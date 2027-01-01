using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct ElementRenderStateData
{
    public int ViewportWidth, ViewportHeight;
    public int HasScissor, X, Y, Width, Height;
    public int HasClipMask;
    public Matrix4x4 Transform;
    public nuint TopLayer, NextLayer;

    public readonly RmlElementRenderState Snapshot() => new(new(ViewportWidth, ViewportHeight),
        HasScissor != 0 ? new RmlClip(X, Y, Width, Height) : null, Transform, HasClipMask != 0)
    {
        TopLayer = new(TopLayer),
        NextLayer = new(NextLayer)
    };
}

[StructLayout(LayoutKind.Sequential)]
internal readonly struct RetainedMaskData(long manager, long geometry, RmlClipMaskOperation operation,
    Vector2 offset, Matrix4x4? transform)
{
    public readonly long Manager = manager, Geometry = geometry;
    public readonly int Operation = (int)operation, HasTransform = transform.HasValue ? 1 : 0;
    public readonly Vector2 Offset = offset;
    public readonly Matrix4x4 Transform = transform.GetValueOrDefault();
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ElementClipMaskData // sonda-ignore: cs/unsafe-code
{
    public RmlClipMaskOperation Operation;
    public int HasTransform;
    public Vector2 Offset;
    public Matrix4x4 Transform;
    public RmlVertex* Vertices;
    public nuint VertexCount;
    public int* Indices;
    public nuint IndexCount;

    public readonly RmlElementClipMaskSnapshot Snapshot() => new(Operation, Offset, HasTransform != 0 ? Transform : null,
        new(new ReadOnlySpan<RmlVertex>(Vertices, checked((int)VertexCount)).ToArray(),
            new ReadOnlySpan<int>(Indices, checked((int)IndexCount)).ToArray()));
}

// Matches ElementMeshWriter::DrawingStateFinish.
internal enum DrawingStateFinish { Rollback, Commit, Reassert }

// Borrowed native function table. Only held by the render callback's ref struct.
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ElementRenderOperations // sonda-ignore: cs/unsafe-code
{
    public delegate* unmanaged[Cdecl]<nint, ElementRenderStateData*, int> ReadState;
    public delegate* unmanaged[Cdecl]<nint, int, int, int, int, int> IntersectScissor;
    public delegate* unmanaged[Cdecl]<nint, Matrix4x4*, int> SetTransform;
    public delegate* unmanaged[Cdecl]<nint, int> ResetState;
    public delegate* unmanaged[Cdecl]<nint, int, int, int> ApplyElementClip;
    public delegate* unmanaged[Cdecl]<nint, int, int> ApplyElementTransform;
    public delegate* unmanaged[Cdecl]<nint, long*, nuint, int, int, int> BeginLayer;
    public delegate* unmanaged[Cdecl]<nint, int, int> RestoreLayerState;
    public delegate* unmanaged[Cdecl]<nint, int, int> EndLayer;
    public delegate* unmanaged[Cdecl]<nint, long, ulong, RmlVertex*, nuint, int*, nuint, byte*, nuint, int> DrawShader;
    public delegate* unmanaged[Cdecl]<nint, long, long, ulong, RmlVertex*, nuint, int*, nuint, int> DrawCallbackTexture;
    public delegate* unmanaged[Cdecl]<nint, int, int, int, int, int, int> ReplaceScissor;
    public delegate* unmanaged[Cdecl]<nint, int, RmlVertex*, nuint, int*, nuint, float, float, Matrix4x4*, int> ApplyMask;
    public delegate* unmanaged[Cdecl]<nint, int> DisableMask;
    public delegate* unmanaged[Cdecl]<nint, long, long> CaptureLayerTexture;
    public delegate* unmanaged[Cdecl]<nint, int> CaptureMask;
    public delegate* unmanaged[Cdecl]<nint, long, long, long, long, long, byte*, nuint, byte*, nuint, float, float, int> DrawManagerGeometry;
    public delegate* unmanaged[Cdecl]<nint, long*, nuint, int, int, int, int, int, int> BeginBackdrop;
    public delegate* unmanaged[Cdecl]<nint, int> DrawBackdrop;
    public delegate* unmanaged[Cdecl]<nint, long, long, int, float, float, int> SetGeometryMask;
    public delegate* unmanaged[Cdecl]<nint, RetainedMaskData*, nuint, int> SetGeometryMasks;
    public delegate* unmanaged[Cdecl]<nint, long*, nuint, int> FilterCurrentLayer;
    public delegate* unmanaged[Cdecl]<nint, int> BeginStateScope;
    public delegate* unmanaged[Cdecl]<nint, int> EndStateScope;
    public delegate* unmanaged[Cdecl]<nint, nuint, ElementClipMaskData*, int> ReadActiveClipMask;
    public delegate* unmanaged[Cdecl]<nint, int, int, long*, nuint, int, int> CompositeLayers;
    public delegate* unmanaged[Cdecl]<nint, long, int, int> ApplyTargetClip;
    public delegate* unmanaged[Cdecl]<nint, long, int> ApplyTargetTransform;
    public delegate* unmanaged[Cdecl]<nint, byte*, nuint, byte*, nuint, int, int, int, byte*, nuint, int, int, float,
        float, float, RmlColor*, float, int, int*, int> DrawText;
    public delegate* unmanaged[Cdecl]<nint, long, int, RmlClip*, nint,
        delegate* unmanaged[Cdecl]<nint, ElementClipMaskData*, int>, int> QueryTargetClip;
    public delegate* unmanaged[Cdecl]<nint, long, int> CaptureDrawingState;
    public delegate* unmanaged[Cdecl]<nint, long, int> ApplyDrawingState;
    public delegate* unmanaged[Cdecl]<nint, DrawingStateFinish, int> FinishDrawingStateApply;
}

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    private enum ElementNotification
    {
        Update, Layout, Resize, DpRatioChange, StyleSheetChange, AttributesChanged,
        PropertiesChanged, PseudoClassChanged, ChildAdded, ChildRemoved, DefaultActionPolicy, GetInnerMarkup, SetInnerMarkup
    }

    private enum ElementMarkupResult { UseNative, Handled }

    [StructLayout(LayoutKind.Sequential)]
    private struct ElementMarkupRead
    {
        internal nint Destination;
        internal delegate* unmanaged[Cdecl]<nint, byte*, nuint, int> Write;
        internal ElementMarkupResult* Result;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ElementMarkupWrite
    {
        internal byte* Text;
        internal nuint Length;
        internal ElementMarkupResult* Result;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ElementDefaultActionData
    {
        public EventData* Event;
        public int* RunBase;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ElementPseudoClassData
    {
        public byte* Name;
        public int Enabled;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ElementChildData
    {
        public byte* Tag;
        public byte* Id;
        public int Depth;

        public readonly RmlElementChildChange Snapshot() => new(Utf8(Tag), Utf8(Id), Depth);
    }

    internal static nuint ElementCreateCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<long, byte*, byte*, byte*, VariantData*, nuint, int*, long>)&CreateElementInstance;
    internal static nuint ElementReleaseCallback => (nuint)(delegate* unmanaged[Cdecl]<long, void>)&ReleaseElementInstance;
    internal static nuint ElementNotifyCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<long, ElementNotification, void*, nuint, void>)&NotifyElementInstance;
    internal static nuint ElementIntrinsicCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<long, float*, float*, float*, int>)&ElementIntrinsicDimensions;
    internal static nuint ElementBaselineCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<long, float*, int>)&ElementBaseline;
    internal static nuint ElementHitTestCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<long, float, float, float, float, int>)&ElementHitTest;
    internal static nuint ElementDefaultActionCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<long, EventData*, void>)&ElementDefaultAction;
    internal static nuint ElementRenderCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<long, float, float, nint,
            delegate* unmanaged[Cdecl]<nint, ulong, RmlVertex*, nuint, int*, nuint, byte*, nuint, int>, ElementRenderOperations*, void>)&RenderElementInstance;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void RenderElementInstance(long token, float width, float height, nint writer,
        delegate* unmanaged[Cdecl]<nint, ulong, RmlVertex*, nuint, int*, nuint, byte*, nuint, int> draw,
        ElementRenderOperations* operations)
    {
        using var scope = Host.EnterCallback();
        try { Host.GetCustomElement(token).OnRender(new(Host, new(width, height), writer, draw, operations)); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static long CreateElementInstance(long factory, byte* tag, byte* parent, byte* parentId,
        VariantData* attributes, nuint count, int* features)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var token = Host.CreateCustomElement(factory, new(Utf8(tag), parent is null ? null : Utf8(parent),
                parentId is null ? null : Utf8(parentId), SnapshotDictionary(attributes, count)), out var enabled);
            *features = (int)enabled;
            return token;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseElementInstance(long token)
    {
        using var scope = Host.EnterCallback();
        try { Host.ReleaseCustomElement(token); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void NotifyElementInstance(long token, ElementNotification kind, void* values, nuint count)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var element = Host.GetCustomElement(token);
            switch (kind)
            {
                case ElementNotification.Update: element.OnUpdate(); break;
                case ElementNotification.Layout: element.OnLayout(); break;
                case ElementNotification.Resize: element.OnResize(); break;
                case ElementNotification.DpRatioChange: element.OnDpRatioChange(); break;
                case ElementNotification.StyleSheetChange: element.OnStyleSheetChange(); break;
                case ElementNotification.AttributesChanged: element.OnAttributesChanged(SnapshotDictionary((VariantData*)values, count)); break;
                case ElementNotification.PropertiesChanged: element.OnPropertiesChanged(new(values, checked((int)count))); break;
                case ElementNotification.PseudoClassChanged:
                    var pseudo = (ElementPseudoClassData*)values;
                    element.OnPseudoClassChanged(Utf8(pseudo->Name), pseudo->Enabled != 0);
                    break;
                case ElementNotification.ChildAdded: element.OnChildAdded(((ElementChildData*)values)->Snapshot()); break;
                case ElementNotification.ChildRemoved: element.OnChildRemoved(((ElementChildData*)values)->Snapshot()); break;
                case ElementNotification.DefaultActionPolicy:
                    var decision = (ElementDefaultActionData*)values;
                    if (element is IRmlDefaultActionPolicy policy && !policy.ShouldRunBaseDefaultAction(Snapshot(decision->Event)))
                        *decision->RunBase = 0;
                    break;
                case ElementNotification.GetInnerMarkup:
                    ReadElementInnerMarkup((IRmlCustomElementMarkup)element, (ElementMarkupRead*)values);
                    break;
                case ElementNotification.SetInnerMarkup:
                    var write = (ElementMarkupWrite*)values;
                    *write->Result = ((IRmlCustomElementMarkup)element).TrySetInnerRml(DecodeXml(write->Text, write->Length))
                        ? ElementMarkupResult.Handled : ElementMarkupResult.UseNative;
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
        catch (Exception ex) { Host.Capture(ex); }
    }

    private static void ReadElementInnerMarkup(IRmlCustomElementMarkup element, ElementMarkupRead* read)
    {
        if (element.GetInnerRml() is not { } markup)
        {
            *read->Result = ElementMarkupResult.UseNative;
            return;
        }

        var buffer = XmlUtf8.GetBytes(RmlUi.Text(markup));
        fixed (byte* bytes = buffer)
        {
            if (read->Write(read->Destination, bytes, (nuint)buffer.Length) == 0)
                throw new RmlException("Could not copy the custom element's inner markup.");
        }
        *read->Result = ElementMarkupResult.Handled;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ElementIntrinsicDimensions(long token, float* width, float* height, float* ratio)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (Host.GetCustomElement(token).GetIntrinsicDimensions() is not { } dimensions) return 0;
            dimensions.Validate();
            *width = dimensions.Size.X;
            *height = dimensions.Size.Y;
            *ratio = dimensions.Ratio;
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ElementBaseline(long token, float* baseline)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (Host.GetCustomElement(token).GetBaseline() is not { } value) return 0;
            if (!float.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(baseline), "The custom element baseline must be finite.");
            *baseline = value;
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ElementHitTest(long token, float x, float y, float width, float height)
    {
        using var scope = Host.EnterCallback();
        try
        {
            return Host.GetCustomElement(token).IsPointWithinElement(new(new(x, y), new(width, height))) switch
            {
                true => 1,
                false => -1,
                null => 0
            };
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
            // A failed shape test must not make the rectangular bounds eligible for input.
            return -1;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ElementDefaultAction(long token, EventData* data)
    {
        using var scope = Host.EnterCallback();
        try { Host.GetCustomElement(token).OnDefaultAction(Snapshot(data)); }
        catch (Exception ex) { Host.Capture(ex); }
    }
}
