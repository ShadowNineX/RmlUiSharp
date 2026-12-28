using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    private sealed class ExpandedStringTransfer
    {
        public List<string> Values { get; } = [];
        public ExceptionDispatchInfo? Error { get; set; }
    }

    internal static IReadOnlyList<string> ExpandString(ReadOnlySpan<byte> text, byte delimiter, byte quote,
        byte unquote, bool ignoreRepeatedDelimiters)
    {
        var target = new ExpandedStringTransfer();
        using var handle = new GCHandle<ExpandedStringTransfer>(target);
        var destination = (nuint)GCHandle<ExpandedStringTransfer>.ToIntPtr(handle);
        var visitor = (nuint)(delegate* unmanaged[Cdecl]<nint, byte*, nuint, int>)&WriteExpandedString;
        var status = Native.ExpandString(text, (nuint)text.Length, delimiter, quote, unquote,
            ignoreRepeatedDelimiters ? (byte)1 : (byte)0, destination, visitor);
        target.Error?.Throw();
        if (status < 0) throw new RmlException(Native.ReadOutput());
        return target.Values.AsReadOnly();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteExpandedString(nint destination, byte* text, nuint length)
    {
        var target = GCHandle<ExpandedStringTransfer>.FromIntPtr(destination).Target!;
        try
        {
            target.Values.Add(Encoding.UTF8.GetString(new ReadOnlySpan<byte>(text, checked((int)length))));
            return 1;
        }
        catch (Exception error)
        {
            target.Error = ExceptionDispatchInfo.Capture(error);
            return 0;
        }
    }
}
