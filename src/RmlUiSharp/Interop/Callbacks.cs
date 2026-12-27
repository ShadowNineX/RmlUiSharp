using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using unsafe WriteBytes = delegate* unmanaged[Cdecl]<nint, byte*, nuint, int>;
using unsafe SubmitMesh = delegate* unmanaged[Cdecl]<nint, RmlUiSharp.RmlVertex*, nuint, int*, nuint, byte*, nuint, int>;

namespace RmlUiSharp.Interop;

// Copied by Engine at initialization. Function pointers are static, so they cannot be collected.
[StructLayout(LayoutKind.Sequential)]
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    private delegate* unmanaged[Cdecl]<ulong, byte*, byte*, byte*, void> _event = &Event;
    private delegate* unmanaged[Cdecl]<RmlVertex*, nuint, int*, nuint, float, float, nuint, void> _draw = &Draw;
    private delegate* unmanaged[Cdecl]<byte*, int*, int*, nuint> _loadTexture = &LoadTexture;
    private delegate* unmanaged[Cdecl]<byte*, nuint, int, int, nuint> _generateTexture = &GenerateTexture;
    private delegate* unmanaged[Cdecl]<nuint, void> _releaseTexture = &ReleaseTexture;
    private delegate* unmanaged[Cdecl]<int, int, int, int, int, void> _scissor = &Scissor;
    private delegate* unmanaged[Cdecl]<float*, void> _transform = &Transform;
    private delegate* unmanaged[Cdecl]<int, void> _fontLifecycle = &FontLifecycle;
    private delegate* unmanaged[Cdecl]<byte*, byte*, nuint, int, byte*, int, int, int, int> _loadFont = &LoadFont;
    private delegate* unmanaged[Cdecl]<byte*, int, int, int, nuint> _resolve = &Resolve;
    private delegate* unmanaged[Cdecl]<nuint, RmlFontEffect*, nuint, nuint> _effects = &Effects;
    private delegate* unmanaged[Cdecl]<nuint, FontMetrics*, void> _metrics = &Metrics;
    private delegate* unmanaged[Cdecl]<TextRun*, uint, int> _measure = &Measure;
    private delegate* unmanaged[Cdecl]<TextRun*, nuint, float, float, RmlColor*, float, nint, SubmitMesh, int> _generate = &Generate;
    private delegate* unmanaged[Cdecl]<nuint, int> _version = &Version;

    private delegate* unmanaged[Cdecl]<nint> _createRenderer;

    private delegate* unmanaged[Cdecl]<byte*, nuint> _openFile;
    private delegate* unmanaged[Cdecl]<nuint, void> _closeFile = &CloseFile;
    private delegate* unmanaged[Cdecl]<nuint, byte*, nuint, nuint> _readFile = &ReadFile;
    private delegate* unmanaged[Cdecl]<nuint, long, SeekOrigin, int> _seekFile = &SeekFile;
    private delegate* unmanaged[Cdecl]<nuint, nuint> _tellFile = &TellFile;
    private delegate* unmanaged[Cdecl]<nuint, nuint> _lengthFile = &LengthFile;
    private delegate* unmanaged[Cdecl]<double> _elapsedTime;
    private delegate* unmanaged[Cdecl]<byte*, nint, WriteBytes, int> _translate = &Translate;
    private delegate* unmanaged[Cdecl]<byte*, byte*, nint, WriteBytes, int> _joinPath = &JoinPath;
    private delegate* unmanaged[Cdecl]<RmlLogType, byte*, int> _log = &Log;
    private delegate* unmanaged[Cdecl]<byte*, void> _cursor = &Cursor;
    private delegate* unmanaged[Cdecl]<byte*, void> _copyText = &CopyText;
    private delegate* unmanaged[Cdecl]<nint, WriteBytes, int> _pasteText = &PasteText;
    private delegate* unmanaged[Cdecl]<int, float, float, float, void> _keyboard = &Keyboard;
    private delegate* unmanaged[Cdecl]<long, int, nint, WriteBytes, double*, int*, int> _readProperty = &ReadProperty;
    private delegate* unmanaged[Cdecl]<long, int, byte*, double, int, int> _writeProperty = &WriteProperty;
    private delegate* unmanaged[Cdecl]<long, int> _listSize = &ListSize;
    private EffectCallbacks _effectsTable = new();

    internal Callbacks(RmlUi ui)
    {
        if (ui.NativeRenderer is not null) _createRenderer = &CreateRenderer;
        if (ui.OpenFile is not null) _openFile = &OpenFile;
        if (ui.SystemInterface is not null) _elapsedTime = &ElapsedTime;
    }

    private static IRmlSystemInterface Services => Host.SystemInterface!;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ListSize(long token)
    {
        using var scope = Host.EnterCallback();
        try { return Host.Properties[token].Collection!.Refresh(); }
        catch (Exception ex) { Host.Capture(ex); return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadProperty(long token, int index, nint text, WriteBytes write, double* number, int* flag)
    {
        using var scope = Host.EnterCallback();
        try
        {
            switch (Host.Properties[token].Getter)
            {
                case Func<string> get: return Send(get() ?? "", text, write);
                case Func<bool> get: *flag = get() ? 1 : 0; break;
                case Func<int> get: *number = get(); break;
                case Func<float> get: *number = get(); break;
                case Func<double> get: *number = get(); break;
                case Func<int, string> get: return Send(get(index) ?? "", text, write);
                case Func<int, bool> get: *flag = get(index) ? 1 : 0; break;
                case Func<int, int> get: *number = get(index); break;
                case Func<int, float> get: *number = get(index); break;
                case Func<int, double> get: *number = get(index); break;
                default: throw new InvalidOperationException("Unsupported property getter.");
            }
            if (!double.IsFinite(*number)) throw new InvalidOperationException("A bound number must be finite.");
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteProperty(long token, int index, byte* text, double number, int flag)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (!double.IsFinite(number)) throw new OverflowException("A bound number must be finite.");
            switch (Host.Properties[token].Setter)
            {
                case Action<string> set: set(Utf8(text)); break;
                case Action<bool> set: set(flag != 0); break;
                case Action<double> set: set(number); break;
                case Action<float> set when float.IsFinite((float)number): set((float)number); break;
                case Action<int> set when double.IsInteger(number): set(checked((int)number)); break;
                case Func<int, string, bool> set: return set(index, Utf8(text)) ? 1 : 0;
                case Func<int, bool, bool> set: return set(index, flag != 0) ? 1 : 0;
                case Func<int, double, bool> set: return set(index, number) ? 1 : 0;
                case Func<int, float, bool> set when float.IsFinite((float)number): return set(index, (float)number) ? 1 : 0;
                case Func<int, int, bool> set when double.IsInteger(number): return set(index, checked((int)number)) ? 1 : 0;
                case null: throw new InvalidOperationException("The bound property is read-only.");
                default: throw new OverflowException("The value cannot be represented by this property.");
            }
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    private static int Send(string? value, nint destination, WriteBytes write)
    {
        if (value is null) return 0;
        var bytes = Encoding.UTF8.GetBytes(RmlUi.Text(value));
        fixed (byte* data = bytes)
            if (write(destination, data, (nuint)bytes.Length) == 0) throw new OutOfMemoryException();
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint OpenFile(byte* path)
    {
        using var scope = Host.EnterCallback();
        try { return Host.OpenFile!(Utf8(path)) is { } file ? Host.Streams.Open(file, owned: true) : 0; }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void CloseFile(nuint handle)
    {
        using var scope = Host.EnterCallback();
        try { Host.Streams.Close(handle); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint ReadFile(nuint handle, byte* destination, nuint count)
    {
        using var scope = Host.EnterCallback();
        try { return Host.Streams.Read(handle, destination, count); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int SeekFile(nuint handle, long offset, SeekOrigin origin)
    {
        using var scope = Host.EnterCallback();
        try { return Host.Streams.Seek(handle, offset, origin) ? 1 : 0; }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint TellFile(nuint handle)
    {
        using var scope = Host.EnterCallback();
        try { return checked((nuint)Host.Streams.Position(handle)); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint LengthFile(nuint handle)
    {
        using var scope = Host.EnterCallback();
        try { return checked((nuint)Host.Streams.Length(handle)); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static double ElapsedTime()
    {
        using var scope = Host.EnterCallback();
        try { return Services.GetElapsedTime() ?? double.NaN; }
        catch (Exception ex) { Host.Capture(ex); return double.NaN; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Translate(byte* input, nint destination, WriteBytes write)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (Services.TranslateString(Utf8(input)) is not { } result) return -1;
            ArgumentOutOfRangeException.ThrowIfNegative(result.Count);
            Send(result.Text, destination, write);
            return result.Count;
        }
        catch (Exception ex) { Host.Capture(ex); return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int JoinPath(byte* document, byte* path, nint destination, WriteBytes write)
    {
        using var scope = Host.EnterCallback();
        try { return Send(Services.JoinPath(Utf8(document), Utf8(path)), destination, write); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Log(RmlLogType type, byte* message)
    {
        using var scope = Host.EnterCallback();
        try { return Services.LogMessage(type, Utf8(message)) switch { null => -1, true => 1, false => 0 }; }
        catch (Exception ex) { Host.Capture(ex); return 1; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Cursor(byte* name)
    {
        using var scope = Host.EnterCallback();
        try { Services.SetMouseCursor(Utf8(name)); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void CopyText(byte* text)
    {
        using var scope = Host.EnterCallback();
        try { Services.SetClipboardText(Utf8(text)); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int PasteText(nint destination, WriteBytes write)
    {
        using var scope = Host.EnterCallback();
        try { return Send(Services.GetClipboardText(), destination, write); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Keyboard(int active, float x, float y, float height)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (active != 0) Services.ActivateKeyboard(new(x, y), height);
            else Services.DeactivateKeyboard();
        }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint CreateRenderer()
    {
        using var scope = Host.EnterCallback();
        try { return Host.NativeRenderer!.Attach(Host); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct FontMetrics(int Size, float Ascent, float Descent, float LineSpacing,
        float XHeight, float UnderlinePosition, float UnderlineThickness, int HasEllipsis);

    [StructLayout(LayoutKind.Sequential)]
    private struct TextRun
    {
        public nuint Face;
        public byte* Text;
        public nuint Length;
        public byte* Language;
        public RmlDirection Direction;
        public RmlKerning Kerning;
        public float Spacing;

        public readonly RmlTextRun ToManaged() =>
            new(Face, Encoding.UTF8.GetString(new ReadOnlySpan<byte>(Text, checked((int)Length))),
                Utf8(Language), Direction, Kerning, Spacing);
    }

    private static string Utf8(byte* text) => Marshal.PtrToStringUTF8((nint)text) ?? string.Empty;
    private static RmlUi Host => RmlUi.Current;
    private static IRmlFontEngine Fonts => Host.FontEngine!;

    // Managed exceptions must never unwind through C++ or Rust. Rethrow the first
    // failure when the initiating P/Invoke returns, after native cleanup completes.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Event(ulong token, byte* type, byte* target, byte* value)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (type == null)
                Host.Detach(token);
            else
                Host.Enqueue(token, new(Utf8(type), Utf8(target), Utf8(value)));
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Draw(RmlVertex* vertices, nuint count, int* indices, nuint indexCount, float x, float y, nuint texture)
    {
        using var scope = Host.EnterCallback();
        try
        {
            Host.Renderer?.Draw(new(vertices, checked((int)count)), new(indices, checked((int)indexCount)), new(x, y), texture);
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint LoadTexture(byte* source, int* width, int* height)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var result = Host.Renderer?.LoadTexture(Utf8(source)) ?? default;
            *width = result.Width;
            *height = result.Height;
            return result.Handle;
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint GenerateTexture(byte* pixels, nuint count, int width, int height)
    {
        using var scope = Host.EnterCallback();
        try
        {
            return Host.Renderer?.GenerateTexture(new(pixels, checked((int)count)), width, height) ?? 0;
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseTexture(nuint texture)
    {
        using var scope = Host.EnterCallback();
        try
        {
            Host.Renderer?.ReleaseTexture(texture);
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Scissor(int enabled, int x, int y, int width, int height)
    {
        using var scope = Host.EnterCallback();
        try
        {
            Host.Renderer?.SetScissor(enabled != 0 ? new RmlClip(x, y, width, height) : null);
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Transform(float* matrix)
    {
        using var scope = Host.EnterCallback();
        try
        {
            // RmlUi column-major storage corresponds to System.Numerics row-vector multiplication.
            Host.Renderer?.SetTransform(matrix == null ? Matrix4x4.Identity : Unsafe.ReadUnaligned<Matrix4x4>(matrix));
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void FontLifecycle(int operation)
    {
        using var scope = Host.EnterCallback();
        try
        {
            switch (operation)
            {
                case 0: Fonts.Initialize(); break;
                case 1: Fonts.Shutdown(); break;
                case 2: Fonts.ReleaseFontResources(); break;
            }
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int LoadFont(byte* path, byte* data, nuint length, int index, byte* family, int style, int weight, int fallback)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var source = new RmlFontSource(path == null ? null : Utf8(path), index, family == null || *family == 0 ? null : Utf8(family),
                (RmlFontStyle)style, (RmlFontWeight)weight, fallback != 0);
            return Fonts.LoadFontFace(source, new(data, checked((int)length))) ? 1 : 0;
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint Resolve(byte* family, int style, int weight, int size)
    {
        using var scope = Host.EnterCallback();
        try
        {
            return Fonts.ResolveFace(Utf8(family), (RmlFontStyle)style, (RmlFontWeight)weight, size);
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint Effects(nuint face, RmlFontEffect* effects, nuint count)
    {
        using var scope = Host.EnterCallback();
        try
        {
            return Fonts.PrepareEffects(face, new(effects, checked((int)count)));
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Metrics(nuint face, FontMetrics* output)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var m = Fonts.GetMetrics(face);
            *output = new(m.Size, m.Ascent, m.Descent, m.LineSpacing, m.XHeight, m.UnderlinePosition, m.UnderlineThickness, m.HasEllipsis ? 1 : 0);
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Measure(TextRun* run, uint prior)
    {
        using var scope = Host.EnterCallback();
        try
        {
            return Fonts.MeasureText(run->ToManaged(), (int)prior);
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Generate(TextRun* run, nuint effects, float x, float y, RmlColor* color, float opacity, nint writer, SubmitMesh submit)
    {
        using var scope = Host.EnterCallback();
        try
        {
            return Fonts.GenerateText(run->ToManaged(), new(effects, new(x, y), *color, opacity), new(writer, submit));
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Version(nuint face)
    {
        using var scope = Host.EnterCallback();
        try
        {
            return Fonts.GetVersion(face);
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
            return 0;
        }
    }
}
