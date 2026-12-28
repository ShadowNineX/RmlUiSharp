using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using unsafe WriteBytes = delegate* unmanaged[Cdecl]<nint, byte*, nuint, int>;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RcssParameter
    {
        internal byte* Name;
        internal int Value;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RcssResult
    {
        internal RmlUnit Unit;
        internal float Number;
        internal int Keyword;
        internal uint Rgba;
    }

    internal static nuint StyleParserCallback => (nuint)(delegate* unmanaged[Cdecl]<long, byte*, nuint,
        RcssParameter*, nuint, nint, WriteBytes, RcssResult*, int>)&ParseStyle;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ParseStyle(long token, byte* value, nuint length, RcssParameter* parameters, nuint count,
        nint text, WriteBytes write, RcssResult* result)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var args = new Dictionary<string, int>(checked((int)count), StringComparer.Ordinal);
            foreach (var parameter in new ReadOnlySpan<RcssParameter>(parameters, checked((int)count)))
                args.Add(Utf8(parameter.Name), parameter.Value);
            var input = Encoding.UTF8.GetString(new ReadOnlySpan<byte>(value, checked((int)length)));
            if (Host.StyleParser(token)(input, new ReadOnlyDictionary<string, int>(args)) is not { } parsed) return 0;
            if (parsed.Unit == RmlUnit.Unknown) throw new ArgumentException("The parser must return a supported RCSS value or null.");
            *result = new() { Unit = parsed.Unit, Number = parsed.Number, Keyword = parsed.Keyword, Rgba = parsed.Rgba };
            return parsed.Unit == RmlUnit.String ? Send(parsed.Text, text, write) : 1;
        }
        catch (Exception ex) { Host.Capture(ex); return -1; }
    }
}
