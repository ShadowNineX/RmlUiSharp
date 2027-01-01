using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlUi
{
    /// <summary>Registers a tag for a document root in this UI session.</summary>
    /// <param name="tag">A tag starting with a lowercase ASCII letter and containing only lowercase ASCII letters, digits, hyphens, or underscores.</param>
    /// <returns>This UI session.</returns>
    /// <remarks>
    /// Pass the tag to <see cref="RmlContext.CreateDocument(string)"/> to create an empty document,
    /// or set <see cref="RmlContext.DocumentsBaseTag"/> to use it when loading RML. The source RML still uses
    /// a <c>body</c> element for root attributes and children. The root is created by the active native body
    /// instancer, which also supplies Lua document behavior when Lua is enabled.
    /// Built-in document and control names are reserved. Ordinary elements use their usual instancers.
    /// </remarks>
    /// <exception cref="ArgumentException">The tag has an invalid spelling.</exception>
    /// <exception cref="RmlException">The tag is reserved or is already registered.</exception>
    public RmlUi RegisterDocumentRootTag(string tag)
    {
        Guard();
        Name(tag);
        if (tag[0] is not (>= 'a' and <= 'z') ||
            tag.Any(ch => ch is not (>= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_')))
            throw new ArgumentException("A document root tag must start with a lowercase ASCII letter and contain only lowercase ASCII letters, digits, hyphens, or underscores.", nameof(tag));
        Check(Native.RegisterDocumentRootTag(tag));
        return this;
    }
}
