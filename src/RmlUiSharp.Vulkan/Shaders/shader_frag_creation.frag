#version 450
// "Creation" by Danilo Guanabara, adapted from the RmlUi 6.3 GL3 backend.
// Copyright (c) 2008-2010 CodePoint Ltd, Shift Technology Ltd and contributors; MIT license.
layout(set = 0, binding = 1, std140) uniform UserData {
    mat4 transform;
    vec2 translate;
    vec4 control; // elapsed seconds, width, height
} data;
layout(location = 0) in vec2 fragTexCoord;
layout(location = 1) in vec4 fragColor;
layout(location = 0) out vec4 finalColor;

void main() {
    vec3 c;
    float l = 0.0;
    for (int i = 0; i < 3; ++i) {
        vec2 p = fragTexCoord;
        vec2 uv = p;
        p -= 0.5;
        p.x *= data.control.y / data.control.z;
        float z = data.control.x + float(i) * 0.07;
        l = max(length(p), 0.000001);
        uv += p / l * (sin(z) + 1.0) * abs(sin(l * 9.0 - z - z));
        c[i] = 0.01 / max(length(mod(uv, 1.0) - 0.5), 0.000001);
    }
    finalColor = vec4(c / l, fragColor.a);
}
