using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]

namespace RmlUiSharp;

/// <summary>Enables inline SVG, external SVG files and SVG decorators.</summary>
public static partial class SvgExtensions
{
    [LibraryImport("rmlui_svg", EntryPoint = "rmlui_initialize_svg")]
    private static partial int InitializeSvg();

    [LibraryImport("rmlui_svg", EntryPoint = "rmlui_svg_ensure_source_operation")]
    private static partial nuint GetEnsureSvgSourceOperation();

    extension(RmlUiBuilder builder)
    {
        /// <summary>Enable inline SVG, external SVG files and SVG decorators for this session. Repeated calls register it once.</summary>
        public RmlUiBuilder WithSvg() => builder.Register("Svg", InitializeSvg);
    }

    extension(RmlElement element)
    {
        /// <summary>Loads the current SVG source immediately if the element needs it.</summary>
        /// <returns>The SVG element for further configuration.</returns>
        /// <remarks>Uses the session file interface for external sources and reports native diagnostics for missing or invalid content.</remarks>
        /// <exception cref="InvalidOperationException">SVG support is disabled, the element has a different native type, or it is detached.</exception>
        public RmlElement EnsureSvgSourceLoaded()
        {
            ArgumentNullException.ThrowIfNull(element);
            return element.EnsureExtensionSourceLoaded("Svg", GetEnsureSvgSourceOperation);
        }
    }
}
