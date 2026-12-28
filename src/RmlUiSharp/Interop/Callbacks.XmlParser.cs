using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace RmlUiSharp.Interop;

// Text and attributes are borrowed by the Cdecl visitor and copied before it returns.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    private static readonly UTF8Encoding XmlUtf8 = new(false, true);

    [StructLayout(LayoutKind.Sequential)]
    private struct XmlAttributeView
    {
        internal byte* Name;
        internal nuint NameLength;
        internal byte* Value;
        internal nuint ValueLength;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XmlEventView
    {
        internal byte* Text;
        internal nuint TextLength;
        internal XmlAttributeView* Attributes;
        internal nuint AttributeCount;
        internal XmlEventKind Kind;
        internal RmlXmlDataKind DataKind;
        internal int Line;
        internal int OpenTagLine;
    }

    private enum XmlEventKind { Start, End, Data, Complete }

    private sealed class XmlVisit(string source, Action<RmlXmlEvent> visitor)
    {
        private readonly Stack<string> _opened = new();
        private bool _sawElement;
        private RmlXmlDiagnostic? _diagnostic;
        internal RmlXmlParseResult? Result { get; private set; }

        internal void Process(XmlEventView* view)
        {
            var location = new RmlXmlLocation(source, view->Line, view->OpenTagLine);
            if (view->Kind == XmlEventKind.Complete)
            {
                if (!_sawElement) ObserveError(location, "RmlUi did not report an opening tag.");
                else if (_opened.Count != 0) ObserveError(location, "RmlUi stopped before closing every reported tag.");
                Result = new(location, _diagnostic);
                return;
            }

            var text = DecodeXml(view->Text, view->TextLength);
            switch (view->Kind)
            {
                case XmlEventKind.Start:
                    _sawElement = true;
                    _opened.Push(RmlXmlParser.FoldAscii(text));
                    visitor(new RmlXmlElementStart(location, text, CopyXmlAttributes(view)));
                    break;
                case XmlEventKind.End:
                    if (!_opened.TryPop(out var open) || !string.Equals(open, RmlXmlParser.FoldAscii(text), StringComparison.Ordinal))
                        ObserveError(location, "An XML closing tag did not match the current element.");
                    visitor(new RmlXmlElementEnd(location, text));
                    break;
                case XmlEventKind.Data:
                    visitor(new RmlXmlData(location, text, view->DataKind));
                    break;
                default:
                    throw new InvalidOperationException("Unknown native XML parser event.");
            }
        }

        private void ObserveError(RmlXmlLocation location, string message) => _diagnostic ??= new(location, message);
    }

    internal static RmlXmlParseResult VisitRmlXml(RmlUi ui, nuint stream, string source, string tags, string attributes,
        Action<RmlXmlEvent> visitor)
    {
        var state = new XmlVisit(source, visitor);
        using var lifetime = new GCHandle<XmlVisit>(state);
        ui.Check(Native.ParseRmlXml(stream, source, tags, attributes, (nuint)GCHandle<XmlVisit>.ToIntPtr(lifetime),
            (nuint)(delegate* unmanaged[Cdecl]<nint, XmlEventView*, int>)&WriteXmlEvent));
        return state.Result ?? throw new InvalidOperationException("The native XML parser did not complete its event sequence.");
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteXmlEvent(nint destination, XmlEventView* view)
    {
        using var scope = Host.EnterCallback();
        try
        {
            GCHandle<XmlVisit>.FromIntPtr(destination).Target!.Process(view);
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    private static ReadOnlyDictionary<string, string> CopyXmlAttributes(XmlEventView* view)
    {
        var entries = new ReadOnlySpan<XmlAttributeView>(view->Attributes, checked((int)view->AttributeCount));
        var snapshot = new Dictionary<string, string>(entries.Length, StringComparer.Ordinal);
        foreach (var attribute in entries)
            snapshot.Add(DecodeXml(attribute.Name, attribute.NameLength), DecodeXml(attribute.Value, attribute.ValueLength));
        return new(snapshot);
    }

    private static string DecodeXml(byte* text, nuint size) =>
        XmlUtf8.GetString(new ReadOnlySpan<byte>(text, checked((int)size)));
}
