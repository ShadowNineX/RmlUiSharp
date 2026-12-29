using System.Diagnostics.CodeAnalysis;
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

    [LibraryImport("rmlui_svg", EntryPoint = "rmlui_svg_is_inline_operation")]
    private static partial nuint GetIsInlineSvgOperation();

    extension(RmlUiBuilder builder)
    {
        /// <summary>Enable inline SVG, external SVG files and SVG decorators for this session. Repeated calls register it once.</summary>
        public RmlUiBuilder WithSvg() => builder.Register("Svg", InitializeSvg);
    }

    extension(RmlElement element)
    {
        /// <summary>Reads the child XML of an attached inline SVG without loading external sources.</summary>
        /// <param name="markup">The child XML, possibly empty, or null when the operation returns false.</param>
        /// <returns>True for an attached native SVG with a missing or empty <c>src</c> attribute.</returns>
        public bool TryGetInlineSvg([NotNullWhen(true)] out string? markup)
        {
            ArgumentNullException.ThrowIfNull(element);
            markup = element.MatchesExtensionElement("Svg", GetIsInlineSvgOperation) ? element.InnerRml : null;
            return markup is not null;
        }

        /// <summary>Replaces the child XML of an attached inline SVG, keeping its outer attributes.</summary>
        /// <param name="markup">SVG child XML without a surrounding <c>svg</c> element.</param>
        /// <returns>True when the native inline setter was called. A file source, a detached element,
        /// a different native type or a disabled SVG plugin returns false without changing the element.</returns>
        /// <remarks>The native log reports SVG parsing failures. A true result does not guarantee successful rendering.</remarks>
        public bool TrySetInlineSvg([StringSyntax(StringSyntaxAttribute.Xml)] string markup)
        {
            ArgumentNullException.ThrowIfNull(element);
            ArgumentNullException.ThrowIfNull(markup);
            if (!element.MatchesExtensionElement("Svg", GetIsInlineSvgOperation)) return false;
            element.SetInnerRml(markup);
            return true;
        }

        /// <summary>Requests immediate source loading for an attached SVG element.</summary>
        /// <returns>False for a disabled plugin, another native type or a detached element.
        /// True means the native operation ran, including when the source was already current.</returns>
        /// <remarks>Missing or invalid content is reported through the native log. File interface exceptions propagate.</remarks>
        public bool TryEnsureSvgSourceLoaded()
        {
            ArgumentNullException.ThrowIfNull(element);
            return element.MatchesExtensionElement("Svg", GetEnsureSvgSourceOperation);
        }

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
