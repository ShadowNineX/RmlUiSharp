using System.Numerics;

namespace RmlUiSharp;

// The file source is pinned while native synchronously resolves and draws the mesh.
public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    /// <summary>Draws manager-owned geometry, resolving its optional file texture relative to this document.</summary>
    /// <param name="geometry">Live geometry from this element's native render manager.</param>
    public void Draw(RmlGeometry geometry) => DrawManagerGeometry(geometry, null, null);

    /// <summary>Draws manager-owned geometry at an offset within the current drawing state.</summary>
    /// <param name="geometry">Live geometry from this element's native render manager.</param>
    /// <param name="offset">Translation relative to the element's content box. The combined translation rounds to whole pixels.</param>
    /// <param name="shader">Optional compiled shader from the same render manager.</param>
    /// <param name="texture">Optional callback texture from the same render manager. It takes precedence over the mesh's file source.</param>
    /// <returns>False if the callback texture is unavailable and nothing was drawn.</returns>
    public bool DrawAt(RmlGeometry geometry, Vector2 offset, RmlCompiledShader? shader = null, RmlCallbackTexture? texture = null) =>
        DrawManagerGeometry(geometry, texture, shader, offset);

    /// <summary>Draws manager-owned geometry with an explicit callback texture.</summary>
    /// <param name="texture">A live callback texture from the same native render manager.</param>
    /// <param name="geometry">Live geometry from this manager. The explicit texture takes precedence over its file source.</param>
    /// <returns>False if the callback texture is unavailable and nothing was drawn.</returns>
    public bool DrawWithTexture(RmlCallbackTexture texture, RmlGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(texture);
        return DrawManagerGeometry(geometry, texture, null);
    }

    /// <summary>Draws manager-owned geometry with a borrowed file texture from the same render manager.</summary>
    /// <param name="texture">A live view whose declaring source resolves the file texture.</param>
    /// <param name="geometry">Live geometry from this manager. The explicit view takes precedence over its file source.</param>
    /// <param name="offset">Translation relative to the element's content box. The combined translation rounds to whole pixels.</param>
    /// <param name="shader">Optional compiled shader from the same render manager.</param>
    /// <returns>False if the file texture is unavailable and nothing was drawn.</returns>
    public bool DrawWithFileTexture(RmlTextureView texture, RmlGeometry geometry, Vector2 offset = default,
        RmlCompiledShader? shader = null)
    {
        ArgumentNullException.ThrowIfNull(texture);
        return DrawManagerGeometry(geometry, null, shader, offset, texture);
    }

    /// <summary>Draws manager-owned geometry with a compiled shader.</summary>
    /// <param name="shader">A live shader from this element's native render manager.</param>
    /// <param name="geometry">Live geometry from the same manager. A file texture resolves relative to this document.</param>
    public void DrawWithShader(RmlCompiledShader shader, RmlGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(shader);
        DrawManagerGeometry(geometry, null, shader);
    }

    /// <summary>Draws manager-owned geometry with a compiled shader and explicit callback texture.</summary>
    /// <param name="shader">A live shader from this element's native render manager.</param>
    /// <param name="geometry">Live geometry from the same manager.</param>
    /// <param name="texture">A live callback texture from the same manager. It takes precedence over the file source.</param>
    /// <returns>False if the callback texture is unavailable and nothing was drawn.</returns>
    public bool DrawWithShader(RmlCompiledShader shader, RmlGeometry geometry, RmlCallbackTexture texture)
    {
        ArgumentNullException.ThrowIfNull(shader);
        ArgumentNullException.ThrowIfNull(texture);
        return DrawManagerGeometry(geometry, texture, shader);
    }

    private bool DrawManagerGeometry(RmlGeometry geometry, RmlCallbackTexture? texture, RmlCompiledShader? shader,
        Vector2 offset = default, RmlTextureView? fileTexture = null)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(geometry);
        if (!float.IsFinite(offset.X) || !float.IsFinite(offset.Y)) throw new ArgumentOutOfRangeException(nameof(offset));
        var (manager, mesh) = geometry.GetDrawingIdentity(_owner);
        var (textureManager, textureId) = texture?.GetDrawingIdentity(_owner) ?? default;
        long shaderId = shader?.GetDrawHandle(_owner) ?? 0;
        ReadOnlySpan<byte> source = texture is null ? geometry.Mesh.Source : [];
        ReadOnlySpan<byte> definition = [];
        if (fileTexture is not null)
        {
            textureManager = fileTexture.Manager.GetTextureDrawingIdentity(_owner);
            source = fileTexture.SourceUtf8;
            definition = fileTexture.DefinitionUtf8;
        }
        fixed (byte* path = source)
        fixed (byte* declaringSource = definition)
        {
            int status = _operations->DrawManagerGeometry(_writer, manager, mesh, shaderId, textureManager, textureId,
                path, (nuint)source.Length, declaringSource, (nuint)definition.Length, offset.X, offset.Y);
            if (status < 0) throw new RmlException("RmlUi rejected the geometry, texture or shader for this render manager.");
            return status != 0;
        }
    }
}
