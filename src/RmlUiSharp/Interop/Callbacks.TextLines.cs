using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace RmlUiSharp.Interop;

// Each visitor copies its borrowed UTF-8 bytes before returning to the synchronous native call.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    private sealed class GeneratedLineTransfer
    {
        public RmlGeneratedTextLine? Value { get; set; }
    }

    internal static RmlGeneratedTextLine GenerateElementTextLine(RmlUi ui, long id, int offset, float maximumWidth,
        float rightSpacing, byte flags)
    {
        var target = new GeneratedLineTransfer();
        using var handle = new GCHandle<GeneratedLineTransfer>(target);
        var destination = (nuint)GCHandle<GeneratedLineTransfer>.ToIntPtr(handle);
        var visitor = (nuint)(delegate* unmanaged[Cdecl]<nint, byte*, nuint, int, float, int>)&WriteGeneratedTextLine;
        var reachedEnd = ui.Check(Native.GenerateTextLine(id, offset, maximumWidth, rightSpacing, flags, destination, visitor)) != 0;
        var result = target.Value ?? throw new InvalidOperationException("The generated text line did not return a value.");
        return result with { ReachedEnd = reachedEnd };
    }

    internal static IReadOnlyList<RmlTextLine> ElementTextLinesSnapshot(RmlUi ui, long id)
    {
        var target = new List<RmlTextLine>();
        using var handle = new GCHandle<List<RmlTextLine>>(target);
        var destination = (nuint)GCHandle<List<RmlTextLine>>.ToIntPtr(handle);
        var visitor = (nuint)(delegate* unmanaged[Cdecl]<nint, byte*, nuint, float, float, int, int>)&WriteTextLine;
        ui.Check(Native.SnapshotTextLines(id, destination, visitor));
        return target.AsReadOnly();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteGeneratedTextLine(nint destination, byte* text, nuint length, int consumed, float width)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var target = GCHandle<GeneratedLineTransfer>.FromIntPtr(destination).Target!;
            var value = Encoding.UTF8.GetString(new ReadOnlySpan<byte>(text, checked((int)length)));
            target.Value = new(value, consumed, width, false);
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteTextLine(nint destination, byte* text, nuint length, float x, float y, int width)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var target = GCHandle<List<RmlTextLine>>.FromIntPtr(destination).Target!;
            var value = Encoding.UTF8.GetString(new ReadOnlySpan<byte>(text, checked((int)length)));
            target.Add(new(value, new(x, y), width));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }
}
