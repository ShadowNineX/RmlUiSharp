using System.Numerics;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>An owned snapshot of one operation in a custom element's active clip mask.</summary>
/// <param name="Operation">The operation to apply in list order.</param>
/// <param name="Translation">The absolute offset in render-target pixels, before applying <paramref name="Transform"/>.</param>
/// <param name="Transform">The mask transform, or null when the operation uses the identity transform.</param>
/// <param name="Mesh">The mask's vertices and indices in its local coordinates.</param>
public sealed record RmlElementClipMaskSnapshot(
    RmlClipMaskOperation Operation, Vector2 Translation, Matrix4x4? Transform, RmlMesh Mesh);

public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    /// <summary>Copies the active clip-mask operations and their meshes in renderer order.</summary>
    /// <returns>Owned snapshots, or an empty list when no clip mask is active. The current scissor is available through <see cref="State"/>.</returns>
    /// <remarks>Call during this element's render callback. This reads the render manager's already-applied clip mask, including inherited
    /// and custom masks. It does not update clipping or submit renderer work. The returned mesh data can be used after the callback.</remarks>
    public IReadOnlyList<RmlElementClipMaskSnapshot> GetActiveClipMasks()
    {
        Guard();
        ElementClipMaskData data = default;
        var status = _operations->ReadActiveClipMask(_writer, 0, &data);
        if (status == 0) return Array.Empty<RmlElementClipMaskSnapshot>();

        var masks = new List<RmlElementClipMaskSnapshot>();
        do
        {
            if (status < 0) throw new RmlException("The active clip mask is unavailable.");
            masks.Add(data.Snapshot());
            status = _operations->ReadActiveClipMask(_writer, (nuint)masks.Count, &data);
        } while (status != 0);
        return masks.AsReadOnly();
    }
}
