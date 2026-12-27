using System.Runtime.InteropServices;
using RmlUiSharp.Direct3D11;

namespace RmlUiSharp.Direct3D11.Tests;

[Collection("RmlUi")]
public sealed class RendererTests
{
    [Fact]
    public void RequiresWindowsAndAValidDevice()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Throws<PlatformNotSupportedException>(() => new Direct3D11Renderer(0));
            return;
        }
        Assert.Throws<ArgumentException>(() => new Direct3D11Renderer(0));
    }

    [Fact]
    public void DrawsIntoHostRenderTargetWithWarp()
    {
        if (!OperatingSystem.IsWindows()) Assert.Skip("Direct3D 11 WARP is available on Windows only.");
        using var graphics = new WarpTarget();
        var renderer = new Direct3D11Renderer(graphics.Device);
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Filters));
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Shaders));
        Assert.Throws<InvalidOperationException>(() => renderer.BeginFrame(1, 1));
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("dx11", 64, 64);
        using var document = context.LoadDocumentFromMemory("<rml><body style='margin:0;width:64px;height:64px;background-color:#ff0000'/></rml>").Show();
        context.Update();
        Assert.Throws<InvalidOperationException>(() => renderer.EndFrame(graphics.View));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.BeginFrame(0, 64));
        renderer.BeginFrame(64, 64);
        Assert.Throws<InvalidOperationException>(() => renderer.BeginFrame(64, 64));
        context.Render();
        Assert.Throws<ArgumentException>(() => renderer.EndFrame(0));
        renderer.EndFrame(graphics.View);
        var color = graphics.ReadPixel();
        Assert.True(color.Red > 200 && color.Green < 30 && color.Blue < 30, $"Unexpected pixel {color}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidatesTextureThroughTheSessionFileInterface(bool truncated)
    {
        if (!OperatingSystem.IsWindows()) Assert.Skip("Direct3D 11 WARP is available on Windows only.");
        using var graphics = new WarpTarget();
        var renderer = new Direct3D11Renderer(graphics.Device);
        var opened = false;
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFileInterface(path =>
        {
            if (!path.EndsWith("green.tga", StringComparison.Ordinal)) return null;
            opened = true;
            var data = new byte[18 + 2 * 2 * 4];
            data[2] = 2; data[12] = 2; data[14] = 2; data[16] = 32; data[17] = 0x20;
            for (var i = 18; i < data.Length; i += 4) { data[i + 1] = 255; data[i + 3] = 255; }
            if (truncated) Array.Resize(ref data, 20);
            return new MemoryStream(data);
        }).Build();
        using var context = ui.CreateContext("texture", 64, 64);
        using var document = context.LoadDocumentFromMemory("<rml><body style='margin:0;background-color:#ff0000'><img src='green.tga' style='width:64px;height:64px'/></body></rml>").Show();
        context.Update();
        renderer.BeginFrame(64, 64);
        context.Render();
        renderer.EndFrame(graphics.View);
        Assert.True(opened);
        var color = graphics.ReadPixel();
        if (!truncated)
            Assert.True(color.Green > 200 && color.Red < 30 && color.Blue < 30, $"Unexpected texture pixel {color}");
        else
            Assert.True(color.Red > 200 && color.Green > 200 && color.Blue > 200, $"Unexpected fallback pixel {color}");
    }
}

internal sealed unsafe partial class WarpTarget : IDisposable
{
    public nint Device { get; private set; }
    public nint View { get; private set; }
    private nint _context, _texture, _staging;

    public WarpTarget()
    {
        try
        {
            nint device = 0, context = 0;
            Check(D3D11CreateDevice(0, 5, 0, 0, null, 0, 7, &device, null, &context));
            Device = device;
            _context = context;
            var desc = new TextureDescription { Width = 64, Height = 64, MipLevels = 1, ArraySize = 1,
                Format = 28, SampleCount = 1, Usage = 0, BindFlags = 0x20 };
            var createTexture = (delegate* unmanaged[Stdcall]<nint, TextureDescription*, void*, nint*, int>)(*(nint**)Device)[5];
            nint texture = 0;
            Check(createTexture(Device, &desc, null, &texture));
            _texture = texture;
            var createView = (delegate* unmanaged[Stdcall]<nint, nint, void*, nint*, int>)(*(nint**)Device)[9];
            nint view = 0;
            Check(createView(Device, _texture, null, &view));
            View = view;
            desc.Usage = 3;
            desc.BindFlags = 0;
            desc.CpuAccessFlags = 0x20000;
            nint staging = 0;
            Check(createTexture(Device, &desc, null, &staging));
            _staging = staging;
        }
        catch { Dispose(); throw; }
    }

    public (byte Red, byte Green, byte Blue, byte Alpha) ReadPixel()
    {
        var copy = (delegate* unmanaged[Stdcall]<nint, nint, nint, void>)(*(nint**)_context)[47];
        var map = (delegate* unmanaged[Stdcall]<nint, nint, uint, uint, uint, MappedResource*, int>)(*(nint**)_context)[14];
        var unmap = (delegate* unmanaged[Stdcall]<nint, nint, uint, void>)(*(nint**)_context)[15];
        copy(_context, _staging, _texture);
        MappedResource mapped = default;
        Check(map(_context, _staging, 0, 1, 0, &mapped));
        try
        {
            byte* pixel = (byte*)mapped.Data + 32 * mapped.RowPitch + 32 * 4;
            return (pixel[0], pixel[1], pixel[2], pixel[3]);
        }
        finally { unmap(_context, _staging, 0); }
    }

    public void Dispose()
    {
        if (_staging != 0) { Marshal.Release(_staging); _staging = 0; }
        if (View != 0) { Marshal.Release(View); View = 0; }
        if (_texture != 0) { Marshal.Release(_texture); _texture = 0; }
        if (_context != 0) { Marshal.Release(_context); _context = 0; }
        if (Device != 0) { Marshal.Release(Device); Device = 0; }
    }

    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    [StructLayout(LayoutKind.Sequential)]
    private struct TextureDescription
    {
        public uint Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality,
            Usage, BindFlags, CpuAccessFlags, MiscFlags;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct MappedResource { public nint Data; public uint RowPitch, DepthPitch; }

    [LibraryImport("d3d11", EntryPoint = "D3D11CreateDevice")]
    private static partial int D3D11CreateDevice(nint adapter, uint driverType, nint software, uint flags,
        uint* featureLevels, uint featureLevelCount, uint sdkVersion, nint* device, uint* featureLevel, nint* context);
}
