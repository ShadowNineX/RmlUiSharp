using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlElement
{
    internal bool MatchesExtensionElement(string plugin, Func<nuint> operation)
    {
        var id = Id;
        return Ui.HasPlugin(plugin) && Ui.Check(Native.RunExtensionElementOperation(id, operation())) == 1;
    }

    internal RmlElement EnsureExtensionSourceLoaded(string plugin, Func<nuint> operation)
    {
        var id = Id;
        if (!Ui.HasPlugin(plugin))
            throw new InvalidOperationException($"The {plugin} extension was not enabled for this session.");
        var result = Ui.Check(Native.RunExtensionElementOperation(id, operation()));
        if (result == 0)
            throw new InvalidOperationException($"The element was not created by the {plugin} extension.");
        if (result == 2)
            throw new InvalidOperationException("Attach the element to a live document before loading its source.");
        return this;
    }
}
