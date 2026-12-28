namespace RmlUiSharp;

// Pins the validated mesh buffers only while the native callback is active.
public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    /// <summary>Draws indexed triangles with a native callback texture in the element's content coordinates.</summary>
    /// <param name="texture">A live callback texture owned by this element's render manager.</param>
    /// <param name="vertices">The finite vertices to copy synchronously.</param>
    /// <param name="indices">Nonempty triangle indices into <paramref name="vertices"/>.</param>
    /// <returns>False if the texture generator supplied no handle and nothing was drawn.</returns>
    public bool DrawWithTexture(RmlCallbackTexture texture, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(texture);
        RmlElementGeometry.Validate(vertices, indices);
        return DrawCallbackTexture(texture, 0, vertices, indices);
    }

    /// <summary>Draws retained geometry with a native callback texture in the element's content coordinates.</summary>
    /// <param name="texture">A live callback texture owned by this element's render manager.</param>
    /// <param name="geometry">The retained mesh. The callback texture supplies this draw's image.</param>
    /// <returns>False if the texture generator supplied no handle and nothing was drawn.</returns>
    /// <remarks>The retained mesh does not keep the texture alive. An unavailable upload can be retried on a later draw.</remarks>
    public bool DrawWithTexture(RmlCallbackTexture texture, RmlElementGeometry geometry)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentNullException.ThrowIfNull(geometry);
        return DrawCallbackTexture(texture, geometry.Id, geometry.Vertices, geometry.Indices);
    }

    private bool DrawCallbackTexture(RmlCallbackTexture texture, ulong mesh, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
    {
        var (manager, id) = texture.GetDrawingIdentity(_owner);
        fixed (RmlVertex* v = vertices)
        fixed (int* i = indices)
        {
            int status = _operations->DrawCallbackTexture(_writer, manager, id, mesh, v, (nuint)vertices.Length, i, (nuint)indices.Length);
            if (status < 0) throw new RmlException("RmlUi rejected the callback texture or its geometry. Check that the managers match.");
            return status != 0;
        }
    }
}
