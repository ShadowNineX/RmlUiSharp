namespace RmlUiSharp.SdlGpu.Tests;

internal static class Program
{
    public static int Main(string[] args)
    {
        if (args is ["--sdlgpu-metal"])
        {
            try
            {
                SdlGpuRendererTests.QualifyMetal();
                Console.WriteLine("Managed SDL GPU Metal swapchain submission and six offscreen pixel checks passed.");
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }

        if (args.Any(arg => arg is "-automated" or "@@"))
            return Xunit.Runner.InProc.SystemConsole.ConsoleRunner.Run(args).GetAwaiter().GetResult();
        return Xunit.MicrosoftTestingPlatform.TestPlatformTestFramework
            .RunAsync(args, SelfRegisteredExtensions.AddSelfRegisteredExtensions).GetAwaiter().GetResult();
    }
}
