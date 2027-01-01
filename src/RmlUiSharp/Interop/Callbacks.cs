using System.Collections.ObjectModel;
using System.Numerics;
using Parameters = System.Collections.Generic.IReadOnlyDictionary<string, object?>;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using unsafe WriteBytes = delegate* unmanaged[Cdecl]<nint, byte*, nuint, int>;
using unsafe SubmitMesh = delegate* unmanaged[Cdecl]<nint, RmlUiSharp.RmlVertex*, nuint, int*, nuint, byte*, nuint, int>;
using unsafe SubmitAtlas = delegate* unmanaged[Cdecl]<nint, RmlUiSharp.RmlVertex*, nuint, int*, nuint, ulong, byte*, nuint, int, int, int>;
using unsafe SubmitFontTexture = delegate* unmanaged[Cdecl]<nint, RmlUiSharp.RmlVertex*, nuint, int*, nuint, ulong, int, int>;
using unsafe EvaluateGlyph = delegate* unmanaged[Cdecl]<nint, nuint, RmlUiSharp.RmlMeshWriter.GlyphInput*,
    RmlUiSharp.RmlMeshWriter.GlyphPlacement*, RmlUiSharp.RmlMeshWriter.GlyphPlacement*, int, byte*, nuint, int>;

namespace RmlUiSharp.Interop;

// Copied by Engine at initialization. Function pointers are static, so they cannot be collected.
[StructLayout(LayoutKind.Sequential)]
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    // Keep in sync with sharp::start, including signature changes that leave the table size unchanged.
    // Includes nested function tables such as ElementRenderOperations.
    private readonly ulong _abiVersion = 80;
    private readonly ulong _useTextInput;
    private delegate* unmanaged[Cdecl]<long, PluginNotification, byte*, byte*, byte*, long, void> _pluginEvent = &PluginEvent;
    private delegate* unmanaged[Cdecl]<byte*, long, int, void> _textInput = &TextInput;
    private delegate* unmanaged[Cdecl]<ulong, EventData*, int> _event = &Event;
    private delegate* unmanaged[Cdecl]<nint, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, int> _readDictionary = &ReadDictionary;
    private delegate* unmanaged[Cdecl]<nint, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, int> _readVariant = &ReadVariant;
    private delegate* unmanaged[Cdecl]<nint, VariantData*, nuint, int> _writeValues = &WriteValues;
    private delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int> _writeStyleProperty = &WriteStyleProperty;
    private delegate* unmanaged[Cdecl]<long, EventData*, VariantData*, nuint, int> _dataEvent = &DataEvent;
    private delegate* unmanaged[Cdecl]<long, VariantData*, nuint, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, int> _dataTransform = &DataTransform;
    private delegate* unmanaged[Cdecl]<int, RmlVertex*, nuint, int*, nuint, float, float, nuint, void> _draw = &Draw;
    private delegate* unmanaged[Cdecl]<int, byte*, int*, int*, nuint> _loadTexture = &LoadTexture;
    private delegate* unmanaged[Cdecl]<int, byte*, nuint, int, int, nuint> _generateTexture = &GenerateTexture;
    private delegate* unmanaged[Cdecl]<int, nuint, void> _releaseTexture = &ReleaseTexture;
    private delegate* unmanaged[Cdecl]<int, int, int, int, int, int, void> _scissor = &Scissor;
    private delegate* unmanaged[Cdecl]<int, float*, void> _transform = &Transform;
    private delegate* unmanaged[Cdecl]<int, void> _fontLifecycle = &FontLifecycle;
    private delegate* unmanaged[Cdecl]<byte*, byte*, nuint, int, byte*, int, int, int, int> _loadFont = &LoadFont;
    private delegate* unmanaged[Cdecl]<byte*, int, int, int, nuint> _resolve = &Resolve;
    private delegate* unmanaged[Cdecl]<nuint, RmlFontEffect*, nuint, nuint*, int> _effects = &Effects;
    private delegate* unmanaged[Cdecl]<nuint, FontMetrics*, void> _metrics = &Metrics;
    private delegate* unmanaged[Cdecl]<TextRun*, uint, int> _measure = &Measure;
    private delegate* unmanaged[Cdecl]<TextRun*, nuint, float, float, RmlColor*, float, nint, SubmitMesh, SubmitAtlas, SubmitFontTexture,
        RmlFontEffect*, nuint, EvaluateGlyph, int, int> _generate = &Generate;
    private delegate* unmanaged[Cdecl]<int, ulong, int*, int*, nuint> _adoptFontTexture = &AdoptFontTexture;
    private delegate* unmanaged[Cdecl]<nuint, int> _version = &Version;

    private delegate* unmanaged[Cdecl]<int, nint*, int*, int> _createRenderer = &CreateRenderer;

    private delegate* unmanaged[Cdecl]<byte*, nuint> _openFile;
    private delegate* unmanaged[Cdecl]<nuint, void> _closeFile = &CloseFile;
    private delegate* unmanaged[Cdecl]<nuint, byte*, nuint, nuint> _readFile = &ReadFile;
    private delegate* unmanaged[Cdecl]<nuint, long, SeekOrigin, int> _seekFile = &SeekFile;
    private delegate* unmanaged[Cdecl]<nuint, nuint> _tellFile = &TellFile;
    private delegate* unmanaged[Cdecl]<nuint, nuint> _lengthFile = &LengthFile;
    private delegate* unmanaged[Cdecl]<byte*, nint, WriteBytes, int> _loadFile;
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
    private GeometryCallbacks _geometryTable = new();

    internal Callbacks(RmlUi ui)
    {
        _useTextInput = ui.TextInputHandler is null ? 0UL : 1UL;
        if (ui.FileInterface is not null) _openFile = &OpenFile;
        if (ui.FileSystem is not null) _loadFile = &LoadFile;
        if (ui.SystemInterface is not null) _elapsedTime = &ElapsedTime;
    }

    private enum PluginNotification
    {
        Initialize, Shutdown, ContextCreate, ContextDestroy, DocumentOpen, DocumentLoad,
        DocumentUnload, ElementCreate, ElementDestroy, DataModelCreate, DataModelDestroy, ManagedDataModelInvalidated
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void PluginEvent(long token, PluginNotification notification, byte* first, byte* second, byte* third,
        long elementHandle)
    {
        var ui = Host;
        using var scope = ui.EnterCallback();
        try
        {
            if (notification == PluginNotification.ManagedDataModelInvalidated)
            {
                ui.InvalidateDataModel(token, Utf8(first), Utf8(second));
                return;
            }

            var plugin = ui.GetPlugin(token);
            switch (notification)
            {
                case PluginNotification.Initialize: plugin.OnInitialize(); break;
                case PluginNotification.Shutdown: plugin.OnShutdown(); break;
                case PluginNotification.ContextCreate: plugin.OnContextCreate(Utf8(first)); break;
                case PluginNotification.ContextDestroy: plugin.OnContextDestroy(Utf8(first)); break;
                case PluginNotification.DocumentOpen: plugin.OnDocumentOpen(Utf8(first), Utf8(second)); break;
                case PluginNotification.DocumentLoad:
                    plugin.OnDocumentLoad(new(Utf8(first), Utf8(second), Utf8(third)), new(ui.PluginIdentitySession, elementHandle));
                    break;
                case PluginNotification.DocumentUnload:
                    plugin.OnDocumentUnload(new(Utf8(first), Utf8(second), Utf8(third)), new(ui.PluginIdentitySession, elementHandle));
                    break;
                case PluginNotification.ElementCreate:
                    plugin.OnElementCreate(new(Utf8(first), Utf8(second)), new(ui.PluginIdentitySession, elementHandle));
                    break;
                case PluginNotification.ElementDestroy:
                    plugin.OnElementDestroy(new(Utf8(first), Utf8(second)), new(ui.PluginIdentitySession, elementHandle));
                    break;
                case PluginNotification.DataModelCreate: plugin.OnDataModelCreate(Utf8(first), Utf8(second)); break;
                case PluginNotification.DataModelDestroy: plugin.OnDataModelDestroy(Utf8(first), Utf8(second)); break;
            }
        }
        catch (Exception error) { ui.Capture(error); }
    }

    private static IRmlSystemInterface Services => Host.SystemInterface!;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void TextInput(byte* owner, long id, int action)
    {
        using var scope = Host.EnterCallback();
        try { Host.NotifyTextInput(Utf8(owner), id, action); }
        catch (Exception ex) { Host.Capture(ex); }
    }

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
            var property = Host.Properties[token];
            if (property.CanReadIndexed?.Invoke(index) == false) return 0;
            switch (property.Getter)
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
        catch (Exception ex) { Host.Capture(ex, discardDeferredEvents: true); return 0; }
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
        catch (Exception ex) { Host.Capture(ex, discardDeferredEvents: true); return 0; }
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
        try { return Host.FileInterface!(Utf8(path)) is { } file ? Host.Streams.Open(file, owned: true) : 0; }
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
        catch (Exception ex) { Host.Capture(ex); return -1; }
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
    private static int CreateRenderer(int rendererId, nint* result, int* rendererCapabilities)
    {
        using var scope = Host.EnterCallback();
        try
        {
            *result = Host.AttachRenderer(rendererId);
            var renderer = Host.BackendFor(rendererId);
            var capabilities = renderer is IRmlCompiledGeometryRenderer ? RendererCapabilities.Compile : RendererCapabilities.None;
            if (renderer is IRmlCompiledClipMaskRenderer) capabilities |= RendererCapabilities.ClipMask;
            if (renderer is IRmlCompiledShaderRenderer) capabilities |= RendererCapabilities.Shader;
            if (renderer is RmlLegacyRendererAdapter.NativeInterface legacy)
            {
                capabilities |= RendererCapabilities.Legacy;
                if (legacy.CompileGeometry) capabilities |= RendererCapabilities.Compile;
            }
            if (renderer?.Capabilities.HasFlag(RmlRendererCapabilities.Layers) == true) capabilities |= RendererCapabilities.Layers;
            *rendererCapabilities = (int)capabilities;
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct FontMetrics(RmlFontMetrics metrics)
    {
        public readonly int Size = metrics.Size;
        public readonly float Ascent = metrics.Ascent;
        public readonly float Descent = metrics.Descent;
        public readonly float LineSpacing = metrics.LineSpacing;
        public readonly float XHeight = metrics.XHeight;
        public readonly float UnderlinePosition = metrics.UnderlinePosition;
        public readonly float UnderlineThickness = metrics.UnderlineThickness;
        public readonly int HasEllipsis = metrics.HasEllipsis ? 1 : 0;

        internal RmlFontMetrics ToManaged() =>
            new(Size, Ascent, Descent, LineSpacing, XHeight, UnderlinePosition, UnderlineThickness, HasEllipsis != 0);
    }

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
    private static nint OwnedVariantVisitor => (nint)(delegate* unmanaged[Cdecl]<nint, nint, int>)&CopyConvertedVariant;
    private static RmlUi Host => RmlUi.Current;
    private static IRmlFontEngine Fonts => Host.FontEngine!;

    // Managed exceptions must never unwind through C++ or Rust. Rethrow the first
    // failure when the initiating P/Invoke returns, after native cleanup completes.
    [StructLayout(LayoutKind.Sequential)]
    private struct EventData
    {
        public byte* Type, Target, Current, Value;
        public VariantData* Parameters;
        public nuint Count;
        public int Id, Phase, Interruptible, Propagating, Immediate;
        public float X, Y;
        public EventEndpointView TargetEndpoint, CurrentEndpoint;
        public long DragSourceHandle;
        public byte* DragSourceId, DragSourceTag;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct EventEndpointView
    {
        internal long Handle;
        private byte* _tag;
        private int _focus;
        private nint _element;
        private delegate* unmanaged[Cdecl]<nint, byte*, int, int> _hasClass;
        private delegate* unmanaged[Cdecl]<nint, byte*, void*, int> _readAttribute;
        private nint _readerState;
        private delegate* unmanaged[Cdecl]<nint, nint, EventEndpointView*, byte**, int> _readParent;

        internal readonly bool IsAvailable => _element != 0;
        internal readonly string TagName => Utf8(_tag);
        internal readonly bool HasFocusPseudoClass => _focus != 0;
        internal readonly bool IsSameElement(EventEndpointView other) => _element != 0 && _element == other._element;

        internal readonly bool TryGetParent(out EventEndpointView parent, out string elementId)
        {
            parent = default;
            elementId = string.Empty;
            if (!IsAvailable) return false;
            EventEndpointView view = default;
            byte* id = null;
            var result = _readParent(_readerState, _element, &view, &id);
            if (result < 0) throw new RmlException("Could not read the native event endpoint's parent.");
            if (result == 0) return false;
            parent = view;
            elementId = Utf8(id);
            return true;
        }

        internal readonly bool HasClass(string name, bool pseudo)
        {
            RmlUi.Name(name);
            if (_element == 0) return false;
            fixed (byte* key = Encoding.UTF8.GetBytes(name + '\0'))
            {
                var result = _hasClass(_element, key, pseudo ? 1 : 0);
                if (result < 0) throw new RmlException("Could not read the native event endpoint's class.");
                return result != 0;
            }
        }

        internal readonly bool TryGetAttribute(string name, out object? value)
        {
            RmlUi.Name(name);
            value = null;
            if (_element == 0) return false;
            VariantData attribute = default;
            fixed (byte* key = Encoding.UTF8.GetBytes(name + '\0'))
            {
                var result = _readAttribute(_element, key, &attribute);
                if (result < 0) throw new RmlException("Could not read the native event endpoint's attribute.");
                if (result == 0) return false;
            }
            value = attribute.Read();
            return true;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private partial struct VariantData
    {
        public byte* Name, Text;
        public ulong Integer;
        public double Number;
        public float X, Y, Z, W;
        public int Type;
        public void* Items;
        public nuint ItemCount;
        public delegate* unmanaged[Cdecl]<void*, void*, nuint, int> CopyItems;

        public void SetTextAddress(nint address) => Text = (byte*)address;

        // The tags are the public Rml::Variant::Type constants.
        public readonly object? Read() => Type switch
        {
            'B' => Integer != 0,
            'b' => (byte)Integer,
            'c' => unchecked((sbyte)Integer),
            'i' => unchecked((int)Integer),
            'I' => unchecked((long)Integer),
            'u' => (uint)Integer,
            'U' => Integer,
            'f' => (float)Number,
            'd' => Number,
            's' => Utf8(Text),
            '2' => new Vector2(X, Y),
            '3' => new Vector3(X, Y, Z),
            '4' => new Vector4(X, Y, Z, W),
            'h' => new RmlColor((byte)X, (byte)Y, (byte)Z, (byte)W),
            'g' => new RmlColorF(X, Y, Z, W),
            'C' => ReadColorStops(),
            'S' => ReadBoxShadows(),
            _ => null
        };

        public static VariantData From(object? value) => value switch
        {
            null => new() { Type = '-' },
            bool flag => new() { Type = 'B', Integer = flag ? 1UL : 0UL },
            byte number => new() { Type = 'b', Integer = number },
            sbyte number => new() { Type = 'c', Integer = unchecked((ulong)number) },
            int number => new() { Type = 'i', Integer = unchecked((ulong)number) },
            long number => new() { Type = 'I', Integer = unchecked((ulong)number) },
            uint number => new() { Type = 'u', Integer = number },
            ulong number => new() { Type = 'U', Integer = number },
            float number => new() { Type = 'f', Number = number },
            double number => new() { Type = 'd', Number = number },
            string => new() { Type = 's' },
            Vector2 v => new() { Type = '2', X = v.X, Y = v.Y },
            Vector3 v => new() { Type = '3', X = v.X, Y = v.Y, Z = v.Z },
            Vector4 v => new() { Type = '4', X = v.X, Y = v.Y, Z = v.Z, W = v.W },
            RmlColor c => new() { Type = 'h', X = c.Red, Y = c.Green, Z = c.Blue, W = c.Alpha },
            RmlColorF c => new() { Type = 'g', X = c.Red, Y = c.Green, Z = c.Blue, W = c.Alpha },
            RmlColorStopList => new() { Type = 'C' },
            RmlBoxShadowList => new() { Type = 'S' },
            _ => throw new NotSupportedException($"Unsupported RmlUi variant type '{value.GetType()}'.")
        };
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadDictionary(nint source, nint destination, delegate* unmanaged[Cdecl]<nint, VariantData*, int> insert)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var input = GCHandle<object>.FromIntPtr(source).Target;
            return input is AttributeTransfer attributes
                ? SendDictionaryEntries(attributes.Values!, destination, insert, strictNames: true)
                : SendDictionaryEntries((Parameters)input!, destination, insert);
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    private static int SendDictionaryEntries(Parameters values, nint destination,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int> insert, bool strictNames = false)
    {
        foreach (var (name, value) in values)
        {
            var item = VariantData.From(value);
            var keyName = strictNames ? RmlUi.Utf8Name(name) : RmlUi.Name(name);
            var attributeValue = strictNames && value is string text ? RmlUi.AttributeText(keyName, text) : value;
            fixed (byte* key = Encoding.UTF8.GetBytes(keyName + '\0'))
            {
                item.Name = key;
                if (SendVariant(attributeValue, item, destination, insert) == 0) return 0;
            }
        }
        return 1;
    }

    private static int SendVariant(object? value, nint destination, delegate* unmanaged[Cdecl]<nint, VariantData*, int> assign) =>
        SendVariant(value, VariantData.From(value), destination, assign);

    private static int SendVariant(object? value, VariantData item, nint destination,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int> assign)
    {
        if (value is RmlColorStopList stops) return SendVariantItems(stops.Span, item, destination, assign);
        if (value is RmlBoxShadowList shadows) return SendBoxShadows(shadows, item, destination, assign);
        fixed (byte* text = value is string str ? Encoding.UTF8.GetBytes(RmlUi.Text(str) + '\0') : null)
        {
            item.Text = text;
            return assign(destination, &item);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadVariant(nint source, nint destination, delegate* unmanaged[Cdecl]<nint, VariantData*, int> assign)
    {
        using var scope = Host.EnterCallback();
        try { return SendVariant(GCHandle<AttributeTransfer>.FromIntPtr(source).Target!.Value, destination, assign); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteValues(nint destination, VariantData* values, nuint count)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var target = GCHandle<AttributeTransfer>.FromIntPtr(destination).Target!;
            if (count == 1 && values->Name is null) target.Value = values->Read();
            else target.Values = SnapshotDictionary(values, count);
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StylePropertyData
    {
        public VariantData Value;
        public byte* Text, Path, Rule;
        public int Line;
        public RmlUnit Unit;
        public int Specificity, ParserIndex;
        public RmlNumericValue NumericValue;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteStyleProperty(nint destination, StylePropertyData* data)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var properties = GCHandle<List<RmlStyleProperty>>.FromIntPtr(destination).Target!;
            var source = data->Path is null ? null : new RmlPropertySource(Utf8(data->Path), data->Line, Utf8(data->Rule));
            properties.Add(new(Utf8(data->Value.Name), Utf8(data->Text), data->Unit, data->Value.ReadStyleValue(),
                data->NumericValue, data->Specificity, data->ParserIndex, source));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    private static Parameters SnapshotDictionary(VariantData* values, nuint count)
    {
        if (count == 0) return ReadOnlyDictionary<string, object?>.Empty;
        var copy = new Dictionary<string, object?>(checked((int)count), StringComparer.Ordinal);
        foreach (ref readonly var item in new ReadOnlySpan<VariantData>(values, checked((int)count)))
            copy.Add(Utf8(item.Name), item.Read());
        return copy.AsReadOnly();
    }

    private static RmlEvent Snapshot(EventData* data)
    {
        return new RmlEvent(Utf8(data->Type), Utf8(data->Target), Utf8(data->Value))
        {
            CurrentTargetId = Utf8(data->Current),
            Parameters = SnapshotDictionary(data->Parameters, data->Count),
            Id = data->Id,
            Phase = (RmlEventPhase)data->Phase,
            IsInterruptible = data->Interruptible != 0,
            IsPropagating = data->Propagating != 0,
            IsImmediatePropagating = data->Immediate != 0,
            UnprojectedMousePosition = new(data->X, data->Y),
            DragSource = data->DragSourceHandle == 0 ? null : new(Host.PluginIdentitySession,
                data->DragSourceHandle, Utf8(data->DragSourceId), Utf8(data->DragSourceTag))
        };
    }

    private static object?[] ReadArguments(VariantData* args, nuint count)
    {
        if (count == 0) return [];
        var result = new object?[checked((int)count)];
        for (int i = 0; i < result.Length; i++) result[i] = args[i].Read();
        return result;
    }

    // Keep these result values in sync with Engine::model_bind_event.
    [Flags]
    private enum DataEventResult { None = 0, Completed = 1, DirtyAllVariables = 2, Stop = 4, StopImmediate = 8 }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int DataEvent(long token, EventData* data, VariantData* args, nuint count)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var command = Host.Commands[token];
            var propagation = command.Handler(new(Snapshot(data), Array.AsReadOnly(ReadArguments(args, count)))) switch
            {
                RmlEventPropagation.Continue => DataEventResult.None,
                RmlEventPropagation.Stop => DataEventResult.Stop,
                RmlEventPropagation.StopImmediate => DataEventResult.StopImmediate,
                _ => throw new InvalidOperationException("Invalid propagation choice.")
            };
            var completion = command.DirtyAllVariables ? DataEventResult.DirtyAllVariables : DataEventResult.Completed;
            return (int)(completion | propagation);
        }
        catch (Exception ex) { Host.Capture(ex); return (int)DataEventResult.None; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int DataTransform(long token, VariantData* args, nuint count, nint destination,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int> assign)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var value = Host.Transforms[token](ReadArguments(args, count));
            if (SendVariant(value, destination, assign) == 0) throw new InvalidOperationException("Failed to return the transformed value.");
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Event(ulong token, EventData* data)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (data is null)
            {
                Host.Detach(token);
                return 0;
            }
            return (int)Host.Receive(token, Snapshot(data), data->TargetEndpoint, data->CurrentEndpoint);
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Draw(int rendererId, RmlVertex* vertices, nuint count, int* indices, nuint indexCount, float x, float y, nuint texture)
    {
        using var scope = Host.EnterCallback();
        try
        {
            Host.RendererFor(rendererId)?.Draw(new(vertices, checked((int)count)), new(indices, checked((int)indexCount)), new(x, y), texture);
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint LoadTexture(int rendererId, byte* source, int* width, int* height)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var result = Host.RendererFor(rendererId)?.LoadTexture(Utf8(source)) ?? default;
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
    private static nuint GenerateTexture(int rendererId, byte* pixels, nuint count, int width, int height)
    {
        using var scope = Host.EnterCallback();
        try
        {
            return Host.RendererFor(rendererId)?.GenerateTexture(new(pixels, checked((int)count)), width, height) ?? 0;
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseTexture(int rendererId, nuint texture)
    {
        using var scope = Host.EnterCallback();
        try
        {
            Host.RendererFor(rendererId)?.ReleaseTexture(texture);
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Scissor(int rendererId, int enabled, int x, int y, int width, int height)
    {
        using var scope = Host.EnterCallback();
        try
        {
            Host.RendererFor(rendererId)?.SetScissor(enabled != 0 ? new RmlClip(x, y, width, height) : null);
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Transform(int rendererId, float* matrix)
    {
        using var scope = Host.EnterCallback();
        try
        {
            // RmlUi column-major storage corresponds to System.Numerics row-vector multiplication.
            Host.RendererFor(rendererId)?.SetTransform(matrix == null ? Matrix4x4.Identity : Unsafe.ReadUnaligned<Matrix4x4>(matrix));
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
                case 1:
                    Host.ClearFontTextureFactories();
                    Fonts.Shutdown();
                    break;
                case 2:
                    Host.ClearFontTextureFactories();
                    Fonts.ReleaseFontResources();
                    break;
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
    private static int Effects(nuint face, RmlFontEffect* effects, nuint count, nuint* handle)
    {
        using var scope = Host.EnterCallback();
        try
        {
            *handle = Fonts.PrepareEffects(face, new(effects, checked((int)count)));
            return 1;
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
            var metrics = Fonts.GetMetrics(face);
            if (!float.IsFinite(metrics.Ascent) || !float.IsFinite(metrics.Descent) ||
                !float.IsFinite(metrics.LineSpacing) || !float.IsFinite(metrics.XHeight) ||
                !float.IsFinite(metrics.UnderlinePosition) || !float.IsFinite(metrics.UnderlineThickness))
                throw new InvalidOperationException("The font engine returned non-finite metrics.");
            *output = new(metrics);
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
    private static int Generate(TextRun* run, nuint effects, float x, float y, RmlColor* color, float opacity, nint writer,
        SubmitMesh submit, SubmitAtlas submitAtlas, SubmitFontTexture submitFontTexture, RmlFontEffect* fontEffects,
        nuint effectCount, EvaluateGlyph evaluateGlyph, int rendererId)
    {
        using var scope = Host.EnterCallback();
        uint initialFailure = Host.CallbackFailureVersion;
        try
        {
            int width = Fonts.GenerateText(run->ToManaged(), new(effects, new(x, y), *color, opacity),
                new(Host, writer, submit, submitAtlas, submitFontTexture, evaluateGlyph, new(fontEffects, checked((int)effectCount)),
                    Host.FontRenderer(rendererId)));
            if (initialFailure == Host.CallbackFailureVersion) return width;
        }
        catch (Exception ex)
        {
            Host.Capture(ex);
        }
        // A nested effect callback can capture an exception without unwinding GenerateText.
        // An empty submission marks this entire run failed. Use valid addresses even for a zero-length range.
        RmlVertex unusedVertex = default;
        int unusedIndex = 0;
        _ = submit(writer, &unusedVertex, 0, &unusedIndex, 0, null, 0);
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint AdoptFontTexture(int rendererId, ulong source, int* width, int* height)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var texture = Host.CreateFontTexture(rendererId, source);
            if (texture.Handle == 0) return 0;
            *width = texture.Width;
            *height = texture.Height;
            // Return the rejected handle so native can release it on the producing renderer.
            if (texture.Width <= 0 || texture.Height <= 0)
                Host.Capture(new RmlException("A glyph texture with a nonzero handle needs positive dimensions."));
            return texture.Handle;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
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
