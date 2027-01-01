using System.Numerics;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Draws a decorator during a native paint pass with a temporary render context.</summary>
/// <param name="context">The scoped decorator drawing context.</param>
public delegate void RmlDecoratorRenderCallback(scoped RmlDecoratorRenderContext context);

/// <summary>Configures per-frame rendering for a custom decorator.</summary>
public static class RmlCustomDecoratorExtensions
{
    /// <summary>Uses the callback to draw the decorator's retained meshes each frame.</summary>
    /// <param name="decorator">Decorator supplying the retained meshes and release callback.</param>
    /// <param name="draw">Frame callback that chooses which meshes to draw and their drawing state.</param>
    /// <returns>A decorator to return from either decorator factory API.</returns>
    /// <remarks>Generate at least one mesh or attach element data to receive the frame callback. Use
    /// <see cref="RmlDecoratorRenderContext.DrawRetainedGeometry"/> to replay all generated meshes.</remarks>
    public static IRmlCustomDecorator WithRenderCallback(this IRmlCustomDecorator decorator, RmlDecoratorRenderCallback draw)
    {
        ArgumentNullException.ThrowIfNull(decorator);
        ArgumentNullException.ThrowIfNull(draw);
        var generator = decorator is RenderedDecorator existing ? existing.Generator : decorator;
        return new RenderedDecorator(generator, draw);
    }

    internal sealed class RenderedDecorator(IRmlCustomDecorator generator, RmlDecoratorRenderCallback draw) : IRmlCustomDecorator
    {
        internal IRmlCustomDecorator Generator { get; } = generator;
        public void GenerateGeometry(RmlDecoratorGeometryContext context) => Generator.GenerateGeometry(context);
        public void OnRelease() => Generator.OnRelease();
        internal void Draw(scoped RmlDecoratorRenderContext context) => draw(context);
    }
}

/// <summary>Scoped drawing state and retained meshes for a decorator frame callback.</summary>
/// <remarks>The meshes remain owned by the native decorator. Scissor and transform changes are restored
/// when the callback returns. Use this context for draw operations inside the callback.</remarks>
public readonly unsafe ref struct RmlDecoratorRenderContext // sonda-ignore: cs/unsafe-code
{
    private readonly nint _writer;
    private readonly DecoratorRenderOperations* _operations;
    private readonly RmlUi _owner;

    internal RmlDecoratorRenderContext(RmlBoxArea area, Vector2 size, double elapsedTime, int meshCount, nint writer,
        DecoratorRenderOperations* operations, RmlUi owner, object? elementData)
    {
        (Area, Size, ElapsedTime, MeshCount) = (area, size, elapsedTime, meshCount);
        _writer = writer;
        _operations = operations;
        _owner = owner;
        ElementData = elementData;
    }

    /// <summary>Gets the paint box used to generate the retained meshes.</summary>
    public RmlBoxArea Area { get; }
    /// <summary>Gets the dimensions supplied to the geometry generator.</summary>
    public Vector2 Size { get; }
    /// <summary>Gets the native system clock at this draw, in seconds.</summary>
    public double ElapsedTime { get; }
    /// <summary>Gets the number of retained meshes in generation order.</summary>
    public int MeshCount { get; }
    /// <summary>Gets the object attached when this paint box was generated, if any.</summary>
    /// <remarks>The decorator may release this object's resources when RmlUi replaces or destroys the paint-box data.</remarks>
    public object? ElementData { get; }

    /// <summary>Gets the current transform for the decorator draw.</summary>
    public Matrix4x4 Transform
    {
        get
        {
            Guard();
            Matrix4x4 matrix = default;
            _operations->ReadTransform(_writer, &matrix);
            return matrix;
        }
    }

    /// <summary>Sets the finite transform applied to subsequent retained draws.</summary>
    /// <returns>This drawing context.</returns>
    public RmlDecoratorRenderContext SetTransform(Matrix4x4 transform)
    {
        Guard();
        foreach (float component in MemoryMarshal.CreateReadOnlySpan(ref transform.M11, 16))
            if (!float.IsFinite(component)) throw new ArgumentOutOfRangeException(nameof(transform));
        uint initialFailure = _owner.CallbackFailureVersion;
        Check(_operations->SetTransform(_writer, &transform), initialFailure);
        return this;
    }

    /// <summary>Intersects the existing scissor with a viewport-relative pixel rectangle.</summary>
    /// <returns>This drawing context.</returns>
    public RmlDecoratorRenderContext IntersectScissor(RmlClip region)
    {
        Guard();
        if (region.Width < 0 || region.Height < 0) throw new ArgumentOutOfRangeException(nameof(region));
        uint initialFailure = _owner.CallbackFailureVersion;
        Check(_operations->IntersectScissor(_writer, region.X, region.Y, region.Width, region.Height), initialFailure);
        return this;
    }

    /// <summary>Draws every retained mesh, offset from its generated paint-box position.</summary>
    public void DrawRetainedGeometry(Vector2 offset = default) => Draw(-1, offset);

    /// <summary>Draws one retained mesh by its zero-based generation index.</summary>
    public void DrawRetainedMesh(int index, Vector2 offset = default)
    {
        Guard();
        ValidateMeshIndex(index);
        Draw(index, offset);
    }

    /// <summary>Draws a retained mesh with an explicit file texture for this draw.</summary>
    /// <param name="index">The zero-based generation index.</param>
    /// <param name="texture">A live file texture view from the same native render manager.</param>
    /// <param name="offset">The offset from the generated paint-box position. The combined translation rounds to whole pixels.</param>
    /// <returns>False if the file texture is unavailable and nothing was drawn.</returns>
    /// <remarks>The retained mesh keeps the texture supplied during geometry generation for ordinary draws.</remarks>
    public bool DrawRetainedMeshWithFileTexture(int index, RmlTextureView texture, Vector2 offset = default)
    {
        Guard();
        ValidateMeshIndex(index);
        ArgumentNullException.ThrowIfNull(texture);
        ValidateOffset(offset);
        long manager = texture.Manager.GetTextureDrawingIdentity(_owner);
        var source = texture.SourceUtf8;
        var definition = texture.DefinitionUtf8;
        uint initialFailure = _owner.CallbackFailureVersion;
        fixed (byte* path = source)
        fixed (byte* declaringSource = definition)
        {
            int status = _operations->DrawFileTexture(_writer, index, manager, path, (nuint)source.Length,
                declaringSource, (nuint)definition.Length, offset.X, offset.Y);
            if (status < 0 || initialFailure != _owner.CallbackFailureVersion)
                throw new RmlException("RmlUi could not draw the retained decorator mesh with this file texture.");
            return status != 0;
        }
    }

    /// <summary>Draws a retained mesh with a callback texture for this draw only.</summary>
    /// <param name="index">The zero-based generation index.</param>
    /// <param name="texture">A live callback texture from the same native render manager.</param>
    /// <param name="offset">The offset from the generated paint-box position. The combined translation rounds to whole pixels.</param>
    /// <returns>False if the texture has no available upload and nothing was drawn.</returns>
    /// <remarks>Obtain the texture before rendering. Use this method only during the decorator frame callback.
    /// The texture factory may run synchronously inside the draw. Neither callback may re-enter the UI session.
    /// The mesh keeps its original texture and does not retain this one.</remarks>
    public bool DrawRetainedMeshWithTexture(int index, RmlCallbackTexture texture, Vector2 offset = default)
    {
        Guard();
        ValidateMeshIndex(index);
        ArgumentNullException.ThrowIfNull(texture);
        ValidateOffset(offset);
        var (manager, id) = texture.GetDrawingIdentity(_owner);
        uint initialFailure = _owner.CallbackFailureVersion;
        int status = _operations->DrawCallbackTexture(_writer, index, manager, id, offset.X, offset.Y);
        if (status < 0 || initialFailure != _owner.CallbackFailureVersion)
            throw new RmlException("RmlUi could not draw the retained decorator mesh with this callback texture.");
        return status != 0;
    }

    /// <summary>Draws a retained mesh with a compiled shader and the mesh's original optional texture.</summary>
    /// <param name="index">The zero-based generation index.</param>
    /// <param name="shader">A live shader compiled by the same native render manager.</param>
    /// <param name="offset">The offset from the generated paint-box position. The combined translation rounds to whole pixels.</param>
    /// <remarks>Compile and dispose the shader outside the frame callback. The mesh borrows the shader
    /// only for this draw. An untextured mesh supplies a zero texture handle to the renderer.</remarks>
    public void DrawRetainedMeshWithShader(int index, RmlCompiledShader shader, Vector2 offset = default)
    {
        Guard();
        ValidateMeshIndex(index);
        ArgumentNullException.ThrowIfNull(shader);
        ValidateOffset(offset);
        long id = shader.GetDrawHandle(_owner);
        uint initialFailure = _owner.CallbackFailureVersion;
        Check(_operations->DrawShader(_writer, index, id, offset.X, offset.Y), initialFailure);
    }

    /// <summary>Draws a retained mesh with a compiled shader and an explicit callback texture.</summary>
    /// <param name="index">The zero-based generation index.</param>
    /// <param name="texture">A live callback texture from the same render manager as the mesh.</param>
    /// <param name="shader">A live shader from the same render manager as the mesh.</param>
    /// <param name="offset">The offset from the paint-box position. The combined translation rounds to whole pixels.</param>
    /// <returns>False if the callback texture is unavailable and nothing was drawn.</returns>
    /// <remarks>The draw borrows both resources. The mesh retains its original texture for later draws.</remarks>
    public bool DrawRetainedMeshWithTextureAndShader(int index, RmlCallbackTexture texture, RmlCompiledShader shader,
        Vector2 offset = default)
    {
        Guard();
        ValidateMeshIndex(index);
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentNullException.ThrowIfNull(shader);
        ValidateOffset(offset);
        var (manager, textureId) = texture.GetDrawingIdentity(_owner);
        return DrawWithTextureAndShader(index, shader.GetDrawHandle(_owner), manager, textureId, [], [], offset);
    }

    /// <summary>Draws a retained mesh with a compiled shader and an explicit file texture.</summary>
    /// <param name="index">The zero-based generation index.</param>
    /// <param name="texture">A live file texture view from the same render manager as the mesh.</param>
    /// <param name="shader">A live shader from the same render manager as the mesh.</param>
    /// <param name="offset">The offset from the paint-box position. The combined translation rounds to whole pixels.</param>
    /// <returns>False if the file texture is unavailable and nothing was drawn.</returns>
    /// <remarks>The file texture resolves against its declaring source. The draw borrows both resources.</remarks>
    public bool DrawRetainedMeshWithTextureAndShader(int index, RmlTextureView texture, RmlCompiledShader shader,
        Vector2 offset = default)
    {
        Guard();
        ValidateMeshIndex(index);
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentNullException.ThrowIfNull(shader);
        ValidateOffset(offset);
        long manager = texture.Manager.GetTextureDrawingIdentity(_owner);
        return DrawWithTextureAndShader(index, shader.GetDrawHandle(_owner), manager, 0,
            texture.SourceUtf8, texture.DefinitionUtf8, offset);
    }

    private bool DrawWithTextureAndShader(int index, long shader, long manager, long texture, ReadOnlySpan<byte> source,
        ReadOnlySpan<byte> definition, Vector2 offset)
    {
        uint initialFailure = _owner.CallbackFailureVersion;
        fixed (byte* path = source)
        fixed (byte* declaringSource = definition)
        {
            int status = Native.DrawDecoratorTextureWithShader(_writer, index, shader, manager, texture,
                path, (nuint)source.Length, declaringSource, (nuint)definition.Length, offset.X, offset.Y);
            if (status < 0 || initialFailure != _owner.CallbackFailureVersion)
                throw new RmlException("RmlUi could not draw the retained decorator mesh with this texture and shader.");
            return status != 0;
        }
    }

    /// <summary>Draws one retained mesh with its original texture into a temporary layer, then blends the filtered result onto the current target.</summary>
    /// <param name="index">The zero-based generation index.</param>
    /// <param name="filters">One or more live filters compiled by the same render manager, in application order.</param>
    /// <param name="offset">The offset from the generated paint-box position. The combined translation rounds to whole pixels.</param>
    /// <returns>False without drawing if the clip is empty or the renderer cannot supply a usable layer.</returns>
    /// <remarks>Compile and dispose filters outside the frame callback. The renderer must declare
    /// <see cref="RmlRendererCapabilities.Layers"/> or already be drawing into a layer. The current clip
    /// applies to the mesh and the composite. Call <see cref="DrawRetainedMesh"/> for an unfiltered fallback.</remarks>
    public bool TryDrawRetainedMeshWithFilters(int index, scoped ReadOnlySpan<RmlCompiledFilter> filters, Vector2 offset = default)
    {
        Guard();
        ValidateMeshIndex(index);
        ValidateOffset(offset);
        if (filters.IsEmpty) throw new ArgumentException("Supply at least one filter.", nameof(filters));
        Span<long> ids = filters.Length <= 16 ? stackalloc long[filters.Length] : new long[filters.Length];
        for (int i = 0; i < filters.Length; i++)
        {
            var filter = filters[i];
            ArgumentNullException.ThrowIfNull(filter);
            ids[i] = filter.GetDrawHandle(_owner);
        }

        uint initialFailure = _owner.CallbackFailureVersion;
        try { return DrawFilteredMesh(index, offset, ids, initialFailure); }
        finally
        {
            // Includes a refused push whose native cleanup already popped the zero sentinel.
            if (initialFailure != _owner.CallbackFailureVersion)
                _operations->RecoverFilteredScissor(_writer);
        }
    }

    private bool DrawFilteredMesh(int index, Vector2 offset, scoped ReadOnlySpan<long> ids, uint initialFailure)
    {
        int started;
        fixed (long* pointer = ids)
            started = _operations->BeginFilteredLayer(_writer, pointer, (nuint)ids.Length);
        if (started < 0 || (started == 0 && initialFailure != _owner.CallbackFailureVersion))
            throw new RmlException("RmlUi could not start a decorator layer with these filters.");
        if (started == 0) return false;

        bool drawn = false;
        int restored;
        int finished;
        try
        {
            if (initialFailure == _owner.CallbackFailureVersion)
            {
                Draw(index, offset);
                drawn = true;
            }
        }
        finally
        {
            // A renderer callback can fail during restoration. Always pop, but discard that layer.
            bool apply = drawn && initialFailure == _owner.CallbackFailureVersion;
            restored = _operations->RestoreLayerState(_writer, apply ? 1 : 0);
            apply = apply && restored != 0 && initialFailure == _owner.CallbackFailureVersion;
            finished = _operations->EndLayer(_writer, apply ? 1 : 0);
        }
        if (restored == 0 || finished == 0 || initialFailure != _owner.CallbackFailureVersion)
            throw new RmlException("RmlUi could not restore or composite the decorator layer.");
        return drawn;
    }

    private void ValidateMeshIndex(int index)
    {
        if ((uint)index >= (uint)MeshCount) throw new ArgumentOutOfRangeException(nameof(index));
    }

    private static void ValidateOffset(Vector2 offset)
    {
        if (!float.IsFinite(offset.X) || !float.IsFinite(offset.Y)) throw new ArgumentOutOfRangeException(nameof(offset));
    }

    private void Draw(int index, Vector2 offset)
    {
        Guard();
        ValidateOffset(offset);
        uint initialFailure = _owner.CallbackFailureVersion;
        Check(_operations->Draw(_writer, index, offset.X, offset.Y), initialFailure);
    }

    private void Guard()
    {
        if (_writer == 0) throw new InvalidOperationException("The decorator render context is available only during its callback.");
    }

    private void Check(int status, uint initialFailure)
    {
        if (status == 0 || initialFailure != _owner.CallbackFailureVersion)
            throw new RmlException("RmlUi could not update or draw the retained decorator.");
    }
}
