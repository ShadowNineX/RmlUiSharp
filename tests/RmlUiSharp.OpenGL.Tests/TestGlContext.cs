using System.Runtime.InteropServices;

namespace RmlUiSharp.OpenGL.Tests;

internal abstract class TestGlContext : IDisposable
{
    public abstract string Version { get; }
    public abstract nint GetProcAddress(string name);
    public abstract int GetInteger(uint name);
    public abstract (byte Red, byte Green, byte Blue, byte Alpha) ReadPixel(int x = 32, int y = 32);
    public abstract void Dispose();

    public static TestGlContext Create(bool modern)
    {
        TestGlContext context;
        if (OperatingSystem.IsWindows()) context = new WglContext();
        else if (OperatingSystem.IsLinux())
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
            {
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI")))
                    throw new InvalidOperationException("Linux CI must provide DISPLAY using Xvfb with Mesa.");
                Assert.Skip("A DISPLAY with GLX is required; run under Xvfb with Mesa.");
            }
            context = new GlxContext();
        }
        else
        {
            Assert.Skip("The test host supports WGL and GLX only.");
            throw new PlatformNotSupportedException();
        }
        try
        {
            var text = context.Version;
            var versionPart = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
            if (!System.Version.TryParse(versionPart, out var version))
                throw new InvalidOperationException($"Could not parse OpenGL version '{text}'.");
            var minimum = modern ? new Version(3, 3) : new Version(2, 0);
            if (version < minimum)
            {
                if (OperatingSystem.IsWindows())
                {
                    var renderer = modern ? (RmlNativeRenderer)new OpenGL3Renderer() : new OpenGL2Renderer();
                    Assert.Throws<RmlException>(() => RmlUi.CreateBuilder().WithRenderer(renderer).Build());
                    Assert.Skip($"Rendering requires OpenGL {minimum}. The host reports {text}.");
                }
                throw new InvalidOperationException($"Linux rendering requires OpenGL {minimum}. The host reports {text}.");
            }
            return context;
        }
        catch { context.Dispose(); throw; }
    }
}

// A GLX pbuffer avoids creating or presenting a visible window. The caller supplies DISPLAY.
internal sealed unsafe partial class GlxContext : TestGlContext
{
    private nint _display;
    private nint _context;
    private nuint _pbuffer;

    public GlxContext()
    {
        try
        {
            _display = XOpenDisplay(0);
            if (_display == 0) throw new InvalidOperationException("Could not open the configured X display.");
            // Requiring an alpha channel selects a 32-bit buffer on Mesa, incompatible
            // with shared-memory blits on a standard 24-bit Xvfb or XWayland screen.
            int[] attributes = [0x8012, 1, 0x8010, 4, 0x8011, 1, 8, 8, 9, 8, 10, 8, 13, 8, 0];
            nint configs;
            int count;
            fixed (int* p = attributes) configs = GlxChooseFbConfig(_display, XDefaultScreen(_display), p, out count);
            if (configs == 0 || count == 0)
            {
                if (configs != 0) XFree(configs);
                throw new InvalidOperationException("No GLX RGBA pbuffer configuration with stencil support is available.");
            }
            var config = Marshal.ReadIntPtr(configs);
            XFree(configs);
            int[] pbufferAttributes = [0x8041, 64, 0x8040, 64, 0];
            fixed (int* p = pbufferAttributes) _pbuffer = GlxCreatePbuffer(_display, config, p);
            if (_pbuffer == 0) throw new InvalidOperationException("Could not create the GLX pbuffer.");
            _context = GlxCreateNewContext(_display, config, 0x8014, 0, 1);
            if (_context == 0 || GlxMakeContextCurrent(_display, _pbuffer, _pbuffer, _context) == 0)
                throw new InvalidOperationException("Could not create or activate the GLX context.");
        }
        catch { Dispose(); throw; }
    }

    public override string Version => Marshal.PtrToStringAnsi(GlGetString(0x1F02)) ?? throw new InvalidOperationException("OpenGL did not report its version.");

    public override nint GetProcAddress(string name) => GlxGetProcAddress(name);
    public override int GetInteger(uint name) { GlGetIntegerv(name, out int value); return value; }

    public override (byte Red, byte Green, byte Blue, byte Alpha) ReadPixel(int x, int y)
    {
        byte* pixel = stackalloc byte[4];
        GlFinish();
        GlReadPixels(x, y, 1, 1, 0x1908, 0x1401, pixel);
        return (pixel[0], pixel[1], pixel[2], pixel[3]);
    }

    public override void Dispose()
    {
        if (_display == 0) return;
        GlxMakeContextCurrent(_display, 0, 0, 0);
        if (_context != 0) GlxDestroyContext(_display, _context);
        if (_pbuffer != 0) GlxDestroyPbuffer(_display, _pbuffer);
        XCloseDisplay(_display);
        _display = _context = 0;
        _pbuffer = 0;
    }

    [LibraryImport("libX11.so.6", EntryPoint = "XOpenDisplay")] private static partial nint XOpenDisplay(nint name);
    [LibraryImport("libX11.so.6", EntryPoint = "XDefaultScreen")] private static partial int XDefaultScreen(nint display);
    [LibraryImport("libX11.so.6", EntryPoint = "XFree")] private static partial int XFree(nint data);
    [LibraryImport("libX11.so.6", EntryPoint = "XCloseDisplay")] private static partial int XCloseDisplay(nint display);
    [LibraryImport("libGL.so.1", EntryPoint = "glXChooseFBConfig")] private static partial nint GlxChooseFbConfig(nint display, int screen, int* attributes, out int count);
    [LibraryImport("libGL.so.1", EntryPoint = "glXCreatePbuffer")] private static partial nuint GlxCreatePbuffer(nint display, nint config, int* attributes);
    [LibraryImport("libGL.so.1", EntryPoint = "glXDestroyPbuffer")] private static partial void GlxDestroyPbuffer(nint display, nuint pbuffer);
    [LibraryImport("libGL.so.1", EntryPoint = "glXCreateNewContext")] private static partial nint GlxCreateNewContext(nint display, nint config, int renderType, nint shared, int direct);
    [LibraryImport("libGL.so.1", EntryPoint = "glXMakeContextCurrent")] private static partial int GlxMakeContextCurrent(nint display, nuint draw, nuint read, nint context);
    [LibraryImport("libGL.so.1", EntryPoint = "glXDestroyContext")] private static partial void GlxDestroyContext(nint display, nint context);
    [LibraryImport("libGL.so.1", EntryPoint = "glXGetProcAddress", StringMarshalling = StringMarshalling.Utf8)] private static partial nint GlxGetProcAddress(string name);
    [LibraryImport("libGL.so.1", EntryPoint = "glGetIntegerv")] private static partial void GlGetIntegerv(uint name, out int value);
    [LibraryImport("libGL.so.1", EntryPoint = "glGetString")] private static partial nint GlGetString(uint name);
    [LibraryImport("libGL.so.1", EntryPoint = "glFinish")] private static partial void GlFinish();
    [LibraryImport("libGL.so.1", EntryPoint = "glReadPixels")] private static partial void GlReadPixels(int x, int y, int width, int height, uint format, uint type, byte* pixels);
}
