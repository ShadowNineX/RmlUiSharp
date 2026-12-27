using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]

namespace RmlUiSharp;

/// <summary>Enables Lottie animations.</summary>
public static partial class LottieExtensions
{
    [LibraryImport("rmlui_lottie", EntryPoint = "rmlui_initialize_lottie")]
    private static partial int InitializeLottie();

    extension(RmlUiBuilder builder)
    {
        /// <summary>Enable Lottie animations for this session. Repeated calls register it once.</summary>
        public RmlUiBuilder WithLottie() => builder.Register("Lottie", InitializeLottie);
    }
}
