using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlElement
{
    /// <summary>Instantiates a parsed decorator list using this element's native stylesheet and render manager.</summary>
    /// <param name="declaration">A parsed <c>decorator</c> or <c>mask-image</c> property from this session.</param>
    /// <returns>The number of instances. Zero means the declaration is empty or native instancing failed.</returns>
    /// <remarks>Use this to warm the stylesheet's native decorator cache before painting. Named rules resolve against the active
    /// stylesheet. Relative resources use the declaration's source, or the document source when the declaration has no source.
    /// The call can invoke custom factories. It does not set the property, generate per-element geometry, or draw anything.
    /// RmlUi owns the instances and can reuse them during subsequent painting. For cacheable declarations the
    /// stylesheet can retain an empty list after a factory declines or throws. Retry with a fresh compiled stylesheet.</remarks>
    /// <exception cref="ArgumentException">The declaration is the wrong property type or belongs to another session.</exception>
    /// <exception cref="RmlException">The element has no compiled stylesheet or render manager.</exception>
    public int InstanceDecorators(RmlParsedProperty declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        if (declaration.Id is not (RmlPropertyId.Decorator or RmlPropertyId.MaskImage))
            throw new ArgumentException("Expected a parsed decorator or mask-image declaration.", nameof(declaration));

        return checked((int)Ui.Check(Native.InstanceElementDecorators(Id, declaration.GetHandle(Ui))));
    }
}
