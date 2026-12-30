using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>An owned snapshot of one native clip-mask operation.</summary>
/// <param name="Operation">The operation to apply in list order.</param>
/// <param name="Translation">The absolute offset in render-target pixels, before applying <paramref name="Transform"/>.</param>
/// <param name="Transform">The mask transform, or null when the operation uses the identity transform.</param>
/// <param name="Mesh">The mask's vertices and indices in its local coordinates.</param>
public sealed record RmlElementClipMaskSnapshot(
    RmlClipMaskOperation Operation, Vector2 Translation, Matrix4x4? Transform, RmlMesh Mesh);

/// <summary>An element's computed clipping region and mask geometry.</summary>
/// <param name="Scissor">The native window-space rectangle when one applies.</param>
/// <param name="Masks">The owned clip-mask operations in native order. Masks can apply without a scissor.</param>
public sealed record RmlElementClippingSnapshot(RmlClip? Scissor, IReadOnlyList<RmlElementClipMaskSnapshot> Masks);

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

    /// <summary>Queries the native clipping region and mask geometry for an element in the current render pass.</summary>
    /// <param name="target">An attached element in the same context and render manager.</param>
    /// <param name="forceClipSelf">Includes the target's border area along with any ancestor clip.</param>
    /// <returns>An owned snapshot, or null when the target is unavailable or has yet to render in this pass.</returns>
    /// <remarks>The query can prepare native mesh caches. It leaves the applied drawing state intact, with no renderer calls.
    /// The returned scissor describes the element before any restriction from the active render layer.</remarks>
    public RmlElementClippingSnapshot? GetElementClipping(RmlElement target, bool forceClipSelf = false)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(target);
        long id = target.GetRenderStateTargetId(_owner);
        if (id == 0) return null;

        var capture = new ClipMaskCapture();
        using var lifetime = new GCHandle<ClipMaskCapture>(capture);
        RmlClip scissor = default;
        int status = _operations->QueryTargetClip(_writer, id, forceClipSelf ? 1 : 0, &scissor,
            GCHandle<ClipMaskCapture>.ToIntPtr(lifetime), &CaptureClipMask);
        if (capture.Error is { } error) ExceptionDispatchInfo.Throw(error);
        if (status < 0) throw new RmlException("RmlUi could not query the element's clipping region.");
        return status == 0 ? null : new(status == 2 ? scissor : null, capture.Masks.AsReadOnly());
    }

    private sealed class ClipMaskCapture
    {
        internal List<RmlElementClipMaskSnapshot> Masks { get; } = [];
        internal Exception? Error { get; set; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int CaptureClipMask(nint destination, ElementClipMaskData* data)
    {
        ClipMaskCapture? capture = null;
        try
        {
            capture = GCHandle<ClipMaskCapture>.FromIntPtr(destination).Target!;
            capture.Masks.Add(data->Snapshot());
            return 1;
        }
        catch (Exception ex)
        {
            if (capture is not null) capture.Error = ex;
            return 0;
        }
    }
}
