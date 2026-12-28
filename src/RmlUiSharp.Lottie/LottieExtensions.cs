using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]

namespace RmlUiSharp;

/// <summary>Enables Lottie animations.</summary>
public static partial class LottieExtensions
{
    [LibraryImport("rmlui_lottie", EntryPoint = "rmlui_initialize_lottie")]
    private static partial int InitializeLottie();

    [LibraryImport("rmlui_lottie", EntryPoint = "rmlui_lottie_ensure_source_operation")]
    private static partial nuint GetEnsureLottieSourceOperation();

    extension(RmlUiBuilder builder)
    {
        /// <summary>Enable Lottie animations for this session. Repeated calls register it once.</summary>
        public RmlUiBuilder WithLottie() => builder.Register("Lottie", InitializeLottie);
    }

    extension(RmlElement element)
    {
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
