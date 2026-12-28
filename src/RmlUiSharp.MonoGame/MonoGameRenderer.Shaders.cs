using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NVector2 = System.Numerics.Vector2;

namespace RmlUiSharp.MonoGame;

public sealed partial class MonoGameRenderer
{
    private const int MaxGradientStops = 16;
    private const string DecoratorEffectResource = "RmlUiSharp.MonoGame.Decorators.mgfxo";
    private enum GradientKind { Linear, Radial, Conic }
    private abstract record DecoratorShader;
    private sealed record GradientShader(GradientKind Kind, Vector4 Coordinates, Vector2 RepeatRange, Vector4[] Positions,
        Vector4[] Colors) : DecoratorShader;
    private sealed record CreationShader(float AspectRatio) : DecoratorShader;
    private readonly Dictionary<nuint, DecoratorShader> _decoratorShaders = [];
    private Effect? _decoratorEffect;
    private nuint _nextShader;

    /// <inheritdoc />
    /// <remarks>Available through <see cref="CreateWithLayers"/>. Uses up to the first 16 premultiplied gradient stops.</remarks>
    public nuint CompileShader(string name, RmlShaderParameters parameters)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(name);
        if (!_enableLayers) return 0;
        DecoratorShader? shader = name switch
        {
            "linear-gradient" => CompileGradient(GradientKind.Linear, parameters),
            "radial-gradient" => CompileGradient(GradientKind.Radial, parameters),
            "conic-gradient" => CompileGradient(GradientKind.Conic, parameters),
            "shader" when parameters.Value == "creation" => CompileCreation(parameters.Dimensions),
            _ => null
        };
        if (shader is null) return 0;
        _decoratorEffect ??= LoadEffect(DecoratorEffectResource);
        var handle = checked(++_nextShader);
        _decoratorShaders.Add(handle, shader);
        return handle;
    }

    private static CreationShader? CompileCreation(NVector2 dimensions)
    {
        if (!IsFinite(dimensions) || dimensions.X <= 0 || dimensions.Y <= 0) return null;
        float aspect = dimensions.X / dimensions.Y;
        return float.IsFinite(aspect) ? new(aspect) : null;
    }

    private static GradientShader? CompileGradient(GradientKind kind, RmlShaderParameters parameters)
    {
        if (parameters.ColorStops is not { Count: > 0 } stops ||
            !TryGetGradientCoordinates(kind, parameters, out var coordinates)) return null;

        int count = Math.Min(stops.Count, MaxGradientStops);
        Span<float> positions = stackalloc float[MaxGradientStops];
        var colors = new Vector4[MaxGradientStops];
        for (int i = 0; i < count; i++)
        {
            var stop = stops[i];
            if (!float.IsFinite(stop.Position) || (i > 0 && stop.Position < positions[i - 1])) return null;
            positions[i] = stop.Position;
            colors[i] = new Vector4(stop.Color.Red, stop.Color.Green, stop.Color.Blue, stop.Color.Alpha) / 255f;
        }

        float period = parameters.Repeating ? positions[count - 1] - positions[0] : 0;
        if (parameters.Repeating && (!float.IsFinite(period) || period <= 0)) return null;
        // The GL3 shader compares at most 16 stops. Pad unused entries to make the fixed-size GPU loop a no-op there.
        positions[count..].Fill(positions[count - 1]);
        colors.AsSpan(count).Fill(colors[count - 1]);
        Vector4[] packedPositions =
        [
            new(positions[0], positions[1], positions[2], positions[3]),
            new(positions[4], positions[5], positions[6], positions[7]),
            new(positions[8], positions[9], positions[10], positions[11]),
            new(positions[12], positions[13], positions[14], positions[15])
        ];
        return new(kind, coordinates, new(positions[0], period), packedPositions, colors);
    }

    private static bool TryGetGradientCoordinates(GradientKind kind, RmlShaderParameters parameters, out Vector4 coordinates)
    {
        coordinates = default;
        var origin = kind == GradientKind.Linear ? parameters.P0 : parameters.Center;
        if (!IsFinite(origin)) return false;
        var axis = kind switch
        {
            GradientKind.Linear => parameters.P1 - origin,
            GradientKind.Radial => NVector2.One / parameters.Radius,
            _ => new NVector2(MathF.Cos(parameters.Angle), MathF.Sin(parameters.Angle))
        };
        if (!IsFinite(axis)) return false;
        if (kind == GradientKind.Linear && !float.IsFinite(axis.LengthSquared())) return false;
        if (kind == GradientKind.Radial && (axis.X <= 0 || axis.Y <= 0)) return false;
        coordinates = new(origin.X, origin.Y, axis.X, axis.Y);
        return true;
    }

    private static bool IsFinite(NVector2 value) => float.IsFinite(value.X) && float.IsFinite(value.Y);

    /// <inheritdoc />
    /// <remarks>The supported RmlUi shaders ignore texture handles. Creation uses the supplied elapsed time.</remarks>
    public void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
        NVector2 translation, nuint texture, double elapsedTime = 0)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_enableLayers) return;
        if (!_decoratorShaders.TryGetValue(shader, out var compiled))
            throw new ArgumentException("Unknown shader handle.", nameof(shader));
        if (_layers.Count == 0) RequireBaseTarget();
        var effect = _decoratorEffect!;
        switch (compiled)
        {
            case GradientShader gradient:
                effect.CurrentTechnique = effect.Techniques["Gradient"];
                effect.Parameters["GradientKind"].SetValue((float)gradient.Kind);
                effect.Parameters["GradientCoordinates"].SetValue(gradient.Coordinates);
                effect.Parameters["RepeatRange"].SetValue(gradient.RepeatRange);
                effect.Parameters["StopPositions"].SetValue(gradient.Positions);
                effect.Parameters["StopColors"].SetValue(gradient.Colors);
                break;
            case CreationShader creation:
                var elapsed = (float)elapsedTime;
                if (!float.IsFinite(elapsed)) throw new ArgumentOutOfRangeException(nameof(elapsedTime));
                effect.CurrentTechnique = effect.Techniques["Creation"];
                effect.Parameters["CreationInfo"].SetValue(new Vector2(elapsed, creation.AspectRatio));
                break;
        }
        DrawCore(vertices, indices, translation, null, GetDrawStencil(), BlendState.AlphaBlend, _transform, _clip, effect);
    }

    /// <inheritdoc />
    public void ReleaseShader(nuint shader)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _decoratorShaders.Remove(shader);
    }

    private void DisposeShaders()
    {
        _decoratorShaders.Clear();
        _decoratorEffect?.Dispose();
    }
}
