using Microsoft.Xna.Framework.Graphics;

namespace RmlUiSharp.MonoGame.Tests;

internal static class Program
{
    internal const int NoDevice = 77;

    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--monogame-frame"] or ["--monogame-layers"])
        {
            try { GraphicsTests.CheckFrame(args[0] == "--monogame-layers"); return 0; }
            catch (NoSuitableGraphicsDeviceException error)
            {
                Console.Error.WriteLine(error.Message);
                return NoDevice;
            }
        }
        if (args.Any(arg => arg is "-automated" or "@@"))
            return Xunit.Runner.InProc.SystemConsole.ConsoleRunner.Run(args).GetAwaiter().GetResult();
        return Xunit.MicrosoftTestingPlatform.TestPlatformTestFramework
            .RunAsync(args, SelfRegisteredExtensions.AddSelfRegisteredExtensions).GetAwaiter().GetResult();
    }
}
