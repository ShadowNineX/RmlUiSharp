using System.Globalization;
using System.Numerics;
using System.Text;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp;

public sealed partial class SkiaRenderer
{
    private SKPath? _mask;
    private bool _maskEnabled;
    private readonly Dictionary<nuint, SKShader> _shaders = [];
    private readonly Dictionary<nuint, SKRuntimeEffectUniforms> _creationUniforms = [];
    private SKRuntimeEffect? _creation;
    private nuint _nextShader;
    private readonly List<SKSurface> _layers = [];
    private SKCanvas CurrentCanvas => _layers.Count == 0 ? Canvas : _layers[^1].Canvas;

    // "Creation" by Danilo Guanabara, adapted from the RmlUi 6.3 GL3 backend.
    // https://www.shadertoy.com/view/XsXXDn
    private const string CreationSource = """
        uniform float aspect;
        uniform float seconds;
        half4 main(float2 coord) {
            float2 p = (coord - 0.5) * float2(aspect, 1.0);
            float radius = max(length(p), 0.000001);
            float3 color;
            for (int i = 0; i < 3; ++i) {
                float phase = seconds + float(i) * 0.07;
                float2 uv = coord + (p / radius) * (sin(phase) + 1.0) * abs(sin(radius * 9.0 - 2.0 * phase));
                color[i] = 0.01 / max(length(fract(uv) - 0.5), 0.000001);
            }
            return half4(color / radius, 1.0);
        }
        """;

    /// <inheritdoc />
    public void EnableClipMask(bool enable)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _maskEnabled = enable;
    }

    /// <inheritdoc />
    public void RenderToClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_maskEnabled) throw new InvalidOperationException("Enable the clip mask before updating it.");
        if (!Enum.IsDefined(operation)) throw new ArgumentOutOfRangeException(nameof(operation));
        if (indices.Length % 3 != 0) throw new ArgumentException("Expected triangles.", nameof(indices));
        using var geometry = new SKPath();
        for (int i = 0; i < indices.Length; i += 3)
        {
            for (int j = 0; j < 3; j++) if ((uint)indices[i + j] >= (uint)vertices.Length) throw new ArgumentOutOfRangeException(nameof(indices));
            using var builder = new SKPathBuilder();
            var a = vertices[indices[i]].Position; var b = vertices[indices[i + 1]].Position; var c = vertices[indices[i + 2]].Position;
            builder.MoveTo(a.X, a.Y); builder.LineTo(b.X, b.Y); builder.LineTo(c.X, c.Y); builder.Close();
            using var triangle = builder.Detach();
            if (!geometry.Op(triangle, SKPathOp.Union, geometry)) throw new InvalidOperationException("Could not combine clip geometry.");
        }
        var m = _transform;
        var matrix = new SKMatrix(m.M11, m.M21, m.M41, m.M12, m.M22, m.M42, m.M14, m.M24, m.M44);
        matrix = SKMatrix.Concat(matrix, SKMatrix.CreateTranslation(translation.X, translation.Y));
        geometry.Transform(matrix);
        if (operation == RmlClipMaskOperation.SetInverse) geometry.FillType = SKPathFillType.InverseWinding;
        SKPath replacement;
        if (operation == RmlClipMaskOperation.Intersect)
        {
            if (_mask is null) throw new InvalidOperationException("Set a clip mask before intersecting it.");
            replacement = _mask.Op(geometry, SKPathOp.Intersect) ?? throw new InvalidOperationException("Could not intersect clip geometry.");
        }
        else replacement = new SKPath(geometry);
        _mask?.Dispose();
        _mask = replacement;
    }

    private void ApplyClipMask(SKCanvas canvas)
    {
        if (_maskEnabled && _mask is not null) canvas.ClipPath(_mask, SKClipOperation.Intersect, false);
    }

    /// <inheritdoc />
    public nuint CompileShader(string name, RmlShaderParameters parameters)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(name);
        if (name == "shader" && parameters.Value == "creation")
        {
            var width = parameters.Dimensions.X;
            var height = parameters.Dimensions.Y;
            if (width <= 0 || height <= 0 || !float.IsFinite(width) || !float.IsFinite(height) ||
                !float.IsFinite(width / height)) return 0;
            _creation ??= SKRuntimeEffect.CreateShader(CreationSource, out _);
            if (_creation is null) return 0;
            var handle = checked(++_nextShader);
            _creationUniforms.Add(handle, new(_creation) { ["aspect"] = width / height });
            return handle;
        }
        if (name is not ("linear-gradient" or "radial-gradient" or "conic-gradient")) return 0;
        var stops = parameters.ColorStops;
        if (stops is null || stops.Count < 2) return 0;
        static string Number(float value)
        {
            if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
            string result = value.ToString("R", CultureInfo.InvariantCulture);
            return result.Contains('.') || result.Contains('E') || result.Contains('e') ? result : result + ".0";
        }
        static string Vector(Vector2 value) => $"float2({Number(value.X)},{Number(value.Y)})";
        float first = stops[0].Position, last = stops[^1].Position;
        if (!float.IsFinite(first) || !float.IsFinite(last) || (parameters.Repeating && last <= first)) return 0;
        for (int i = 1; i < stops.Count; i++)
            if (!float.IsFinite(stops[i].Position) || stops[i].Position < stops[i - 1].Position) return 0;
        var source = new StringBuilder("half4 main(float2 coord) { float t; ");
        if (name == "linear-gradient")
        {
            var delta = parameters.P1 - parameters.P0;
            if (delta.LengthSquared() <= 0 || !float.IsFinite(delta.LengthSquared())) return 0;
            source.Append($"float2 v={Vector(delta)}; t=dot(v,coord-{Vector(parameters.P0)})/dot(v,v); ");
        }
        else if (name == "radial-gradient")
        {
            if (parameters.Radius.X <= 0 || parameters.Radius.Y <= 0) return 0;
            source.Append($"t=length((coord-{Vector(parameters.Center)})/{Vector(parameters.Radius)}); ");
        }
        else
        {
            float cs = MathF.Cos(parameters.Angle), sn = MathF.Sin(parameters.Angle);
            source.Append($"float2 v=coord-{Vector(parameters.Center)}; float2 r=float2({Number(cs)}*v.x+{Number(sn)}*v.y,-{Number(sn)}*v.x+{Number(cs)}*v.y); t=0.5+atan(-r.x,r.y)/6.28318530718; ");
        }
        if (parameters.Repeating)
            source.Append($"t={Number(first)}+fract((t-{Number(first)})/{Number(last - first)})*{Number(last - first)}; ");
        static string Color(RmlColor color) => $"half4({Number(color.Red / 255f)},{Number(color.Green / 255f)},{Number(color.Blue / 255f)},{Number(color.Alpha / 255f)})";
        source.Append($"half4 color={Color(stops[0].Color)}; ");
        for (int i = 1; i < stops.Count; i++)
        {
            float a = stops[i - 1].Position, b = stops[i].Position;
            string factor = b <= a ? $"step({Number(b)},t)" : $"smoothstep({Number(a)},{Number(b)},t)";
            source.Append($"color=mix(color,{Color(stops[i].Color)},{factor}); ");
        }
        source.Append("return color; }");
        using var effect = SKRuntimeEffect.CreateShader(source.ToString(), out _);
        if (effect is null) return 0;
        var shader = effect.ToShader();
        if (shader is null) return 0;
        try
        {
            var handle = checked(++_nextShader);
            _shaders.Add(handle, shader);
            return handle;
        }
        catch { shader.Dispose(); throw; }
    }

    /// <inheritdoc />
    public void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture, double elapsedTime = 0)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_creationUniforms.TryGetValue(shader, out var uniforms))
        {
            if (!float.IsFinite((float)elapsedTime)) throw new ArgumentOutOfRangeException(nameof(elapsedTime));
            uniforms["seconds"] = (float)elapsedTime;
            using var frame = _creation!.ToShader(uniforms) ?? throw new InvalidOperationException("Failed to create a Skia shader instance.");
            // The pinned creation shader obtains RGB from the effect and coverage from vertex alpha.
            DrawCore(vertices, indices, translation, 0, frame, vertexAlphaOnly: true);
            return;
        }
        if (!_shaders.TryGetValue(shader, out var effect)) throw new ArgumentException("Unknown shader handle.", nameof(shader));
        DrawCore(vertices, indices, translation, 0, effect);
    }

    /// <inheritdoc />
    public void ReleaseShader(nuint shader)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_shaders.Remove(shader, out var effect)) effect.Dispose();
        if (_creationUniforms.Remove(shader, out var uniforms)) uniforms.Dispose();
    }

    private void DisposeEffects()
    {
        _mask?.Dispose(); _mask = null;
        foreach (var shader in _shaders.Values) shader.Dispose();
        _shaders.Clear();
        foreach (var uniforms in _creationUniforms.Values) uniforms.Dispose();
        _creationUniforms.Clear();
        _creation?.Dispose();
        foreach (var filter in _filters.Values) filter.Dispose();
        _filters.Clear();
        foreach (var layer in _layers) layer.Dispose();
        _layers.Clear();
    }
}
