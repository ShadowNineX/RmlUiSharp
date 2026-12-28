#if defined(RML_SPIRV)
#define COLOR_LOCATION [[vk::location(0)]]
#define UV_LOCATION [[vk::location(1)]]
#else
#define COLOR_LOCATION
#define UV_LOCATION
#endif

// Gradient conventions follow the RmlUi 6.3 GL3 backend.
cbuffer Gradient : register(b0, space3) {
    float4 Control; // kind, stop count, repeating
    float4 Axis;    // p.xy, v.xy
    float4 Positions[4];
    float4 Colors[16];
};

float position(int i) {
    return Positions[i / 4][i % 4];
}

float4 main(COLOR_LOCATION float4 color : TEXCOORD0, UV_LOCATION float2 uv : TEXCOORD1) : SV_Target0 {
    const int kind = int(Control.x);
    const int count = int(Control.y);
    const float first = position(0);
    const float last = position(count - 1);
    if (kind == 3 || count == 1 || (Control.z != 0.0 && last <= first))
        return color * Colors[count - 1];

    const float2 d = uv - Axis.xy;
    const float2 v = Axis.zw;
    float t;
    if (kind == 0) {
        t = dot(v, d);
    } else if (kind == 1) {
        const float2 radial = v * d;
        const float scale = max(abs(radial.x), abs(radial.y));
        t = scale <= 0.0 ? 0.0 : scale * length(radial / scale);
    } else {
        const float scale = max(abs(d.x), abs(d.y));
        const float2 delta = scale <= 0.0 ? float2(0, 0) : d / scale;
        const float2 rotation = float2(v.x * delta.x + v.y * delta.y, -v.y * delta.x + v.x * delta.y);
        t = scale <= 0.0 ? 0.5 : 0.5 + atan2(-rotation.x, rotation.y) / (2.0 * 3.141592653589793);
    }
    if (!isfinite(t)) t = t < 0.0 ? first : last;
    else if (Control.z != 0.0) {
        const float phase = (t - first) / (last - first);
        t = isfinite(phase) ? lerp(first, last, frac(phase)) : last;
    }

    float4 result = Colors[0];
    for (int i = 1; i < count; ++i) {
        const float a = position(i - 1);
        const float b = position(i);
        const float amount = t >= b ? 1.0 : (t <= a ? 0.0 : smoothstep(a, b, t));
        result = lerp(result, Colors[i], amount);
    }
    return color * result;
}
