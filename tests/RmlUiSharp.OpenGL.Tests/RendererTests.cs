using System.Runtime.InteropServices;
using RmlUiSharp.OpenGL;

namespace RmlUiSharp.OpenGL.Tests;

[Collection("RmlUi")]
public sealed class RendererTests
{
    [Fact]
    public void RenderersExposeCapabilitiesAndRequireAnActiveSession()
    {
        var gl2 = new OpenGL2Renderer();
        var gl3 = new OpenGL3Renderer();
        Assert.True(gl2.Capabilities.HasFlag(RmlRendererCapabilities.ClipMask));
        Assert.False(gl2.Capabilities.HasFlag(RmlRendererCapabilities.Layers));
        Assert.True(gl3.Capabilities.HasFlag(RmlRendererCapabilities.Filters));
        Assert.True(gl3.Capabilities.HasFlag(RmlRendererCapabilities.Shaders));
        Assert.Throws<InvalidOperationException>(() => gl2.BeginFrame(1, 1));
        Assert.Throws<InvalidOperationException>(() => gl3.EndFrame());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingCurrentContextFailsWithoutRetainingTheSession(bool modern)
    {
        if (!OperatingSystem.IsWindows()) Assert.Skip("This test uses Windows OpenGL context semantics.");
        var renderer = modern ? (RmlNativeRenderer)new OpenGL3Renderer() : new OpenGL2Renderer();
        Assert.Throws<RmlException>(() => RmlUi.CreateBuilder().WithRenderer(renderer).Build());
        using var ui = RmlUi.Create();
        Assert.Equal("6.3", ui.Version);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawsIntoCurrentOpenGLContext(bool modern)
    {
        using var graphics = TestGlContext.Create(modern);
        AssertDrawsIntoCurrentOpenGLContext(graphics, modern);
    }

    internal static void AssertDrawsIntoCurrentOpenGLContext(TestGlContext graphics, bool modern)
    {
        var renderer = modern ? (RmlNativeRenderer)new OpenGL3Renderer() : new OpenGL2Renderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("gl", 64, 64);
        using var document = context.LoadDocumentFromMemory("<rml><body style='margin:0;width:64px;height:64px;background-color:#ff0000'/></rml>").Show();
        context.Update();
        if (renderer is OpenGL3Renderer gl3)
        {
            Assert.Throws<InvalidOperationException>(gl3.EndFrame);
            Assert.Throws<ArgumentOutOfRangeException>(() => gl3.BeginFrame(0, 64));
            gl3.BeginFrame(64, 64);
            Assert.Throws<InvalidOperationException>(() => gl3.BeginFrame(64, 64));
            context.Render();
            gl3.EndFrame();
        }
        else
        {
            var gl2 = (OpenGL2Renderer)renderer;
            Assert.Throws<InvalidOperationException>(gl2.EndFrame);
            Assert.Throws<ArgumentOutOfRangeException>(() => gl2.BeginFrame(0, 64));
            gl2.BeginFrame(64, 64);
            Assert.Throws<InvalidOperationException>(() => gl2.BeginFrame(64, 64));
            context.Render();
            gl2.EndFrame();
        }
        var color = graphics.ReadPixel();
        Assert.True(color.Red > 200 && color.Green < 30 && color.Blue < 30, $"Unexpected pixel {color}");
    }

    [Fact]
    public void OpenGL3InvertsGradientLayerAndRestoresUnfilteredPixelsNextFrame()
    {
        using var graphics = TestGlContext.Create(modern: true);
        var renderer = new OpenGL3Renderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("gl3-filter", 64, 64);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
                body { margin: 0; width: 64px; height: 64px; background-color: black; }
                #gradient { display: block; width: 64px; height: 64px;
                    decorator: linear-gradient(to right, red 75%, blue 100%); }
            </style></head><body><div id="gradient" style="filter: invert(1);"/></body></rml>
            """).Show();

        // Both hosts read (32, 32), inside the solid red part of the horizontal gradient.
        var filtered = RenderCenter();
        Assert.True(filtered.Red <= 8 && filtered.Green >= 247 && filtered.Blue >= 247, $"Expected cyan, got {filtered}");

        document["gradient"].RemoveStyle("filter");
        var plain = RenderCenter();
        Assert.True(plain.Red >= 247 && plain.Green <= 8 && plain.Blue <= 8, $"Expected red, got {plain}");

        (byte Red, byte Green, byte Blue, byte Alpha) RenderCenter()
        {
            context.Update();
            renderer.BeginFrame(64, 64);
            try { context.Render(); }
            finally { renderer.EndFrame(); }
            return graphics.ReadPixel();
        }
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 2)]
    [InlineData(false, 3)]
    [InlineData(true, 3)]
    [InlineData(false, 4)]
    [InlineData(true, 4)]
    public void ValidatesTextureThroughTheSessionFileInterface(bool modern, int caseId)
    {
        using var graphics = TestGlContext.Create(modern);
        var renderer = modern ? (RmlNativeRenderer)new OpenGL3Renderer() : new OpenGL2Renderer();
        var opened = false;
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFileInterface(path =>
        {
            if (!path.EndsWith("green.tga", StringComparison.Ordinal)) return null;
            opened = true;
            var data = GreenTga(caseId == 3, caseId == 4);
            if (caseId == 1) Array.Resize(ref data, 20);
            if (caseId == 2) data[16] = 8;
            return new MemoryStream(data);
        }).Build();
        using var context = ui.CreateContext("texture", 64, 64);
        using var document = context.LoadDocumentFromMemory("<rml><body style='margin:0;background-color:#ff0000'><img src='green.tga' style='width:64px;height:64px'/></body></rml>").Show();
        context.Update();
        if (renderer is OpenGL3Renderer gl3) { gl3.BeginFrame(64, 64); context.Render(); gl3.EndFrame(); }
        else { var gl2 = (OpenGL2Renderer)renderer; gl2.BeginFrame(64, 64); context.Render(); gl2.EndFrame(); }
        Assert.True(opened);
        var color = graphics.ReadPixel();
        if (caseId is 0 or 3 or 4)
            Assert.True(color.Green > 200 && color.Red < 30 && color.Blue < 30, $"Unexpected texture pixel {color}");
        else
            Assert.True(color.Red > 200 && color.Green > 200 && color.Blue > 200, $"Unexpected fallback pixel {color}");
    }

    private static byte[] GreenTga(bool rgb24, bool hasId)
    {
        var channels = rgb24 ? 3 : 4;
        var idLength = hasId ? 3 : 0;
        var data = new byte[18 + idLength + 2 * 2 * channels];
        data[0] = (byte)idLength; data[2] = 2; data[12] = 2; data[14] = 2;
        data[16] = (byte)(channels * 8); data[17] = 0x20;
        for (var i = 18 + idLength; i < data.Length; i += channels)
        {
            data[i + 1] = 255;
            if (channels == 4) data[i + 3] = 255;
        }
        return data;
    }
}

internal sealed partial class WglContext : TestGlContext
{
    private readonly nint _window;
    private readonly nint _dc;
    private readonly nint _context;

    public WglContext()
    {
        try
        {
            _window = CreateWindowEx(0, "STATIC", "RmlUiSharp test", 0x80000000, 0, 0, 64, 64, 0, 0, 0, 0);
            if (_window == 0) throw new InvalidOperationException("Could not create an OpenGL test window.");
            _dc = GetDC(_window);
            if (_dc == 0) throw new InvalidOperationException("Could not obtain an OpenGL device context.");
            var pfd = new PixelFormatDescriptor { Size = (ushort)Marshal.SizeOf<PixelFormatDescriptor>(), Version = 1,
                Flags = 0x24, PixelType = 0, ColorBits = 32, AlphaBits = 8, StencilBits = 8, LayerType = 0 };
            var format = ChoosePixelFormat(_dc, in pfd);
            if (format == 0 || !SetPixelFormat(_dc, format, in pfd)) throw new InvalidOperationException("Could not choose an OpenGL pixel format.");
            _context = WglCreateContext(_dc);
            if (_context == 0)
                Assert.Skip("The Windows graphics driver could not create a WGL context.");
            if (!WglMakeCurrent(_dc, _context)) throw new InvalidOperationException("Could not activate the WGL context.");
        }
        catch { Dispose(); throw; }
    }

    public override string Version => Marshal.PtrToStringAnsi(GlGetString(0x1F02)) ?? throw new InvalidOperationException("OpenGL did not report its version.");

    public override nint GetProcAddress(string name) => WglGetProcAddress(name);
    public override int GetInteger(uint name) { GlGetIntegerv(name, out int value); return value; }

    public override unsafe (byte Red, byte Green, byte Blue, byte Alpha) ReadPixel(int x, int y)
    {
        byte* pixel = stackalloc byte[4];
        GlFinish();
        GlReadPixels(x, y, 1, 1, 0x1908, 0x1401, pixel);
        return (pixel[0], pixel[1], pixel[2], pixel[3]);
    }

    public override void Dispose()
    {
        WglMakeCurrent(0, 0);
        if (_context != 0) WglDeleteContext(_context);
        if (_dc != 0) ReleaseDC(_window, _dc);
        if (_window != 0) DestroyWindow(_window);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PixelFormatDescriptor
    {
        public ushort Size, Version;
        public uint Flags;
        public byte PixelType, ColorBits, RedBits, RedShift, GreenBits, GreenShift, BlueBits, BlueShift,
            AlphaBits, AlphaShift, AccumBits, AccumRedBits, AccumGreenBits, AccumBlueBits, AccumAlphaBits,
            DepthBits, StencilBits, AuxBuffers, LayerType, Reserved;
        public uint LayerMask, VisibleMask, DamageMask;
    }

    [LibraryImport("user32", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowEx(uint exStyle, string className, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);
    [LibraryImport("user32", EntryPoint = "DestroyWindow")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DestroyWindow(nint window);
    [LibraryImport("user32", EntryPoint = "GetDC")] private static partial nint GetDC(nint window);
    [LibraryImport("user32", EntryPoint = "ReleaseDC")] private static partial int ReleaseDC(nint window, nint dc);
    [LibraryImport("gdi32", EntryPoint = "ChoosePixelFormat")] private static partial int ChoosePixelFormat(nint dc, in PixelFormatDescriptor descriptor);
    [LibraryImport("gdi32", EntryPoint = "SetPixelFormat")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetPixelFormat(nint dc, int format, in PixelFormatDescriptor descriptor);
    [LibraryImport("opengl32", EntryPoint = "wglCreateContext")] private static partial nint WglCreateContext(nint dc);
    [LibraryImport("opengl32", EntryPoint = "wglMakeCurrent")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool WglMakeCurrent(nint dc, nint context);
    [LibraryImport("opengl32", EntryPoint = "wglDeleteContext")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool WglDeleteContext(nint context);
    [LibraryImport("opengl32", EntryPoint = "wglGetProcAddress", StringMarshalling = StringMarshalling.Utf8)] private static partial nint WglGetProcAddress(string name);
    [LibraryImport("opengl32", EntryPoint = "glGetIntegerv")] private static partial void GlGetIntegerv(uint name, out int value);
    [LibraryImport("opengl32", EntryPoint = "glFinish")] private static partial void GlFinish();
    [LibraryImport("opengl32", EntryPoint = "glGetString")] private static partial nint GlGetString(uint name);
    [LibraryImport("opengl32", EntryPoint = "glReadPixels")] private static unsafe partial void GlReadPixels(int x, int y, int width, int height, uint format, uint type, byte* pixels);
}
