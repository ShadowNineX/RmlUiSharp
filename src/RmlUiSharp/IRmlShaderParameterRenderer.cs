namespace RmlUiSharp;

/// <summary>Optional managed renderer contract for shaders that use named native parameters.</summary>
public interface IRmlShaderParameterRenderer : IRmlRenderer
{
    /// <summary>Compiles a native shader request into a renderer-owned handle.</summary>
    /// <param name="name">Native renderer shader name.</param>
    /// <param name="standardParameters">The same built-in parameter projection supplied by <see cref="IRmlRenderer.CompileShader"/>.</param>
    /// <param name="parameters">An owned, read-only snapshot of the native dictionary. Empty and opaque native variants appear as null.</param>
    /// <returns>The compiled shader handle, or zero when the shader is unsupported.</returns>
    /// <remarks>Gradient stops are available as <see cref="RmlColorStopList"/>. A compiled handle is released by
    /// <see cref="IRmlRenderer.ReleaseShader"/> once RmlUi no longer uses it. Implementations must not re-enter RmlUi.</remarks>
    nuint CompileShaderWithParameters(string name, RmlShaderParameters standardParameters, IReadOnlyDictionary<string, object?> parameters);
}
