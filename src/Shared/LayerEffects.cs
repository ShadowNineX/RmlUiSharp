using System.Numerics;

namespace RmlUiSharp;

// Operation indices are part of the uniform layout shared by the Vulkan and D3D12 shaders.
internal enum FilterOp
{
    Copy, Opacity, Brightness, Contrast, Invert, Grayscale, Sepia, HueRotate, Saturate,
    BlurX, BlurY, DropShadow, Mask
}

internal static class LayerEffects
{
    internal static FilterOp Parse(string name, RmlFilterParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!float.IsFinite(parameters.Value) || !float.IsFinite(parameters.Sigma) || parameters.Sigma < 0 ||
            !float.IsFinite(parameters.Offset.X) || !float.IsFinite(parameters.Offset.Y))
            return FilterOp.Copy;

        return name switch
        {
            "opacity" => FilterOp.Opacity,
            "brightness" => FilterOp.Brightness,
            "contrast" => FilterOp.Contrast,
            "invert" => FilterOp.Invert,
            "grayscale" => FilterOp.Grayscale,
            "sepia" => FilterOp.Sepia,
            "hue-rotate" => FilterOp.HueRotate,
            "saturate" => FilterOp.Saturate,
            "blur" => FilterOp.BlurX,
            "drop-shadow" => FilterOp.DropShadow,
            _ => FilterOp.Copy
        };
    }

    internal static (Vector4 Control, Vector4 Color) Constants(FilterOp op, RmlFilterParameters parameters)
    {
        var value = op is FilterOp.BlurX or FilterOp.BlurY ? parameters.Sigma : parameters.Value;
        var color = parameters.Color;
        float alpha = color.Alpha / 255f;
        return (new((int)op, value, parameters.Offset.X, parameters.Offset.Y),
            new(color.Red * alpha / 255f, color.Green * alpha / 255f, color.Blue * alpha / 255f, alpha));
    }
}
