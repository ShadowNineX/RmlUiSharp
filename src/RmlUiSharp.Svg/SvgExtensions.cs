using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]

namespace RmlUiSharp;

/// <summary>Enables inline SVG, external SVG files and SVG decorators.</summary>
public static partial class SvgExtensions
{
    [LibraryImport("rmlui_svg", EntryPoint = "rmlui_initialize_svg")]
    private static partial int InitializeSvg();

    extension(RmlUiBuilder builder)
    {
        /// <summary>Enable inline SVG, external SVG files and SVG decorators for this session. Repeated calls register it once.</summary>
        public RmlUiBuilder WithSvg() => builder.Register("Svg", InitializeSvg);
    }
}
