using System.Runtime.InteropServices;

namespace RmlUiSharp.OpenGL.Tests;

// Cocoa creates and destroys the drawable on the process main thread. Run this
// probe directly from Main, since the ordinary test runner uses worker threads.
internal static partial class MacOpenGlProbe
{
    internal static int Run(string sdlPath)
    {
        if (!OperatingSystem.IsMacOS())
            throw new PlatformNotSupportedException("The SDL Cocoa OpenGL probe requires macOS.");
        if (!Path.IsPathFullyQualified(sdlPath))
            throw new ArgumentException("Supply the absolute path to the staged SDL3 library.", nameof(sdlPath));

        nint library = NativeLibrary.Load(sdlPath);
        try
        {
            NativeLibrary.SetDllImportResolver(typeof(MacOpenGlProbe).Assembly,
                (name, _, _) => name == Sdl.Library ? library : 0);
            Sdl.Require(Sdl.SetHint("SDL_VIDEO_DRIVER", "cocoa") != 0, "select the Cocoa video driver");
            try
            {
                const uint videoSubsystem = 0x20;
                Sdl.Require(Sdl.Init(videoSubsystem) != 0, "initialize SDL video");
                string? driver = Marshal.PtrToStringUTF8(Sdl.GetCurrentVideoDriver());
                if (driver != "cocoa")
                    throw new InvalidOperationException($"Expected SDL video driver cocoa, got '{driver}'.");

                bool legacy = Qualify(modern: false);
                bool core = Qualify(modern: true);
                return legacy && core ? 0 : 1;
            }
            finally { Sdl.Quit(); }
        }
        finally { NativeLibrary.Free(library); }
    }

    private static bool Qualify(bool modern)
    {
        string profile = modern ? "GL3 core" : "GL2 legacy";
        try
        {
            using var graphics = new CocoaContext(modern);
            graphics.CheckFramebufferZero(modern);
            RendererTests.AssertDrawsIntoCurrentOpenGLContext(graphics, modern);
            Console.WriteLine($"{profile}: framebuffer 0 clear and RmlUi draw passed.");
            return true;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"{profile} qualification failed: {error}");
            return false;
        }
    }

    private sealed unsafe partial class CocoaContext : TestGlContext
    {
        private const string OpenGl = "/System/Library/Frameworks/OpenGL.framework/OpenGL";
        private const uint BackBuffer = 0x0405;
        private const uint DrawFramebufferBinding = 0x8CA6;
        private const uint ReadFramebufferBinding = 0x8CAA;
        private const uint ContextProfileMask = 0x9126;
        private const int Size = 64;

        private nint _window;
        private nint _context;

        internal CocoaContext(bool modern)
        {
            Sdl.GlResetAttributes();
            SetAttribute(Sdl.Attribute.DoubleBuffer, 1);
            SetAttribute(Sdl.Attribute.StencilSize, 8);
            SetAttribute(Sdl.Attribute.ContextMajor, modern ? 3 : 2);
            // Cocoa selects a core profile at 3.2 and can return a higher
            // version. Verify the actual GL version before using the GL3 backend.
            SetAttribute(Sdl.Attribute.ContextMinor, modern ? 2 : 1);
            SetAttribute(Sdl.Attribute.ContextProfileMask, modern ? 1 : 0);

            try
            {
                const ulong openGlHiddenWindow = 0x2 | 0x8;
                _window = Sdl.CreateWindow("RmlUiSharp OpenGL qualification", Size, Size, openGlHiddenWindow);
                Sdl.Require(_window != 0, "create a hidden OpenGL drawable");
                _context = Sdl.GlCreateContext(_window);
                Sdl.Require(_context != 0,
                    modern ? "create a Cocoa core context" : "create a Cocoa legacy context");
            }
            catch { Dispose(); throw; }
        }

        internal void CheckFramebufferZero(bool modern)
        {
            string version = Version;
            string versionNumber = version.Split(' ', 2)[0];
            int profile = modern ? GetInteger(ContextProfileMask) : 0;
            Console.WriteLine($"Cocoa OpenGL {version}; GLSL {ReadString(0x8B8C)}; " +
                $"vendor {ReadString(0x1F00)}; renderer {ReadString(0x1F01)}; profile mask 0x{profile:x}.");
            if (!System.Version.TryParse(versionNumber, out var actual) ||
                (modern ? actual < new System.Version(3, 3) || (profile & 1) == 0 : actual.Major != 2 || actual.Minor < 1))
                throw new PlatformNotSupportedException($"Expected {(modern ? "OpenGL 3.3+ core" : "OpenGL 2.1 legacy")}, got {version}.");

            Sdl.Require(Sdl.GetWindowSizeInPixels(_window, out int width, out int height) != 0, "read the drawable size");
            Sdl.Require(Sdl.GlGetAttribute(Sdl.Attribute.StencilSize, out int stencil) != 0, "read the drawable stencil size");
            Console.WriteLine($"Drawable {width}x{height}, stencil {stencil} bits.");
            if (width < Size || height < Size || stencil < 8)
                throw new InvalidOperationException("The hidden drawable requires at least 64x64 pixels and 8 stencil bits.");

            if (GetInteger(DrawFramebufferBinding) != 0 || (modern && GetInteger(ReadFramebufferBinding) != 0))
                throw new InvalidOperationException("The fresh drawable must read and draw through framebuffer 0.");
            GlDrawBuffer(BackBuffer);
            GlReadBuffer(BackBuffer);
            GlClearColor(0, 1, 0, 1);
            GlClear(0x00004000); // GL_COLOR_BUFFER_BIT
            var pixel = ReadPixel(Size / 2, Size / 2);
            if (pixel.Red > 10 || pixel.Green < 245 || pixel.Blue > 10)
                throw new InvalidOperationException($"Framebuffer 0 did not read back the green clear color. Pixel was {pixel}.");
        }

        public override string Version => ReadString(0x1F02);

        public override nint GetProcAddress(string name) => Sdl.GlGetProcAddress(name);

        public override int GetInteger(uint name)
        {
            GlGetIntegerv(name, out int value);
            CheckGlError();
            return value;
        }

        public override (byte Red, byte Green, byte Blue, byte Alpha) ReadPixel(int x, int y)
        {
            byte* pixel = stackalloc byte[4];
            GlReadPixels(x, y, 1, 1, 0x1908, 0x1401, pixel);
            CheckGlError();
            return (pixel[0], pixel[1], pixel[2], pixel[3]);
        }

        public override void Dispose()
        {
            if (_context != 0) Sdl.GlDestroyContext(_context);
            if (_window != 0) Sdl.DestroyWindow(_window);
            _context = _window = 0;
        }

        private static void SetAttribute(Sdl.Attribute attribute, int value) =>
            Sdl.Require(Sdl.GlSetAttribute(attribute, value) != 0, $"set SDL GL attribute {attribute}");

        private static string ReadString(uint name) =>
            Marshal.PtrToStringAnsi(GlGetString(name)) ?? throw new InvalidOperationException($"OpenGL did not report string 0x{name:x}.");

        private static void CheckGlError()
        {
            uint error = GlGetError();
            if (error != 0) throw new InvalidOperationException($"OpenGL reported error 0x{error:x}.");
        }

        [LibraryImport(OpenGl, EntryPoint = "glGetString")] private static partial nint GlGetString(uint name);
        [LibraryImport(OpenGl, EntryPoint = "glGetIntegerv")] private static partial void GlGetIntegerv(uint name, out int value);
        [LibraryImport(OpenGl, EntryPoint = "glGetError")] private static partial uint GlGetError();
        [LibraryImport(OpenGl, EntryPoint = "glDrawBuffer")] private static partial void GlDrawBuffer(uint buffer);
        [LibraryImport(OpenGl, EntryPoint = "glReadBuffer")] private static partial void GlReadBuffer(uint buffer);
        [LibraryImport(OpenGl, EntryPoint = "glClearColor")] private static partial void GlClearColor(float red, float green, float blue, float alpha);
        [LibraryImport(OpenGl, EntryPoint = "glClear")] private static partial void GlClear(uint mask);
        [LibraryImport(OpenGl, EntryPoint = "glReadPixels")] private static partial void GlReadPixels(int x, int y, int width, int height, uint format, uint type, byte* pixels);
    }

    private static partial class Sdl
    {
        // The resolver supplies only the explicit staged path from the command line.
        internal const string Library = "rmluisharp-opengl-probe-sdl3";

        internal enum Attribute { DoubleBuffer = 5, StencilSize = 7, ContextMajor = 17, ContextMinor = 18, ContextProfileMask = 20 }

        internal static void Require(bool succeeded, string operation)
        {
            if (!succeeded)
                throw new InvalidOperationException($"Could not {operation}. SDL reports: {Marshal.PtrToStringUTF8(GetError())}");
        }

        [LibraryImport(Library, EntryPoint = "SDL_Init")] internal static partial byte Init(uint flags);
        [LibraryImport(Library, EntryPoint = "SDL_Quit")] internal static partial void Quit();
        [LibraryImport(Library, EntryPoint = "SDL_GetError")] private static partial nint GetError();
        [LibraryImport(Library, EntryPoint = "SDL_SetHint", StringMarshalling = StringMarshalling.Utf8)]
        internal static partial byte SetHint(string name, string value);
        [LibraryImport(Library, EntryPoint = "SDL_GetCurrentVideoDriver")] internal static partial nint GetCurrentVideoDriver();
        [LibraryImport(Library, EntryPoint = "SDL_CreateWindow", StringMarshalling = StringMarshalling.Utf8)]
        internal static partial nint CreateWindow(string title, int width, int height, ulong flags);
        [LibraryImport(Library, EntryPoint = "SDL_DestroyWindow")] internal static partial void DestroyWindow(nint window);
        [LibraryImport(Library, EntryPoint = "SDL_GetWindowSizeInPixels")]
        internal static partial byte GetWindowSizeInPixels(nint window, out int width, out int height);
        [LibraryImport(Library, EntryPoint = "SDL_GL_ResetAttributes")] internal static partial void GlResetAttributes();
        [LibraryImport(Library, EntryPoint = "SDL_GL_SetAttribute")] internal static partial byte GlSetAttribute(Attribute attribute, int value);
        [LibraryImport(Library, EntryPoint = "SDL_GL_GetAttribute")] internal static partial byte GlGetAttribute(Attribute attribute, out int value);
        [LibraryImport(Library, EntryPoint = "SDL_GL_CreateContext")] internal static partial nint GlCreateContext(nint window);
        [LibraryImport(Library, EntryPoint = "SDL_GL_DestroyContext")] internal static partial byte GlDestroyContext(nint context);
        [LibraryImport(Library, EntryPoint = "SDL_GL_GetProcAddress", StringMarshalling = StringMarshalling.Utf8)]
        internal static partial nint GlGetProcAddress(string name);
    }
}
