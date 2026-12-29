using System.Runtime.InteropServices;
using RmlUiSharp.Interop;
using Attributes = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace RmlUiSharp;

public sealed partial class RmlUi
{
    /// <summary>Checks whether a data view controls its element's child structure.</summary>
    /// <param name="typeName">View name without the data- prefix, such as <c>for</c>.</param>
    public bool IsStructuralDataView(string typeName)
    {
        Guard();
        return Check(Native.IsStructuralDataView(Name(typeName))) != 0;
    }

    /// <summary>Gets a snapshot of registered structural view attributes, including their data- prefix.</summary>
    public IReadOnlyList<string> GetStructuralDataViewAttributeNames()
    {
        Guard();
        var names = new string[checked((int)Check(Native.StructuralAttributeCount()))];
        for (int i = 0; i < names.Length; i++)
            names[i] = Read(Native.StructuralAttributeAt(i));
        return Array.AsReadOnly(names);
    }
}

public sealed partial class RmlElement
{
    /// <summary>Creates a detached element using RmlUi's factory and this element as the proposed parent.</summary>
    /// <param name="instancer">Registered instancer name. RmlUi falls back to its wildcard instancer for unknown names.</param>
    /// <param name="tag">Tag name given to the new element.</param>
    /// <param name="attributes">Initial attributes available to the instancer during creation.</param>
    /// <returns>A detached root. Insert it into the document or call <see cref="ReleaseDetached"/>.</returns>
    public RmlElement InstanceElement(string instancer, string tag, Attributes? attributes = null)
    {
        var parent = Id;
        RmlUi.Name(instancer);
        RmlUi.Name(tag);
        using var source = attributes is null ? default : new GCHandle<Attributes>(attributes);
        var address = attributes is null ? 0 : (nuint)GCHandle<Attributes>.ToIntPtr(source);
        return _document.FinishDetached(Native.InstanceElement(parent, instancer, tag, address));
    }

    /// <summary>Creates a detached element with a structural data view and an unparsed child template.</summary>
    /// <param name="tag">Element tag and native instancer name.</param>
    /// <param name="typeName">Registered structural view type without the data- prefix, such as <c>for</c>.</param>
    /// <param name="expression">Expression to evaluate when the element is attached to a data model.</param>
    /// <param name="template">Trusted RML that the view can instantiate when it updates.</param>
    /// <param name="attributes">Additional initial attributes. The structural binding and its template are supplied separately.</param>
    /// <returns>A detached root. Insert it into the document or call <see cref="ReleaseDetached"/>.</returns>
    /// <remarks>The returned node has no template children before attachment. The view is installed through the normal
    /// model attachment path and runs on a subsequent context update.</remarks>
    public RmlElement InstanceStructuralDataElement(string tag, string typeName, string expression, string template,
        Attributes? attributes = null)
    {
        _ = Id;
        RmlUi.Name(tag);
        if (!Ui.IsStructuralDataView(typeName))
            throw new ArgumentException("The view type is not registered as structural.", nameof(typeName));
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        RmlUi.Utf8Text(expression);
        RmlUi.Utf8Text(template);

        const string templateAttribute = "rmlui-inner-rml";
        var initial = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["data-" + typeName] = expression,
            [templateAttribute] = template
        };
        if (attributes is not null)
        {
            var structuralAttributes = Ui.GetStructuralDataViewAttributeNames();
            using (Ui.EnterCallback())
            {
                foreach (var (name, value) in attributes)
                {
                    if (name == templateAttribute || structuralAttributes.Any(attribute =>
                        name == attribute || name.StartsWith(attribute + "-", StringComparison.Ordinal)))
                        throw new ArgumentException("Structural view attributes are supplied by the factory method.", nameof(attributes));
                    initial.Add(name, value);
                }
            }
        }

        return InstanceElement(tag, tag, initial);
    }

    /// <summary>Translates text and appends the resulting RML or text nodes using RmlUi's factory.</summary>
    /// <remarks>Input and translated strings can contain markup and binding expressions. Use a text node for literal text.</remarks>
    /// <returns>The native factory's parsing result. Whitespace alone can succeed without adding a child.</returns>
    public bool InstanceElementText(string text) => Ui.Check(Native.InstanceElementText(Id, RmlUi.Text(text))) != 0;

    /// <summary>Parses an RML stream into this element without removing its existing children.</summary>
    /// <param name="stream">Readable UTF-8 RML starting at the current position. The caller retains ownership.</param>
    /// <param name="sourceUrl">Source URL for parser diagnostics and relative paths. Overrides an <see cref="RmlMemoryStream"/> source URL or <see cref="FileStream"/> name when supplied.</param>
    /// <returns>The native factory's result. Parser diagnostics can still be emitted for malformed RML.</returns>
    public bool InstanceElementStream(Stream stream, string? sourceUrl = null)
    {
        var parent = Id;
        ArgumentNullException.ThrowIfNull(stream);
        string source;
        nuint handle;
        using (Ui.EnterCallback())
        {
            source = RmlContext.StreamSourceUrl(stream, sourceUrl);
            handle = Ui.Streams.Open(stream, owned: false);
        }
        try { return Ui.Check(Native.InstanceElementStream(parent, handle, source)) != 0; }
        finally { Ui.Streams.Close(handle); }
    }
}
