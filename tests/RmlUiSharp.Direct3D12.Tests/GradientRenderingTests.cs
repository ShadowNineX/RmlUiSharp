using System.Numerics;
using System.Runtime.Versioning;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace RmlUiSharp.Direct3D12.Tests;

[Collection("Direct3D12 WARP")]
public sealed class GradientRenderingTests
{
    private const string Linear = "linear-gradient";
    [Fact]
    public void GradientHandlesValidateInputsAndCanBeReleasedBeforeRecording()
    {
        if (OperatingSystem.IsWindows()) ValidateGradientHandles();
        else Assert.Skip("Direct3D 12 requires Windows.");
    }

    [SupportedOSPlatform("windows")]
    private static void ValidateGradientHandles()
    {
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory4>();
        using var adapter = factory.EnumWarpAdapter<IDXGIAdapter>();
        using var device = D3D12.D3D12CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_11_0);
        var renderer = new Direct3D12Renderer(device, Format.R8G8B8A8_UNorm);
        var parameters = new RmlShaderParameters(false, Vector2.Zero, new Vector2(16, 0), new Vector2(8, 8),
            new Vector2(8, 8), 0, "", new Vector2(16, 16),
            [new RmlColorStop(0, new RmlColor(128, 0, 0, 128)), new RmlColorStop(1, new RmlColor(0, 0, 128, 128))]);
        Assert.Equal((nuint)0, renderer.CompileShader("shader", parameters));
        Assert.Equal((nuint)0, renderer.CompileShader("creation", parameters with { Value = "creation" }));
        var creation = parameters with { Value = "creation", Dimensions = new Vector2(16, 16), ColorStops = [] };
        Assert.Throws<ArgumentException>(() => renderer.CompileShader("shader", creation with { Dimensions = Vector2.Zero }));
        Assert.Throws<ArgumentException>(() => renderer.CompileShader("shader", creation with { Dimensions = new Vector2(float.NaN, 1) }));
        var creationHandle = renderer.CompileShader("shader", creation);
        Assert.NotEqual((nuint)0, creationHandle);
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.RenderShader(creationHandle, [], [], Vector2.Zero, 0, double.NaN));
        Assert.Throws<InvalidOperationException>(() => renderer.RenderShader(creationHandle, [], [], Vector2.Zero, 0, 3.25));
        renderer.ReleaseShader(creationHandle);
        Assert.Throws<ArgumentException>(() => renderer.RenderShader(creationHandle, [], [], Vector2.Zero, 0));
        Assert.Throws<ArgumentNullException>(() => renderer.CompileShader(null!, parameters));
        Assert.Throws<ArgumentNullException>(() => renderer.CompileShader(Linear, parameters with { ColorStops = null! }));
        Assert.Throws<ArgumentException>(() => renderer.CompileShader(Linear, parameters with { ColorStops = [] }));
        Assert.Throws<ArgumentException>(() => renderer.CompileShader(Linear, parameters with { P0 = new Vector2(float.NaN, 0) }));
        Assert.Throws<ArgumentException>(() => renderer.CompileShader("radial-gradient", parameters with { Radius = Vector2.Zero }));
        Assert.Throws<ArgumentException>(() => renderer.CompileShader("conic-gradient", parameters with { Angle = float.NaN }));
        Assert.Throws<ArgumentException>(() => renderer.CompileShader(Linear, parameters with { ColorStops = [new(float.NaN, new())] }));
        var many = Enumerable.Range(0, 20).Select(i => new RmlColorStop(i / 19f, new RmlColor(0, 0, 0, 255))).ToArray();
        var handle = renderer.CompileShader(Linear, parameters with { ColorStops = many });
        Assert.NotEqual((nuint)0, handle);
        Assert.Throws<InvalidOperationException>(() => renderer.RenderShader(handle, [], [], Vector2.Zero, 0));
        renderer.ReleaseShader(handle);
        renderer.ReleaseShader(handle);
        Assert.Throws<ArgumentException>(() => renderer.RenderShader(handle, [], [], Vector2.Zero, 0));
        renderer.Dispose();
        Assert.Throws<ObjectDisposedException>(() => renderer.CompileShader(Linear, parameters));
        Assert.Throws<ObjectDisposedException>(() => renderer.ReleaseShader(handle));
        Assert.Throws<ObjectDisposedException>(() => renderer.RenderShader(handle, [], [], Vector2.Zero, 0));
    }

    internal static void AssertGradientPixels(byte[] pixels, int pitch, int top)
    {
        (byte R, byte G, byte B, byte A) Pixel(int x, int y)
        {
            int p = (top + y) * pitch + x * 4;
            return (pixels[p], pixels[p + 1], pixels[p + 2], pixels[p + 3]);
        }
        var left = Pixel(2, 8);
        var right = Pixel(14, 8);
        Assert.True(left.R > left.B && right.B > right.R, $"Linear {left} {right}");
        Assert.InRange(left.A, (byte)134, (byte)138);
        Assert.True(left.R <= left.A && right.B <= right.A);
        var center = Pixel(24, 8);
        var edge = Pixel(17, 8);
        Assert.True(center.R > center.B && edge.B > edge.R, $"Radial {center} {edge}");
        var conicLeft = Pixel(34, 8);
        var conicRight = Pixel(46, 8);
        Assert.True(conicLeft.B > conicLeft.R && conicRight.R > conicRight.B, $"Conic {conicLeft} {conicRight}");
        Assert.InRange(Math.Abs(Pixel(49, 8).R - Pixel(57, 8).R), 0, 8);
        var repeatedLinear = Pixel(49, 8);
        var repeatedLinearBlue = Pixel(53, 8);
        Assert.True(repeatedLinear.R > repeatedLinear.B && repeatedLinearBlue.B > repeatedLinearBlue.R);
        var repeatedRadial = Pixel(72, 8);
        var repeatedRadialBlue = Pixel(74, 8);
        Assert.True(repeatedRadial.R > repeatedRadial.B && repeatedRadialBlue.B > repeatedRadialBlue.R);
        var repeatedConic = Pixel(82, 8);
        var repeatedConicOther = Pixel(88, 2);
        Assert.NotEqual(repeatedConic, repeatedConicOther);
        Assert.InRange(Math.Abs(repeatedConic.R - Pixel(94, 8).R), 0, 8);
    }
}
