using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Framework.Utilities;

namespace RmlUiSharp.MonoGame;

public sealed partial class MonoGameRenderer
{
    private readonly record struct ColorMatrix(Vector4 Red, Vector4 Green, Vector4 Blue);
    private Effect? _colorMatrixEffect;

    private const string DirectX11EffectSuffix = ".DirectX_11.mgfxo";
    private readonly string? _effectSuffix;

    internal static string LayerEffectSuffix(GraphicsBackend backend, GraphicsProfile profile) => backend switch
    {
        GraphicsBackend.OpenGL => ".mgfxo",
        GraphicsBackend.DirectX when profile == GraphicsProfile.HiDef => DirectX11EffectSuffix,
        GraphicsBackend.DirectX => throw new PlatformNotSupportedException("MonoGame DirectX 11 layer effects require HiDef."),
        _ => throw new PlatformNotSupportedException($"No MonoGame layer effects are available for {backend}.")
    };

    private Effect LoadEffect(string name)
    {
        string resource = $"RmlUiSharp.MonoGame.{name}{_effectSuffix}";
        using var bytecode = typeof(MonoGameRenderer).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing embedded MonoGame effect {resource}.");
        using var buffer = new MemoryStream();
        bytecode.CopyTo(buffer);
        return new Effect(_device, buffer.ToArray());
    }

    private void ApplyColorMatrix(RenderTarget2D source, RenderTarget2D output, ColorMatrix matrix, Rectangle bounds)
    {
        var effect = _colorMatrixEffect!;
        effect.Parameters["Red"].SetValue(matrix.Red);
        effect.Parameters["Green"].SetValue(matrix.Green);
        effect.Parameters["Blue"].SetValue(matrix.Blue);
        BindTarget(output);
        CopySurface(source, bounds, bounds, BlendState.Opaque, DepthStencilState.None, _clip, effect: effect);
    }

    // RmlUi 6.3 GL3 applies these matrices in premultiplied space. The last component scales alpha as a bias.
    private static ColorMatrix? MakeColorMatrix(string name, float value) => name switch
    {
        "brightness" => ScaleAndBias(value, 0),
        "contrast" => ScaleAndBias(value, .5f - .5f * value),
        "invert" => Invert(Math.Clamp(value, 0, 1)),
        "grayscale" => MixRows(value, new(.2126f, .7152f, .0722f, 0), new(.2126f, .7152f, .0722f, 0), new(.2126f, .7152f, .0722f, 0)),
        "sepia" => MixRows(value, new(.393f, .769f, .189f, 0), new(.349f, .686f, .168f, 0), new(.272f, .534f, .131f, 0)),
        "saturate" => MixRows(1 - value, new(.213f, .715f, .072f, 0), new(.213f, .715f, .072f, 0), new(.213f, .715f, .072f, 0)),
        "hue-rotate" => HueRotation(value),
        _ => null
    };

    private static ColorMatrix ScaleAndBias(float scale, float bias) =>
        new(new(scale, 0, 0, bias), new(0, scale, 0, bias), new(0, 0, scale, bias));

    private static ColorMatrix Invert(float value) => ScaleAndBias(1 - 2 * value, value);

    private static ColorMatrix MixRows(float amount, Vector4 red, Vector4 green, Vector4 blue)
    {
        float identity = 1 - amount;
        return new(red * amount + Vector4.UnitX * identity,
            green * amount + Vector4.UnitY * identity, blue * amount + Vector4.UnitZ * identity);
    }

    private static ColorMatrix HueRotation(float radians)
    {
        var (s, c) = MathF.SinCos(radians);
        return new(
            new(.213f + .787f * c - .213f * s, .715f - .715f * c - .715f * s, .072f - .072f * c + .928f * s, 0),
            new(.213f - .213f * c + .143f * s, .715f + .285f * c + .140f * s, .072f - .072f * c - .283f * s, 0),
            new(.213f - .213f * c - .787f * s, .715f - .715f * c + .715f * s, .072f + .928f * c + .072f * s, 0));
    }
}
