namespace RmlUiSharp;

// Draw pins the geometry and texture source only while native code copies or uses them.
public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    /// <summary>Draws indexed triangles in this element's content coordinates with a compiled shader.</summary>
    /// <param name="shader">A shader compiled on this element's native render manager.</param>
    /// <param name="vertices">The vertices to copy into temporary native geometry.</param>
    /// <param name="indices">Indices defining triangles in the vertex buffer.</param>
    /// <param name="textureSource">Optional file texture resolved against the document.</param>
    public void DrawWithShader(RmlCompiledShader shader, ReadOnlySpan<RmlVertex> vertices,
        ReadOnlySpan<int> indices, string? textureSource = null)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(shader);
        RmlElementGeometry.Validate(vertices, indices);
        DrawWithShader(shader.GetDrawHandle(_owner), 0, vertices, indices, RmlElementGeometry.EncodeSource(textureSource));
    }

    /// <summary>Draws a retained mesh with a compiled shader and reuses the element's native geometry cache.</summary>
    /// <param name="shader">A shader compiled on this element's native render manager.</param>
    /// <param name="geometry">The retained mesh description, including its optional file texture.</param>
    /// <remarks>The cache stores the geometry separately. A later draw may choose another shader or draw the mesh without one.</remarks>
    public void DrawWithShader(RmlCompiledShader shader, RmlElementGeometry geometry)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(shader);
        ArgumentNullException.ThrowIfNull(geometry);
        DrawWithShader(shader.GetDrawHandle(_owner), geometry.Id, geometry.Vertices, geometry.Indices, geometry.Source);
    }

    private void DrawWithShader(long shader, ulong id, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
        ReadOnlySpan<byte> source)
    {
        fixed (RmlVertex* v = vertices)
        fixed (int* i = indices)
        fixed (byte* s = source)
            if (_operations->DrawShader(_writer, shader, id, v, (nuint)vertices.Length, i, (nuint)indices.Length,
                s, (nuint)source.Length) == 0)
                throw new RmlException("RmlUi rejected the shader, geometry or texture for this render manager.");
    }
}
