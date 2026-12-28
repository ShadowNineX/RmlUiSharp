using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlElement
{
    /// <summary>Applies new nonstructural data view and controller attributes on this model-bound element.</summary>
    /// <returns>Whether RmlUi attached a new view or controller.</returns>
    /// <remarks>Use after adding a binding attribute to an element already attached to a data model.
    /// Existing bindings retain their original expressions and are released when the element detaches.
    /// Structural bindings are installed during normal attachment. This operation skips their owning elements.
    /// Call the context's update method to run new views.</remarks>
    public bool ApplyDataViewsAndControllers() => Ui.Check(Native.ApplyDataViewsControllers(Id)) != 0;
}
