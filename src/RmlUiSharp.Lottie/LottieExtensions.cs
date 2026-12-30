using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]

namespace RmlUiSharp;

/// <summary>Enables Lottie animations.</summary>
public static partial class LottieExtensions
{
    [LibraryImport("rmlui_lottie", EntryPoint = "rmlui_initialize_lottie")]
    private static partial int InitializeLottie();

    [LibraryImport("rmlui_lottie", EntryPoint = "rmlui_initialize_lottie_with_file_interface")]
    private static partial int InitializeLottieWithFileInterface();

    [LibraryImport("rmlui_lottie", EntryPoint = "rmlui_lottie_ensure_source_operation")]
    private static partial nuint GetEnsureLottieSourceOperation();

    extension(RmlUiBuilder builder)
    {
        /// <summary>Enables Lottie animations for this session with disk loading for external raster images.</summary>
        /// <remarks>The first Lottie registration determines how external images are loaded.</remarks>
        public RmlUiBuilder WithLottie() => builder.Register("Lottie", InitializeLottie);

        /// <summary>Enables Lottie animations and optionally resolves external raster images through the session file interface.</summary>
        /// <param name="useFileInterfaceForExternalImages">Use a managed provider for external PNG and JPEG assets.</param>
        /// <remarks>The first Lottie registration determines how external images are loaded.</remarks>
        /// <exception cref="InvalidOperationException">The session is built with managed image loading and has no managed file provider.</exception>
        public RmlUiBuilder WithLottie(bool useFileInterfaceForExternalImages) => useFileInterfaceForExternalImages
            ? builder.Register("Lottie", static () => RmlUi.Current.FileInterface is not null
                ? InitializeLottieWithFileInterface()
                : throw new InvalidOperationException("Lottie image loading requires WithFileSystem or WithFileInterface."))
            : builder.WithLottie();
    }

    extension(RmlElement element)
    {
        /// <summary>Requests immediate source loading for an attached Lottie animation element.</summary>
        /// <returns>False for a disabled plugin, another native type or a detached element.
        /// True means the native operation ran, including when the source was already current.</returns>
        /// <remarks>Missing or invalid content is reported through the native log. File interface exceptions propagate.</remarks>
        public bool TryEnsureLottieSourceLoaded()
        {
            ArgumentNullException.ThrowIfNull(element);
            return element.MatchesExtensionElement("Lottie", GetEnsureLottieSourceOperation);
        }

        /// <summary>Loads the current Lottie animation source immediately if the element needs it.</summary>
        /// <returns>The Lottie element for further configuration.</returns>
        /// <remarks>Uses the session file interface and reports native diagnostics for missing or invalid animation data.</remarks>
        /// <exception cref="InvalidOperationException">Lottie support is disabled, the element has a different native type, or it is detached.</exception>
        public RmlElement EnsureLottieSourceLoaded()
        {
            ArgumentNullException.ThrowIfNull(element);
            return element.EnsureExtensionSourceLoaded("Lottie", GetEnsureLottieSourceOperation);
        }
    }
}
