namespace RmlUiSharp;

/// <summary>Optional managed renderer contract for filters that use named native parameters.</summary>
public interface IRmlFilterParameterRenderer : IRmlRenderer
{
    /// <summary>Compiles a native filter request into a renderer-owned handle.</summary>
    /// <param name="name">Native renderer filter name.</param>
    /// <param name="standardParameters">The same built-in parameter projection supplied by <see cref="IRmlRenderer.CompileFilter"/>.</param>
    /// <param name="parameters">A read-only snapshot of the native dictionary. Empty and opaque native variants appear as null.</param>
    /// <returns>The compiled filter handle, or zero when the filter is unsupported.</returns>
    /// <remarks>When implemented, RmlUi calls this method for both built-in and custom filters. A compiled handle is released by
    /// <see cref="IRmlRenderer.ReleaseFilter"/> once RmlUi no longer uses it. Implementations must not re-enter RmlUi.</remarks>
    nuint CompileFilterWithParameters(string name, RmlFilterParameters standardParameters, IReadOnlyDictionary<string, object?> parameters);
}
