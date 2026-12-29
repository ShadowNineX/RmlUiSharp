using Microsoft.Xna.Framework.Graphics;
using MonoGame.Framework.Utilities;
using RmlUiSharp.MonoGame;

namespace RmlUiSharp.MonoGame.Tests;

public sealed class EffectProfileTests
{
    [Theory]
    [InlineData("ColorMatrix")]
    [InlineData("Decorators")]
    [InlineData("SpatialFilters")]
    public void EmbeddedEffectsMatchTheSelectedBackend(string effect)
    {
        var gl = ReadHeader(effect, GraphicsBackend.OpenGL, GraphicsProfile.Reach);
        var dx = ReadHeader(effect, GraphicsBackend.DirectX, GraphicsProfile.HiDef);
        Assert.Equal(gl, ReadHeader(effect, GraphicsBackend.OpenGL, GraphicsProfile.HiDef));
        Assert.Equal(gl.Version, dx.Version);
        Assert.Equal(0, gl.Profile);
        Assert.Equal(1, dx.Profile);
    }

    [Fact]
    public void RejectsUnsupportedLayerProfilesBeforeLoadingEffects()
    {
        Assert.Throws<PlatformNotSupportedException>(() =>
            MonoGameRenderer.LayerEffectSuffix(GraphicsBackend.DirectX, GraphicsProfile.Reach));
        Assert.Throws<PlatformNotSupportedException>(() =>
            MonoGameRenderer.LayerEffectSuffix(GraphicsBackend.DirectX12, GraphicsProfile.HiDef));
    }

    private static (int Version, int Profile) ReadHeader(string effect, GraphicsBackend backend, GraphicsProfile profile)
    {
        string suffix = MonoGameRenderer.LayerEffectSuffix(backend, profile);
        using var stream = typeof(MonoGameRenderer).Assembly.GetManifestResourceStream($"RmlUiSharp.MonoGame.{effect}{suffix}");
        Assert.NotNull(stream);
        Span<byte> header = stackalloc byte[6];
        stream.ReadExactly(header);
        Assert.True(header[..4].SequenceEqual("MGFX"u8));
        return (header[4], header[5]);
    }
}
