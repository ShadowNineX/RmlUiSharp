using System.Numerics;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>One retained mesh in an ordered clip mask.</summary>
/// <param name="Geometry">Live geometry from the drawing context's native render manager.</param>
/// <param name="Operation">How the geometry affects the mask.</param>
/// <param name="Offset">Offset relative to the element's content box. The combined translation rounds to whole pixels.</param>
/// <param name="Transform">Optional finite transform to apply to this mask. Null uses identity.</param>
public readonly record struct RmlGeometryClipMask(RmlGeometry Geometry, RmlClipMaskOperation Operation,
    Vector2 Offset = default, Matrix4x4? Transform = null);

// Native operations copy mask spans and transforms synchronously. Retained masks borrow manager-owned geometry.
public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    /// <summary>Replaces the current scissor rectangle, or disables scissoring when passed null.</summary>
    /// <param name="region">Viewport-relative pixel bounds with nonnegative dimensions. Bounds are clamped to the viewport.</param>
    /// <remarks>This can widen an inherited scissor. Use <see cref="IntersectScissor"/> to narrow without replacing it.
    /// The enclosing layer or render callback restores its inherited scissor on exit.</remarks>
    public void SetScissor(RmlClip? region)
    {
        Guard();
        var bounds = region.GetValueOrDefault();
        if (bounds.Width < 0 || bounds.Height < 0) throw new ArgumentOutOfRangeException(nameof(region));
        uint initialFailure = _owner.CallbackFailureVersion;
        CheckDrawingChange(_operations->ReplaceScissor(_writer, region.HasValue ? 1 : 0,
            bounds.X, bounds.Y, bounds.Width, bounds.Height), initialFailure);
    }

    /// <summary>Replaces or intersects the active native clip mask using indexed triangles.</summary>
    /// <param name="operation">Either Set to keep the interior, SetInverse to keep the exterior, or Intersect to narrow an active mask.</param>
    /// <param name="vertices">The finite vertices copied into temporary native geometry.</param>
    /// <param name="indices">Indices defining triangles in the vertex buffer.</param>
    /// <param name="offset">Translation relative to the element's content box. The combined translation rounds to whole pixels.</param>
    /// <param name="transform">Optional finite transform to apply to the mask. Null uses the identity matrix.</param>
    /// <remarks>The renderer must support stencil or geometry masking. The enclosing layer or callback restores its inherited mask.
    /// Choose Set or SetInverse before intersecting when no mask is active.</remarks>
    public void ApplyClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
        Vector2 offset = default, Matrix4x4? transform = null)
    {
        Guard();
        if (!Enum.IsDefined(operation)) throw new ArgumentOutOfRangeException(nameof(operation));
        if (!float.IsFinite(offset.X) || !float.IsFinite(offset.Y)) throw new ArgumentOutOfRangeException(nameof(offset));
        RmlElementGeometry.Validate(vertices, indices);
        Matrix4x4 matrix = transform.GetValueOrDefault();
        foreach (float component in MemoryMarshal.CreateReadOnlySpan(ref matrix.M11, 16))
            if (!float.IsFinite(component)) throw new ArgumentOutOfRangeException(nameof(transform));

        uint initialFailure = _owner.CallbackFailureVersion;
        fixed (RmlVertex* v = vertices)
        fixed (int* i = indices)
            CheckDrawingChange(_operations->ApplyMask(_writer, (int)operation, v, (nuint)vertices.Length,
                i, (nuint)indices.Length, offset.X, offset.Y, transform.HasValue ? &matrix : null), initialFailure);
    }

    /// <summary>Replaces the current clip mask using geometry owned by this element's render manager.</summary>
    /// <param name="geometry">Live geometry from the same native render manager.</param>
    /// <param name="offset">Translation relative to the element's content box. The combined translation rounds to whole pixels.</param>
    /// <param name="inverse">Whether to keep pixels outside the geometry.</param>
    /// <remarks>The geometry can retain its compiled renderer handle between draws. The enclosing layer or callback
    /// restores its inherited mask on exit. Dispose the geometry outside the callback after its final use.</remarks>
    public void SetClipMask(RmlGeometry geometry, Vector2 offset = default, bool inverse = false)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(geometry);
        if (!float.IsFinite(offset.X) || !float.IsFinite(offset.Y)) throw new ArgumentOutOfRangeException(nameof(offset));
        var (manager, mesh) = geometry.GetDrawingIdentity(_owner);
        uint initialFailure = _owner.CallbackFailureVersion;
        CheckDrawingChange(_operations->SetGeometryMask(_writer, manager, mesh, inverse ? 1 : 0, offset.X, offset.Y), initialFailure);
    }

    /// <summary>Replaces the current clip mask with an ordered list of retained masks.</summary>
    /// <param name="masks">Begin with Set or SetInverse and follow with zero or more Intersect entries. An empty list clears the mask.</param>
    /// <remarks>Every mesh must belong to this draw's render manager. The list is applied as one native state update,
    /// reusing compiled geometry across draws. The enclosing layer or render callback restores its inherited mask.</remarks>
    public void SetClipMasks(scoped ReadOnlySpan<RmlGeometryClipMask> masks)
    {
        Guard();
        Span<RetainedMaskData> entries = masks.Length <= 16
            ? stackalloc RetainedMaskData[masks.Length] : new RetainedMaskData[masks.Length];
        for (int i = 0; i < masks.Length; i++)
        {
            var item = masks[i];
            ArgumentNullException.ThrowIfNull(item.Geometry, nameof(masks));
            bool validOperation = i == 0 ? item.Operation is RmlClipMaskOperation.Set or RmlClipMaskOperation.SetInverse
                : item.Operation == RmlClipMaskOperation.Intersect;
            if (!validOperation) throw new ArgumentException("The first mask must set clipping and subsequent masks must intersect it.", nameof(masks));
            if (!float.IsFinite(item.Offset.X) || !float.IsFinite(item.Offset.Y))
                throw new ArgumentException("Mask offsets must be finite.", nameof(masks));
            var matrix = item.Transform.GetValueOrDefault();
            foreach (float component in MemoryMarshal.CreateReadOnlySpan(ref matrix.M11, 16))
                if (!float.IsFinite(component)) throw new ArgumentException("Mask transforms must be finite.", nameof(masks));
            var (manager, mesh) = item.Geometry.GetDrawingIdentity(_owner);
            entries[i] = new(manager, mesh, item.Operation, item.Offset, item.Transform);
        }

        uint initialFailure = _owner.CallbackFailureVersion;
        fixed (RetainedMaskData* pointer = entries)
            CheckDrawingChange(_operations->SetGeometryMasks(_writer, pointer, (nuint)entries.Length), initialFailure);
    }

    /// <summary>Disables the current native clip mask until drawing state is restored or a new mask is applied.</summary>
    public void DisableClipMask()
    {
        Guard();
        uint initialFailure = _owner.CallbackFailureVersion;
        CheckDrawingChange(_operations->DisableMask(_writer), initialFailure);
    }

    private void CheckDrawingChange(int status, uint initialFailure)
    {
        if (status == 0 || initialFailure != _owner.CallbackFailureVersion)
            throw new RmlException("RmlUi could not change the custom element's clipping state.");
    }
}
