using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using FilterDictionary = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static nuint FilterCreateCallback => (nuint)(delegate* unmanaged[Cdecl]<long, nint,
        delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int>, int>, long>)&CreateFilter;
    internal static nuint FilterReleaseCallback => (nuint)(delegate* unmanaged[Cdecl]<long, void>)&ReleaseCustomFilter;
    internal static nuint FilterCompileCallback => (nuint)(delegate* unmanaged[Cdecl]<long, float, float, nint,
        delegate* unmanaged[Cdecl]<nint, float, RmlUnit, float, float>, nint,
        delegate* unmanaged[Cdecl]<nint, byte*, nuint, RmlFilterParameters*, nint,
            delegate* unmanaged[Cdecl]<nint, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, int>, int>,
        int>)&CompileCustomFilter;
    internal static nuint FilterOverflowCallback => (nuint)(delegate* unmanaged[Cdecl]<long, float, float, nint,
        delegate* unmanaged[Cdecl]<nint, float, RmlUnit, float, float>, RmlFilterInsets*, int>)&CustomFilterOverflow;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static long CreateFilter(long factory, nint view,
        delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int>, int> read)
    {
        using var scope = Host.EnterCallback();
        try
        {
            using var transfer = new StyleTransfer();
            if (read(view, transfer.Destination, &WriteStyleProperty) == 0) return 0;
            return Host.CreateCustomFilter(factory, transfer.Properties.ToDictionary(p => p.Name, StringComparer.Ordinal).AsReadOnly());
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int CompileCustomFilter(long token, float width, float height, nint element,
        delegate* unmanaged[Cdecl]<nint, float, RmlUnit, float, float> resolve, nint request,
        delegate* unmanaged[Cdecl]<nint, byte*, nuint, RmlFilterParameters*, nint,
            delegate* unmanaged[Cdecl]<nint, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, int>, int> set)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var plan = Host.GetCustomFilter(token).Compile(new(new(width, height), element, resolve));
            if (plan is null) return 0;
            var bytes = Encoding.UTF8.GetBytes(RmlUi.Name(plan.RendererName));
            if (plan.NamedParameters is { } named)
            {
                using var source = new GCHandle<FilterDictionary>(named);
                fixed (byte* ptr = bytes)
                    return CheckFilterRequest(set(request, ptr, (nuint)bytes.Length, null,
                        GCHandle<FilterDictionary>.ToIntPtr(source), &ReadDictionary), plan);
            }
            var p = plan.Parameters;
            if (!float.IsFinite(p.Value) || !float.IsFinite(p.Sigma) || !float.IsFinite(p.Offset.X) || !float.IsFinite(p.Offset.Y) || p.Sigma < 0)
                throw new ArgumentOutOfRangeException(nameof(plan), "Invalid renderer filter parameters.");
            fixed (byte* ptr = bytes) return CheckFilterRequest(set(request, ptr, (nuint)bytes.Length, &p, 0, null), plan);
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    private static int CheckFilterRequest(int status, RmlCustomFilterPlan plan)
    {
        if (status < 0)
            throw new ArgumentOutOfRangeException(nameof(plan), $"Invalid built-in parameters for renderer filter '{plan.RendererName}'.");
        return status;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int CustomFilterOverflow(long token, float width, float height, nint element,
        delegate* unmanaged[Cdecl]<nint, float, RmlUnit, float, float> resolve, RmlFilterInsets* output)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var insets = Host.GetCustomFilter(token).ExtendInkOverflow(new(new(width, height), element, resolve));
            insets.Validate();
            *output = insets;
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseCustomFilter(long token)
    {
        using var scope = Host.EnterCallback();
        try { Host.ReleaseCustomFilter(token); }
        catch (Exception ex) { Host.Capture(ex); }
    }
}
