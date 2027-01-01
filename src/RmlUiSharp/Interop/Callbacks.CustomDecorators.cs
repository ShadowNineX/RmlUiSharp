using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using unsafe SetDecoratorElementData = delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nuint, void>, int>;
using unsafe LookupDecoratorResource = delegate* unmanaged[Cdecl]<nint, byte*, nuint, RmlUiSharp.Interop.DecoratorResourceKind, RmlUiSharp.RmlDecoratorInstantiationContext.ResourceData*, int>;
using unsafe ReadDecoratorTextureSize = delegate* unmanaged[Cdecl]<nint, nuint, int*, int*, int>;
using unsafe SubmitDecoratorMesh = delegate* unmanaged[Cdecl]<nint, RmlUiSharp.RmlVertex*, nuint, int*, nuint, byte*, nuint, int>;
using unsafe SubmitTexturedDecoratorMesh = delegate* unmanaged[Cdecl]<nint, RmlUiSharp.RmlVertex*, nuint, int*, nuint, nuint, int>;

namespace RmlUiSharp.Interop;

internal sealed record DecoratorElementData(object Value, Action<object>? OnRelease);

// Matches DecoratorResourceKind in decorator_resources.hpp.
internal enum DecoratorResourceKind : int { Texture = 0, Sprite = 1, SpriteMetadata = 2 }

// Native operations table borrowed only during a resource-aware decorator factory callback.
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct DecoratorManagerOperations // sonda-ignore: cs/unsafe-code
{
    public delegate* unmanaged[Cdecl]<nint, long> Identity;
    public delegate* unmanaged[Cdecl]<nint, byte*, nuint, byte*, nuint, int*, int*, int> TextureDimensions;
}

// Native operations table borrowed only during an opted-in decorator render callback.
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct DecoratorRenderOperations // sonda-ignore: cs/unsafe-code
{
    public delegate* unmanaged[Cdecl]<nint, Matrix4x4*, void> ReadTransform;
    public delegate* unmanaged[Cdecl]<nint, Matrix4x4*, int> SetTransform;
    public delegate* unmanaged[Cdecl]<nint, int, int, int, int, int> IntersectScissor;
    public delegate* unmanaged[Cdecl]<nint, int, float, float, int> Draw;
    public delegate* unmanaged[Cdecl]<nint, int, long, byte*, nuint, byte*, nuint, float, float, int> DrawFileTexture;
    public delegate* unmanaged[Cdecl]<nint, int, long, long, float, float, int> DrawCallbackTexture;
    public delegate* unmanaged[Cdecl]<nint, int, long, float, float, int> DrawShader;
    public delegate* unmanaged[Cdecl]<nint, long*, nuint, int> BeginFilteredLayer;
    public delegate* unmanaged[Cdecl]<nint, int, int> RestoreLayerState;
    public delegate* unmanaged[Cdecl]<nint, int, int> EndLayer;
    public delegate* unmanaged[Cdecl]<nint, void> RecoverFilteredScissor;
}

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static nuint DecoratorCreateCallback => (nuint)(delegate* unmanaged[Cdecl]<long, nint,
        delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int>, int>, long>)&CreateDecorator;
    internal static nuint DecoratorReleaseCallback => (nuint)(delegate* unmanaged[Cdecl]<long, void>)&ReleaseDecorator;
    internal static nuint DecoratorGenerateCallback => (nuint)(delegate* unmanaged[Cdecl]<long, RmlBoxArea, float, float, float, nint,
        SubmitDecoratorMesh, SetDecoratorElementData, int>)&GenerateDecorator;
    internal static nuint DecoratorCreateWithResourcesCallback => (nuint)(delegate* unmanaged[Cdecl]<long, nint,
        delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int>, int>,
        nint, LookupDecoratorResource, DecoratorManagerOperations*, long>)&CreateDecoratorWithResources;
    internal static nuint DecoratorGenerateWithResourcesCallback => (nuint)(delegate* unmanaged[Cdecl]<long, RmlBoxArea, float, float, float,
        nint, SubmitDecoratorMesh, SubmitTexturedDecoratorMesh, ReadDecoratorTextureSize, SetDecoratorElementData, int>)&GenerateDecoratorWithResources;
    internal static nuint DecoratorRenderCallback => (nuint)(delegate* unmanaged[Cdecl]<long, RmlBoxArea, float, float, double, nuint,
        nint, DecoratorRenderOperations*, nuint, void>)&RenderDecorator;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static long CreateDecorator(long factory, nint view,
        delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int>, int> read) =>
        CreateDecoratorCore(factory, view, read, 0, null, null);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static long CreateDecoratorWithResources(long factory, nint view,
        delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int>, int> read, nint resources,
        LookupDecoratorResource lookup, DecoratorManagerOperations* managerOperations) =>
        CreateDecoratorCore(factory, view, read, resources, lookup, managerOperations);

    private static long CreateDecoratorCore(long factory, nint view,
        delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int>, int> read, nint resources,
        LookupDecoratorResource lookup, DecoratorManagerOperations* managerOperations)
    {
        using var scope = Host.EnterCallback();
        try
        {
            using var transfer = new StyleTransfer();
            if (read(view, transfer.Destination, &WriteStyleProperty) == 0) return 0;
            var properties = transfer.Properties.ToDictionary(p => p.Name, StringComparer.Ordinal).AsReadOnly();
            return Host.CreateCustomDecorator(factory, new(properties, Host.RenderManagerSessionIdentity, resources, lookup, managerOperations));
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GenerateDecorator(long token, RmlBoxArea area, float width, float height, float opacity, nint writer,
        SubmitDecoratorMesh add, SetDecoratorElementData setElementData) =>
        GenerateDecoratorCore(token, area, width, height, opacity, writer, add, null, null, setElementData);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GenerateDecoratorWithResources(long token, RmlBoxArea area, float width, float height, float opacity,
        nint writer, SubmitDecoratorMesh add, SubmitTexturedDecoratorMesh addTexture, ReadDecoratorTextureSize textureSize,
        SetDecoratorElementData setElementData) =>
        GenerateDecoratorCore(token, area, width, height, opacity, writer, add, addTexture, textureSize, setElementData);

    private static int GenerateDecoratorCore(long token, RmlBoxArea area, float width, float height, float opacity,
        nint writer, SubmitDecoratorMesh add, SubmitTexturedDecoratorMesh addTexture, ReadDecoratorTextureSize textureSize,
        SetDecoratorElementData setElementData)
    {
        using var scope = Host.EnterCallback();
        try
        {
            uint initialFailure = Host.CallbackFailureVersion;
            var instance = Host.GetCustomDecorator(token);
            instance.Decorator.GenerateGeometry(new(area, new(width, height), opacity, writer, add,
                setElementData, addTexture == null ? null : instance.Owner, addTexture, textureSize));
            if (initialFailure != Host.CallbackFailureVersion) return 0;
            return instance.Decorator is RmlCustomDecoratorExtensions.RenderedDecorator ? 2 : 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void RenderDecorator(long token, RmlBoxArea area, float width, float height, double elapsedTime, nuint meshCount,
        nint writer, DecoratorRenderOperations* operations, nuint elementData)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var decorator = (RmlCustomDecoratorExtensions.RenderedDecorator)Host.GetCustomDecorator(token).Decorator;
            object? data = elementData == 0 ? null : ((DecoratorElementData)GCHandle.FromIntPtr((nint)elementData).Target!).Value;
            decorator.Draw(new(area, new(width, height), elapsedTime, checked((int)meshCount), writer, operations, Host, data));
        }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    internal static void ReleaseDecoratorElementData(nuint elementData)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var handle = GCHandle.FromIntPtr((nint)elementData);
            var data = (DecoratorElementData)handle.Target!;
            handle.Free();
            data.OnRelease?.Invoke(data.Value);
        }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseDecorator(long token)
    {
        using var scope = Host.EnterCallback();
        try { Host.ReleaseCustomDecorator(token); }
        catch (Exception ex) { Host.Capture(ex); }
    }
}
