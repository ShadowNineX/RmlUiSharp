using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

// Node views remain valid only during the synchronous Cdecl callback.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    [StructLayout(LayoutKind.Sequential)]
    private struct XmlNodeView
    {
        internal XmlEventView Event;
        internal byte* Source;
        internal nuint SourceLength;
        internal byte* OpeningName;
        internal nuint OpeningNameLength;
    }

    internal static long RegisterXmlNodeHandler(string tag, nuint token) => Native.RegisterXmlNodeHandler(tag, token,
        (nuint)(delegate* unmanaged[Cdecl]<nuint, XmlNodeView*, int>)&VisitXmlNode);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int VisitXmlNode(nuint token, XmlNodeView* view)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (view == null)
            {
                Host.ReleaseManagedXmlNodeHandler(token);
                return 0;
            }
            var handler = Host.GetManagedXmlNodeHandler(token);
            return handler is null ? 0 : DispatchXmlNode(handler, view);
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    private static int DispatchXmlNode(RmlXmlNodeHandler handler, XmlNodeView* view)
    {
        var node = &view->Event;
        var location = new RmlXmlLocation(DecodeXml(view->Source, view->SourceLength), node->Line, node->OpenTagLine);
        var text = DecodeXml(node->Text, node->TextLength);
        switch (node->Kind)
        {
            case XmlEventKind.Start when handler.OnStart is { } start:
                var creation = start(new(location, text, CopyXmlAttributes(node)));
                if (!Enum.IsDefined(creation)) throw new InvalidOperationException("Unknown XML node creation action.");
                return (int)creation;
            case XmlEventKind.End when handler.OnEnd is { } end:
                end(new(location, DecodeXml(view->OpeningName, view->OpeningNameLength), text));
                return 0;
            case XmlEventKind.Data when handler.OnData is { } data:
                var action = data(new(location, DecodeXml(view->OpeningName, view->OpeningNameLength), text, node->DataKind));
                if (!Enum.IsDefined(action)) throw new InvalidOperationException("Unknown XML node data action.");
                return (int)action;
            default:
                return 0;
        }
    }
}
