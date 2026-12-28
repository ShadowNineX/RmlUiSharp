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
        internal XmlParserContextView* Context;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XmlNodeStringView
    {
        internal byte* Data;
        internal nuint Size;

        internal readonly string Read() => DecodeXml(Data, Size);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XmlHeaderResourceView
    {
        internal XmlNodeStringView Path, Content;
        internal int Line, IsInline;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XmlParserContextView
    {
        internal XmlNodeStringView FrameTag, ElementTag, ElementId;
        internal int HasNodeHandler, HasChildHandler;
        internal XmlNodeStringView HeaderSource, HeaderTitle;
        internal nuint TemplateCount, StyleSheetCount, ScriptCount;
        internal nint Header;
        internal delegate* unmanaged[Cdecl]<nint, int, nuint, XmlHeaderResourceView*, int> ReadResource;
    }

    private enum XmlHeaderResourceKind { Template, StyleSheet, Script }

    internal static long RegisterXmlNodeHandler(string tag, nuint token, RmlXmlNodeHandler handler)
    {
        var visitor = (nuint)(delegate* unmanaged[Cdecl]<nuint, XmlNodeView*, int>)&VisitXmlNode;
        if (handler.ChildHandler is { } childHandler)
            return Native.RegisterXmlNodeHandlerWithChildren(tag, token, visitor, handler.IncludeParserContext, childHandler);
        return handler.IncludeParserContext
            ? Native.RegisterXmlNodeHandlerWithContext(tag, token, visitor)
            : Native.RegisterXmlNodeHandler(tag, token, visitor);
    }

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
                var creation = start(new(location, text, CopyXmlAttributes(node))
                {
                    ParserContext = handler.IncludeParserContext ? CopyXmlParserContext(view->Context) : null,
                });
                if (!Enum.IsDefined(creation)) throw new InvalidOperationException("Unknown XML node creation action.");
                return (int)creation;
            case XmlEventKind.End when handler.OnEnd is { } end:
                end(new(location, DecodeXml(view->OpeningName, view->OpeningNameLength), text)
                {
                    ParserContext = handler.IncludeParserContext ? CopyXmlParserContext(view->Context) : null,
                });
                return 0;
            case XmlEventKind.Data when handler.OnData is { } data:
                var action = data(new(location, DecodeXml(view->OpeningName, view->OpeningNameLength), text, node->DataKind)
                {
                    ParserContext = handler.IncludeParserContext ? CopyXmlParserContext(view->Context) : null,
                });
                if (!Enum.IsDefined(action)) throw new InvalidOperationException("Unknown XML node data action.");
                return (int)action;
            default:
                return 0;
        }
    }

    private static RmlXmlNodeContext CopyXmlParserContext(XmlParserContextView* context)
    {
        var frame = new RmlXmlParseFrameSnapshot(
            context->FrameTag.Read(),
            context->ElementTag.Data == null ? null : context->ElementTag.Read(),
            context->ElementId.Data == null ? null : context->ElementId.Read(),
            context->HasNodeHandler != 0, context->HasChildHandler != 0);

        var templates = new string[checked((int)context->TemplateCount)];
        for (var index = 0; index < templates.Length; index++)
            templates[index] = ReadXmlHeaderResource(context, XmlHeaderResourceKind.Template, index).Path.Read();

        var header = new RmlXmlDocumentHeaderSnapshot(
            context->HeaderSource.Read(), context->HeaderTitle.Read(), Array.AsReadOnly(templates),
            CopyXmlHeaderResources(context, XmlHeaderResourceKind.StyleSheet, context->StyleSheetCount),
            CopyXmlHeaderResources(context, XmlHeaderResourceKind.Script, context->ScriptCount));
        return new(frame, header);
    }

    private static IReadOnlyList<RmlXmlHeaderResource> CopyXmlHeaderResources(XmlParserContextView* context,
        XmlHeaderResourceKind kind, nuint count)
    {
        var result = new RmlXmlHeaderResource[checked((int)count)];
        for (var index = 0; index < result.Length; index++)
        {
            var resource = ReadXmlHeaderResource(context, kind, index);
            result[index] = new(resource.Path.Read(), resource.IsInline != 0 ? resource.Content.Read() : null, resource.Line);
        }
        return Array.AsReadOnly(result);
    }

    private static XmlHeaderResourceView ReadXmlHeaderResource(XmlParserContextView* context, XmlHeaderResourceKind kind, int index)
    {
        XmlHeaderResourceView resource;
        if (context->ReadResource(context->Header, (int)kind, (nuint)index, &resource) == 0)
            throw new RmlException("RmlUi returned an invalid XML header resource index.");
        return resource;
    }
}
