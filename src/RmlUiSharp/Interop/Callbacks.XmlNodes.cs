using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using unsafe WriteXmlSelection = delegate* unmanaged[Cdecl]<nint, byte*, nuint, int>;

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
        internal delegate* unmanaged[Cdecl]<nint, nint,
            delegate* unmanaged[Cdecl]<nint, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, int>, int> WriteAttributes;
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

    internal static long RegisterXmlNodeHandler(string tag, nuint token, RmlXmlNodeHandler handler, nuint expectedToken)
    {
        var visitor = (nuint)(delegate* unmanaged[Cdecl]<nuint, XmlNodeView*, int>)&VisitXmlNode;
        nuint elementStart = handler.SelectElementTag is null && handler.TransformElementAttributes is null ? 0 :
            (nuint)(delegate* unmanaged[Cdecl]<nuint, XmlNodeView*, nint, WriteXmlSelection, WriteXmlSelection, int>)&VisitXmlElementStart;
        nuint childStart = elementStart != 0 || handler.SelectChildHandler is null ? 0 :
            (nuint)(delegate* unmanaged[Cdecl]<nuint, XmlNodeView*, nint, WriteXmlSelection, int>)&VisitXmlNodeStart;

        if (expectedToken != 0)
            return Native.ReplaceXmlNodeHandler(tag, expectedToken, token, visitor, childStart, elementStart,
                handler.IncludeParserContext, handler.ChildHandler ?? "");
        if (elementStart != 0)
            return Native.RegisterXmlNodeHandlerWithElementSelector(tag, token, visitor, elementStart,
                handler.IncludeParserContext, handler.ChildHandler ?? "");
        if (childStart != 0)
            return Native.RegisterXmlNodeHandlerWithChildSelector(tag, token, visitor, childStart,
                handler.IncludeParserContext, handler.ChildHandler ?? "");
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

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int VisitXmlNodeStart(nuint token, XmlNodeView* view, nint destination, WriteXmlSelection writeChild) =>
        DispatchXmlNodeStart(token, view, destination, writeChild, null);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int VisitXmlElementStart(nuint token, XmlNodeView* view, nint destination,
        WriteXmlSelection writeChild, WriteXmlSelection writeElement) =>
        DispatchXmlNodeStart(token, view, destination, writeChild, writeElement);

    private static int DispatchXmlNodeStart(nuint token, XmlNodeView* view, nint destination,
        WriteXmlSelection writeChild, WriteXmlSelection writeElement)
    {
        using var scope = Host.EnterCallback();
        int creation = 0;
        try
        {
            var handler = Host.GetManagedXmlNodeHandler(token);
            if (handler is null) return 0;
            var opening = CopyXmlOpening(view, handler.IncludeParserContext);
            creation = CreateXmlNode(handler.OnStart, opening);
            if (handler.SelectElementTag?.Invoke(opening) is { } elementTag)
            {
                if (creation != (int)RmlXmlNodeCreation.CreateElement)
                    throw new RmlException("Selecting an XML element tag requires CreateElement.");
                var name = XmlUtf8.GetBytes(elementTag);
                fixed (byte* bytes = name)
                {
                    switch (writeElement(destination, bytes, (nuint)name.Length))
                    {
                        case -1: throw new OutOfMemoryException("Could not copy the selected XML element tag.");
                        case 0: throw new RmlException("The selected XML element tag requires its own element instancer and an ordinary parser frame.");
                    }
                }
            }
            var selection = handler.SelectChildHandler?.Invoke(opening) ?? default;
            if (selection.OverridesConfiguration)
            {
                if (selection.UsesHead && creation != (int)RmlXmlNodeCreation.UseParent)
                    throw new RmlException("Selecting the XML head handler requires UseParent.");
                if (selection.UsesTextArea && creation != (int)RmlXmlNodeCreation.UseParent)
                    throw new RmlException("Selecting the XML textarea handler requires UseParent.");
                var name = selection.Tag is { } tag ? XmlUtf8.GetBytes(tag) : [];
                fixed (byte* bytes = name)
                {
                    switch (writeChild(destination, bytes, (nuint)name.Length))
                    {
                        case -1: throw new OutOfMemoryException("Could not copy the selected XML child handler.");
                        case 0 when selection.UsesHead:
                            throw new RmlException("The registered XML head handler requires a direct child of the document head.");
                        case 0 when selection.UsesTextArea:
                            throw new RmlException("The registered XML textarea handler requires a direct child of a native textarea.");
                        case 0: throw new RmlException("The selected XML child handler must be a registered managed handler.");
                    }
                }
            }
            if (creation == (int)RmlXmlNodeCreation.CreateElement &&
                handler.TransformElementAttributes?.Invoke(opening) is { } attributes)
                WriteXmlElementAttributes(view, destination, attributes);
            return creation;
        }
        catch (Exception ex) { Host.Capture(ex); return writeElement == null ? creation : -1; }
    }

    private static void WriteXmlElementAttributes(XmlNodeView* view, nint destination, IReadOnlyDictionary<string, object?> attributes)
    {
        var copy = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in attributes)
        {
            var name = RmlUi.XmlName(key);
            if (name.AsSpan().IndexOfAny(" \t\r\n/<>=\"'".AsSpan()) >= 0)
                throw new ArgumentException("Expected a single XML attribute name.", nameof(attributes));
            copy.Add(name, value is string text ? RmlUi.Utf8Text(text) : value);
        }

        using var source = new GCHandle<AttributeTransfer>(new() { Values = copy });
        if (view->WriteAttributes(destination, GCHandle<AttributeTransfer>.ToIntPtr(source), &ReadDictionary) == 0)
            throw new RmlException("Could not copy the selected XML element attributes.");
    }

    private static RmlXmlElementStart CopyXmlOpening(XmlNodeView* view, bool includeContext)
    {
        var node = &view->Event;
        var location = new RmlXmlLocation(DecodeXml(view->Source, view->SourceLength), node->Line, node->OpenTagLine);
        return new(location, DecodeXml(node->Text, node->TextLength), CopyXmlAttributes(node))
        {
            ParserContext = includeContext ? CopyXmlParserContext(view->Context) : null,
        };
    }

    private static int CreateXmlNode(Func<RmlXmlElementStart, RmlXmlNodeCreation>? start, RmlXmlElementStart opening)
    {
        var creation = start?.Invoke(opening) ?? RmlXmlNodeCreation.CreateElement;
        if (!Enum.IsDefined(creation)) throw new InvalidOperationException("Unknown XML node creation action.");
        return (int)creation;
    }

    private static int DispatchXmlNode(RmlXmlNodeHandler handler, XmlNodeView* view)
    {
        var node = &view->Event;
        var location = new RmlXmlLocation(DecodeXml(view->Source, view->SourceLength), node->Line, node->OpenTagLine);
        var text = DecodeXml(node->Text, node->TextLength);
        switch (node->Kind)
        {
            case XmlEventKind.Start when handler.OnStart is { } start:
                return CreateXmlNode(start, new(location, text, CopyXmlAttributes(node))
                {
                    ParserContext = handler.IncludeParserContext ? CopyXmlParserContext(view->Context) : null,
                });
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

        return new(frame, CopyXmlHeader(context));
    }

    private static RmlXmlDocumentHeaderSnapshot CopyXmlHeader(XmlParserContextView* context)
    {
        var templates = new string[checked((int)context->TemplateCount)];
        for (var index = 0; index < templates.Length; index++)
            templates[index] = ReadXmlHeaderResource(context, XmlHeaderResourceKind.Template, index).Path.Read();

        return new RmlXmlDocumentHeaderSnapshot(
            context->HeaderSource.Read(), context->HeaderTitle.Read(), Array.AsReadOnly(templates),
            CopyXmlHeaderResources(context, XmlHeaderResourceKind.StyleSheet, context->StyleSheetCount),
            CopyXmlHeaderResources(context, XmlHeaderResourceKind.Script, context->ScriptCount));
    }

    private sealed class XmlHeaderCapture
    {
        internal RmlXmlDocumentHeaderSnapshot? Header;
    }

    internal static RmlXmlDocumentHeaderSnapshot? ParseDocumentHeader(RmlUi ui, nuint stream, string source)
    {
        var capture = new XmlHeaderCapture();
        using var lifetime = new GCHandle<XmlHeaderCapture>(capture);
        ui.Check(Native.ParseRmlDocumentHeader(stream, source, (nuint)GCHandle<XmlHeaderCapture>.ToIntPtr(lifetime),
            (nuint)(delegate* unmanaged[Cdecl]<nint, XmlParserContextView*, int>)&WriteDocumentHeader));
        return capture.Header;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteDocumentHeader(nint destination, XmlParserContextView* context)
    {
        using var scope = Host.EnterCallback();
        try
        {
            GCHandle<XmlHeaderCapture>.FromIntPtr(destination).Target!.Header = CopyXmlHeader(context);
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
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
