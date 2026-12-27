#version 450
// Gradient math adapted from RmlUi 6.3 Backends/RmlUi_Renderer_GL3.cpp.
// Copyright (c) 2008-2010 CodePoint Ltd, Shift Technology Ltd and contributors; MIT license.
layout(set = 0, binding = 1, std140) uniform UserData {
    mat4 transform;
    vec2 translate;
    vec4 control; // function, stop count
    vec4 gradient; // p.xy, v.xy
    vec4 positions[4];
    vec4 colors[16];
} data;
layout(location = 0) in vec2 fragTexCoord;
layout(location = 1) in vec4 fragColor;
layout(location = 0) out vec4 finalColor;

float position(int index) { return data.positions[index / 4][index % 4]; }

void main() {
    int function = int(data.control.x);
    int count = int(data.control.y);
    vec2 p = data.gradient.xy;
    vec2 v = data.gradient.zw;
    float t;
    if (function == 0 || function == 3) {
        t = dot(v, fragTexCoord - p) / dot(v, v);
    } else if (function == 1 || function == 4) {
        t = length(v * (fragTexCoord - p));
    } else {
        vec2 d = fragTexCoord - p;
        vec2 rotated = vec2(v.x * d.x + v.y * d.y, -v.y * d.x + v.x * d.y);
        t = 0.5 + atan(-rotated.x, rotated.y) / (2.0 * 3.141592653589793);
    }
    if (function >= 3) {
        float first = position(0);
        float last = position(count - 1);
        t = first + mod(t - first, last - first);
    }
    vec4 color = data.colors[0];
    for (int i = 1; i < count; ++i) {
        float a = position(i - 1), b = position(i);
        float amount = b <= a ? step(b, t) : smoothstep(a, b, t);
        color = mix(color, data.colors[i], amount);
    }
    finalColor = fragColor * color;
}
