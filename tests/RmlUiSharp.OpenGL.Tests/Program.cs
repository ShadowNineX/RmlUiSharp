namespace RmlUiSharp.OpenGL.Tests;

internal static class Program
{
    public static int Main(string[] args)
    {
        if (args is ["--macos-opengl", var sdlPath])
        {
            try { return MacOpenGlProbe.Run(sdlPath); }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }

        if (args is ["--macos-opengl", ..])
        {
            Console.Error.WriteLine("Usage: --macos-opengl <absolute path to the staged libSDL3.dylib>");
            return 1;
        }

        if (args.Any(arg => arg is "-automated" or "@@"))
            return Xunit.Runner.InProc.SystemConsole.ConsoleRunner.Run(args).GetAwaiter().GetResult();
        return Xunit.MicrosoftTestingPlatform.TestPlatformTestFramework
            .RunAsync(args, SelfRegisteredExtensions.AddSelfRegisteredExtensions).GetAwaiter().GetResult();
    }
}
