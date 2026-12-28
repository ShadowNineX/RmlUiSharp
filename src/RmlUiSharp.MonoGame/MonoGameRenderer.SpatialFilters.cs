using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RmlUiSharp.MonoGame;

public sealed partial class MonoGameRenderer
{
    private readonly record struct Shadow(Vector2 Offset, Vector4 PremultipliedColor);
    private Effect? _spatialFilterEffect;

    private nuint CompileSpatialFilter(string name, RmlFilterParameters parameters)
    {
        float sigma = parameters.Sigma;
        if (!float.IsFinite(sigma) || sigma < 0) return 0;
        if (name == "blur")
        {
            if (sigma >= .1f) _spatialFilterEffect ??= LoadEffect("RmlUiSharp.MonoGame.SpatialFilters.mgfxo");
            return StoreFilter(new(1, Sigma: sigma));
        }

        if (!float.IsFinite(parameters.Offset.X) || !float.IsFinite(parameters.Offset.Y)) return 0;
        var color = parameters.Color;
        float alpha = color.Alpha / 255f;
        var tint = new Vector4(color.Red * alpha / 255f, color.Green * alpha / 255f, color.Blue * alpha / 255f, alpha);
        _spatialFilterEffect ??= LoadEffect("RmlUiSharp.MonoGame.SpatialFilters.mgfxo");
        return StoreFilter(new(1, Sigma: sigma, Shadow: new(new(parameters.Offset.X, parameters.Offset.Y), tint)));
    }

    private void ApplySpatialFilter(RenderTarget2D source, RenderTarget2D output, LayerFilter filter)
    {
        var region = ResolveClip(_clip, source.Bounds);
        var effect = _spatialFilterEffect!;
        if (filter.Shadow is not { } shadow)
        {
            RenderBlur(source, output, region, filter.Sigma, effect);
            return;
        }

        using var unblurred = filter.Sigma >= .5f ? CreateTarget(output.Width, output.Height) : null;
        try
        {
            effect.CurrentTechnique = effect.Techniques["Shadow"];
            effect.Parameters["Offset"].SetValue(-shadow.Offset / new Vector2(source.Width, source.Height));
            effect.Parameters["ShadowColor"].SetValue(shadow.PremultipliedColor);
            effect.Parameters["UvLimits"].SetValue(UvLimits(region, source.Width, source.Height));
            BindTarget(unblurred ?? output);
            CopySurface(source, region, region, BlendState.Opaque, DepthStencilState.None, _clip, effect: effect, sampling: SamplerState.LinearClamp);
            if (unblurred is not null) RenderBlur(unblurred, output, region, filter.Sigma, effect);
            CopySurface(source, region, region, BlendState.AlphaBlend, DepthStencilState.None, _clip);
        }
        finally
        {
            if (unblurred is not null) BindTarget(output);
        }
    }

    private void RenderBlur(RenderTarget2D source, RenderTarget2D output, Rectangle region, float sigma, Effect effect)
    {
        // Use the pinned GL3 seven-tap kernel and its power-of-two resolution reduction for large radii.
        int levels = (int)Math.Clamp(MathF.Log2(MathF.Max(1, sigma * (2f / 3f))), 0, 10);
        var working = new List<RenderTarget2D>(levels + 2);
        try
        {
            var input = CreateTarget(region.Width, region.Height);
            working.Add(input);
            BindTarget(input);
            CopySurface(source, region, input.Bounds, BlendState.Opaque, DepthStencilState.None, null);
            for (int level = 0; level < levels && (input.Width > 1 || input.Height > 1); level++)
            {
                var smaller = CreateTarget(Math.Max(1, input.Width / 2), Math.Max(1, input.Height / 2));
                working.Add(smaller);
                BindTarget(smaller);
                CopySurface(input, input.Bounds, smaller.Bounds, BlendState.Opaque, DepthStencilState.None, null, sampling: SamplerState.LinearClamp);
                input = smaller;
                sigma *= .5f;
            }

            var temporary = CreateTarget(input.Width, input.Height);
            working.Add(temporary);
            effect.CurrentTechnique = effect.Techniques["Gaussian"];
            effect.Parameters["Weights"].SetValue(BlurWeights(Math.Clamp(sigma, .1f, 3f)));
            effect.Parameters["UvLimits"].SetValue(UvLimits(input.Bounds, input.Width, input.Height));
            DrawBlurPass(input, temporary, effect, new(1f / input.Width, 0));
            DrawBlurPass(temporary, input, effect, new(0, 1f / input.Height));

            BindTarget(output);
            CopySurface(input, input.Bounds, region, BlendState.Opaque, DepthStencilState.None, _clip, sampling: SamplerState.LinearClamp);
        }
        finally
        {
            try { BindTarget(output); }
            finally
            {
                foreach (var target in working) target.Dispose();
            }
        }
    }

    private void DrawBlurPass(RenderTarget2D source, RenderTarget2D output, Effect effect, Vector2 texelOffset)
    {
        effect.Parameters["Offset"].SetValue(texelOffset);
        BindTarget(output);
        CopySurface(source, source.Bounds, output.Bounds, BlendState.Opaque, DepthStencilState.None, null, effect: effect);
    }

    private static Vector4 BlurWeights(float sigma)
    {
        float scale = -.5f / (sigma * sigma);
        var weights = new Vector4(1, MathF.Exp(scale), MathF.Exp(4 * scale), MathF.Exp(9 * scale));
        return weights / (1 + 2 * (weights.Y + weights.Z + weights.W));
    }

    private static Vector4 UvLimits(Rectangle region, int width, int height) =>
        new((region.Left + .5f) / width, (region.Top + .5f) / height, (region.Right - .5f) / width, (region.Bottom - .5f) / height);
}
