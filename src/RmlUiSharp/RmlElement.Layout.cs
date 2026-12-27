using System.Numerics;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A snapshot of an element's computed layout in pixels.</summary>
/// <param name="Client">Client offsets from the border edge and client area size.</param>
/// <param name="Offset">Offsets from the offset parent and border-box size.</param>
/// <param name="ScrollSize">Scrollable content width and height including padding.</param>
/// <param name="ContainingBlock">Width and height of the containing block.</param>
/// <param name="Baseline">Baseline offset upwards from the bottom margin edge.</param>
/// <param name="ZIndex">Computed z-index.</param>
/// <param name="LineHeight">Computed line height.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlElementLayout(RmlBounds Client, RmlBounds Offset, Vector2 ScrollSize,
    Vector2 ContainingBlock, float Baseline, float ZIndex, float LineHeight);

public sealed partial class RmlElement
{
    /// <summary>Gets a snapshot of the element's computed layout.</summary>
    /// <remarks>Update the context after changes before inspecting its layout.</remarks>
    public RmlElementLayout Layout
    {
        get { Ui.Check(Native.ElementLayout(Id, out var value)); return value; }
    }

    /// <summary>Gets an element's intrinsic dimensions and width-to-height ratio when available.</summary>
    /// <param name="dimensions">Intrinsic width and height in pixels when available.</param>
    /// <param name="ratio">Intrinsic width-to-height ratio when available.</param>
    /// <returns>Whether the element has intrinsic dimensions.</returns>
    public bool TryGetIntrinsicDimensions(out Vector2 dimensions, out float ratio) =>
        Ui.Check(Native.IntrinsicDimensions(Id, out dimensions, out ratio)) != 0;

    /// <summary>Projects a screen-space point in pixels onto the element's plane.</summary>
    /// <remarks>RmlUi prepares transform state while rendering. Render the updated context before projecting a changed transform.</remarks>
    /// <param name="point">Point in screen pixels.</param>
    /// <param name="projected">Projected point, or default if projection fails.</param>
    /// <returns>False if the transform cannot project the point onto the element's plane.</returns>
    public bool TryProject(Vector2 point, out Vector2 projected)
    {
        bool success = Ui.Check(Native.ProjectPoint(Id, ref point)) != 0;
        projected = success ? point : default;
        return success;
    }
}
