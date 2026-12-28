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
    public void DeclinesDevicesWithoutShaderModelFive()
    {
        if (!OperatingSystem.IsWindows()) Assert.Skip("Direct3D 11 WARP is available on Windows only.");
        using var graphics = new WarpTarget(0xa100); // D3D_FEATURE_LEVEL_10_1
        var renderer = new Direct3D11Renderer(graphics.Device);
        Assert.Throws<RmlException>(() => RmlUi.CreateBuilder().WithRenderer(renderer).Build());
    }

    [Fact]
    public void RejectsDimensionsAboveTheDeviceLimitAndCanRenderTheNextFrame()
    {
        if (!OperatingSystem.IsWindows()) Assert.Skip("Direct3D 11 WARP is available on Windows only.");
        const int limit = 16_384;
        using var graphics = new WarpTarget();
        var renderer = new Direct3D11Renderer(graphics.Device);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("dx11-frame-size", 64, 64);
        using var document = context.LoadDocumentFromMemory("<rml><body style='margin:0;width:64px;height:64px;background-color:red'/></rml>").Show();
        context.Update();

        var bound = graphics.BindHostOutputs();
        try
        {
            Assert.Throws<ArgumentOutOfRangeException>("width", () => renderer.BeginFrame(limit + 1, 64));
            Assert.Throws<ArgumentOutOfRangeException>("height", () => renderer.BeginFrame(64, limit + 1));
            Assert.Throws<ArgumentOutOfRangeException>("width", () => renderer.BeginFrame(int.MaxValue, 64));
            Assert.Throws<InvalidOperationException>(() => renderer.EndFrame(graphics.View));
            Assert.Equal(((nint)0, bound.Color, bound.Depth), graphics.OutputBindings());

            renderer.BeginFrame(64, 64);
            context.Render();
            renderer.EndFrame(graphics.View);
            Assert.Equal(((byte)255, (byte)0, (byte)0, (byte)255), graphics.ReadPixel());
            Assert.Equal(((nint)0, bound.Color, bound.Depth), graphics.OutputBindings());
        }
        finally
        {
            Marshal.Release(bound.Depth);
            Marshal.Release(bound.Color);
        }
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

    [Fact]
    public void RestoresHostOutputsAndRebindsTheCompositeTargetAsInput()
    {
        if (!OperatingSystem.IsWindows()) Assert.Skip("Direct3D 11 WARP is available on Windows only.");
        using var graphics = new WarpTarget();
        var renderer = new Direct3D11Renderer(graphics.Device);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("dx11-outputs", 64, 64);
        using var document = context.LoadDocumentFromMemory("<rml><body style='margin:0;width:64px;height:64px;background-color:#ff0000'/></rml>").Show();
        context.Update();

        var hostOutput = graphics.BindHostOutputs();
        try
        {
            var hostInput = graphics.BindCompositeTargetAsInput();
            try
            {
                Assert.Equal(((nint)0, hostOutput.Color, hostOutput.Depth), graphics.OutputBindings());
                Assert.Equal(hostInput, graphics.PixelShaderInput());
                renderer.BeginFrame(64, 64);
                context.Render();
                renderer.EndFrame(graphics.View);
                Assert.Equal(((nint)0, hostOutput.Color, hostOutput.Depth), graphics.OutputBindings());
                Assert.Equal(hostInput, graphics.PixelShaderInput());
                Assert.Equal(((byte)255, (byte)0, (byte)0, (byte)255), graphics.ReadPixel());
            }
            finally { Marshal.Release(hostInput); }
        }
        finally
        {
            Marshal.Release(hostOutput.Depth);
            Marshal.Release(hostOutput.Color);
        }
    }

    [Fact]
    public void SuspendsTheHostGeometryShaderWhileRenderingUi()
    {
        if (!OperatingSystem.IsWindows()) Assert.Skip("Direct3D 11 WARP is available on Windows only.");
        using var graphics = new WarpTarget();
        var renderer = new Direct3D11Renderer(graphics.Device);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("dx11-geometry-shader", 64, 64);
        using var document = context.LoadDocumentFromMemory("<rml><body style='margin:0;width:64px;height:64px;background-color:red'/></rml>").Show();
        context.Update();

        var shader = graphics.BindDiscardingGeometryShader();
        try
        {
            Assert.Equal(shader, graphics.GeometryShader());
            renderer.BeginFrame(64, 64);
            context.Render();
            renderer.EndFrame(graphics.View);
            Assert.Equal(shader, graphics.GeometryShader());
            Assert.Equal(((byte)255, (byte)0, (byte)0, (byte)255), graphics.ReadPixel());
        }
        finally { Marshal.Release(shader); }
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

    public WarpTarget(uint featureLevel = 0)
    {
        try
        {
            nint device = 0, context = 0;
            uint* levels = featureLevel == 0 ? null : &featureLevel;
            Check(D3D11CreateDevice(0, 5, 0, 0, levels, featureLevel == 0 ? 0u : 1u, 7, &device, null, &context));
            Device = device;
            _context = context;
            var desc = new TextureDescription { Width = 64, Height = 64, MipLevels = 1, ArraySize = 1,
                Format = 28, SampleCount = 1, Usage = 0, BindFlags = 0x28 }; // D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE
            _texture = CreateTexture(desc);
            View = CreateView(_texture, 9); // ID3D11Device::CreateRenderTargetView
            desc.Usage = 3;
            desc.BindFlags = 0;
            desc.CpuAccessFlags = 0x20000;
            _staging = CreateTexture(desc);
        }
        catch { Dispose(); throw; }
    }

    public (nint Color, nint Depth) BindHostOutputs()
    {
        var description = new TextureDescription { Width = 64, Height = 64, MipLevels = 1, ArraySize = 1,
            Format = 28, SampleCount = 1, BindFlags = 0x20 };
        var color = CreateOutputView(description, 9); // ID3D11Device::CreateRenderTargetView
        try
        {
            description.Format = 45; // DXGI_FORMAT_D24_UNORM_S8_UINT
            description.BindFlags = 0x40; // D3D11_BIND_DEPTH_STENCIL
            var depth = CreateOutputView(description, 10); // ID3D11Device::CreateDepthStencilView
            nint* slots = stackalloc nint[] { 0, color };
            var bind = (delegate* unmanaged[Stdcall]<nint, uint, nint*, nint, void>)(*(nint**)_context)[33];
            bind(_context, 2, slots, depth);
            return (color, depth);
        }
        catch { Marshal.Release(color); throw; }
    }

    public (nint First, nint Second, nint Depth) OutputBindings()
    {
        nint* slots = stackalloc nint[2];
        nint depth = 0;
        var get = (delegate* unmanaged[Stdcall]<nint, uint, nint*, nint*, void>)(*(nint**)_context)[89];
        get(_context, 2, slots, &depth);
        for (var i = 0; i < 2; i++)
            if (slots[i] != 0) Marshal.Release(slots[i]);
        if (depth != 0) Marshal.Release(depth);
        return (slots[0], slots[1], depth);
    }

    public nint BindCompositeTargetAsInput()
    {
        var view = CreateView(_texture, 7); // ID3D11Device::CreateShaderResourceView
        var bind = (delegate* unmanaged[Stdcall]<nint, uint, uint, nint*, void>)(*(nint**)_context)[8];
        bind(_context, 0, 1, &view);
        return view;
    }

    public nint PixelShaderInput()
    {
        nint view = 0;
        var get = (delegate* unmanaged[Stdcall]<nint, uint, uint, nint*, void>)(*(nint**)_context)[73];
        get(_context, 0, 1, &view);
        if (view != 0) Marshal.Release(view);
        return view;
    }

    private nint CreateTexture(TextureDescription description)
    {
        var create = (delegate* unmanaged[Stdcall]<nint, TextureDescription*, void*, nint*, int>)(*(nint**)Device)[5];
        nint texture = 0;
        Check(create(Device, &description, null, &texture));
        return texture;
    }

    private nint CreateOutputView(TextureDescription description, int viewSlot)
    {
        var texture = CreateTexture(description);
        try { return CreateView(texture, viewSlot); }
        finally { Marshal.Release(texture); }
    }

    private nint CreateView(nint texture, int slot)
    {
        var create = (delegate* unmanaged[Stdcall]<nint, nint, void*, nint*, int>)(*(nint**)Device)[slot];
        nint view = 0;
        Check(create(Device, texture, null, &view));
        return view;
    }

    public (byte Red, byte Green, byte Blue, byte Alpha) ReadPixel(int x = 32, int y = 32)
    {
        var copy = (delegate* unmanaged[Stdcall]<nint, nint, nint, void>)(*(nint**)_context)[47];
        var map = (delegate* unmanaged[Stdcall]<nint, nint, uint, uint, uint, MappedResource*, int>)(*(nint**)_context)[14];
        var unmap = (delegate* unmanaged[Stdcall]<nint, nint, uint, void>)(*(nint**)_context)[15];
        copy(_context, _staging, _texture);
        MappedResource mapped = default;
        Check(map(_context, _staging, 0, 1, 0, &mapped));
        try
        {
            byte* pixel = (byte*)mapped.Data + y * mapped.RowPitch + x * 4;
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

    public nint BindDiscardingGeometryShader()
    {
        ReadOnlySpan<byte> source = """
            struct Vertex { float4 position : SV_Position; float4 color : COLOR0; float2 uv : TEXCOORD0; };
            [maxvertexcount(3)]
            void Main(triangle Vertex vertices[3], inout TriangleStream<Vertex> stream)
            {
                if (vertices[0].position.x < -10.0)
                {
                    stream.Append(vertices[0]);
                    stream.Append(vertices[1]);
                    stream.Append(vertices[2]);
                }
            }
            """u8;
        nint code = 0;
        try
        {
            fixed (byte* text = source)
            fixed (byte* entry = "Main\0"u8)
            fixed (byte* profile = "gs_4_0\0"u8)
                Check(D3DCompile(text, (nuint)source.Length, null, null, null, entry, profile, 0, 0, &code, null));

            var data = (delegate* unmanaged[Stdcall]<nint, void*>)(*(nint**)code)[3];
            var size = (delegate* unmanaged[Stdcall]<nint, nuint>)(*(nint**)code)[4];
            var create = (delegate* unmanaged[Stdcall]<nint, void*, nuint, nint, nint*, int>)(*(nint**)Device)[13];
            nint shader = 0;
            Check(create(Device, data(code), size(code), 0, &shader));
            var bind = (delegate* unmanaged[Stdcall]<nint, nint, nint*, uint, void>)(*(nint**)_context)[23];
            bind(_context, shader, null, 0);
            return shader;
        }
        finally { if (code != 0) Marshal.Release(code); }
    }

    public nint GeometryShader()
    {
        nint shader = 0;
        var get = (delegate* unmanaged[Stdcall]<nint, nint*, nint*, uint*, void>)(*(nint**)_context)[82];
        get(_context, &shader, null, null);
        if (shader != 0) Marshal.Release(shader);
        return shader;
    }

    [LibraryImport("d3dcompiler_47")]
    private static partial int D3DCompile(byte* source, nuint length, byte* sourceName, void* defines, void* include,
        byte* entry, byte* target, uint flags1, uint flags2, nint* code, nint* errors);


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
