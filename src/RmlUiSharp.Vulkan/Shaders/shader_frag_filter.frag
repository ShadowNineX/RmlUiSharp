#version 450
// Filter color math adapted from RmlUi 6.3 Backends/RmlUi_Renderer_GL3.cpp.
// Copyright (c) 2008-2010 CodePoint Ltd, Shift Technology Ltd and contributors; MIT license.
layout(set = 0, binding = 1, std140) uniform UserData {
    mat4 transform;
    vec2 translate;
    vec4 control; // operation, value or sigma, shadow offset in pixels
    vec4 color;   // premultiplied shadow color
    vec4 bounds;  // source scissor: min inclusive, max exclusive, in pixels
} data;
layout(set = 1, binding = 2) uniform sampler2D sourceImage;
layout(set = 2, binding = 2) uniform sampler2D auxiliaryImage;
layout(location = 0) in vec2 fragTexCoord;
layout(location = 1) in vec4 fragColor;
layout(location = 0) out vec4 finalColor;

// Fetch each bilinear neighbor separately so samples crossing the scissor edge
// blend with transparent black instead of leaking pixels outside the region.
vec4 boundedTexel(sampler2D image, ivec2 p) {
    ivec2 size = textureSize(image, 0);
    if (any(lessThan(p, ivec2(0))) || any(greaterThanEqual(p, size)) ||
        any(lessThan(vec2(p), data.bounds.xy)) || any(greaterThanEqual(vec2(p), data.bounds.zw)))
        return vec4(0.0);
    return texelFetch(image, p, 0);
}

vec4 boundedSample(sampler2D image, vec2 pixel) {
    vec2 size = vec2(textureSize(image, 0));
    if (any(lessThan(pixel, vec2(-0.5))) || any(greaterThan(pixel, size + vec2(0.5))))
        return vec4(0.0);
    vec2 p = pixel - vec2(0.5);
    ivec2 base = ivec2(floor(p));
    vec2 f = fract(p);
    return mix(mix(boundedTexel(image, base), boundedTexel(image, base + ivec2(1, 0)), f.x),
               mix(boundedTexel(image, base + ivec2(0, 1)), boundedTexel(image, base + ivec2(1, 1)), f.x), f.y);
}

vec4 blur(vec2 pixel, vec2 axis, float sigma) {
    // At most 25 samples. Wider kernels use evenly spaced Gaussian taps.
    float limit = 2.0 * float(max(textureSize(sourceImage, 0).x, textureSize(sourceImage, 0).y));
    sigma = min(max(sigma, 0.0), limit);
    if (sigma < 0.001) return boundedSample(sourceImage, pixel);
    float stride = max(1.0, ceil(3.0 * sigma / 12.0));
    vec4 total = vec4(0.0);
    float sum = 0.0;
    for (int i = -12; i <= 12; ++i) {
        float distance = float(i) * stride;
        if (abs(distance) > 3.0 * sigma && i != 0) continue;
        float t = distance / sigma;
        float weight = exp(-0.5 * t * t);
        total += boundedSample(sourceImage, pixel + axis * distance) * weight;
        sum += weight;
    }
    return total / sum;
}

void main() {
    int op = int(data.control.x);
    float value = data.control.y;
    vec4 source = texture(sourceImage, fragTexCoord);
    vec4 result = source;
    vec3 rgb = source.rgb;
    if (op == 1) result = source * clamp(value, 0.0, 1.0);
    else if (op == 2) result.rgb = rgb * value;
    else if (op == 3) result.rgb = rgb * value + source.a * (0.5 - 0.5 * value);
    else if (op == 4) {
        float amount = clamp(value, 0.0, 1.0);
        result.rgb = rgb * (1.0 - 2.0 * amount) + source.a * amount;
    } else if (op == 5) {
        float gray = dot(rgb, vec3(0.2126, 0.7152, 0.0722));
        result.rgb = mix(rgb, vec3(gray), value);
    } else if (op == 6) {
        vec3 sepia = vec3(dot(rgb, vec3(0.393, 0.769, 0.189)),
                          dot(rgb, vec3(0.349, 0.686, 0.168)),
                          dot(rgb, vec3(0.272, 0.534, 0.131)));
        result.rgb = mix(rgb, sepia, value);
    } else if (op == 7) {
        float s = sin(value), c = cos(value);
        result.rgb = vec3(
            dot(rgb, vec3(0.213 + 0.787*c - 0.213*s, 0.715 - 0.715*c - 0.715*s, 0.072 - 0.072*c + 0.928*s)),
            dot(rgb, vec3(0.213 - 0.213*c + 0.143*s, 0.715 + 0.285*c + 0.140*s, 0.072 - 0.072*c - 0.283*s)),
            dot(rgb, vec3(0.213 - 0.213*c - 0.787*s, 0.715 - 0.715*c + 0.715*s, 0.072 + 0.928*c + 0.072*s)));
    } else if (op == 8) {
        result.rgb = vec3(
            dot(rgb, vec3(0.213 + 0.787*value, 0.715 - 0.715*value, 0.072 - 0.072*value)),
            dot(rgb, vec3(0.213 - 0.213*value, 0.715 + 0.285*value, 0.072 - 0.072*value)),
            dot(rgb, vec3(0.213 - 0.213*value, 0.715 - 0.715*value, 0.072 + 0.928*value)));
    } else if (op == 9 || op == 10) {
        vec2 pixel = fragTexCoord * vec2(textureSize(sourceImage, 0));
        result = blur(pixel, op == 9 ? vec2(1.0, 0.0) : vec2(0.0, 1.0), value);
    } else if (op == 11) {
        vec2 pixel = fragTexCoord * vec2(textureSize(auxiliaryImage, 0)) - data.control.zw;
        vec4 shadow = data.color * boundedSample(auxiliaryImage, pixel).a;
        result = source + shadow * (1.0 - source.a);
    } else if (op == 12) result = source * texture(auxiliaryImage, fragTexCoord).a;
    // Like RmlUi GL3, let the UNORM target clamp each channel independently.
    finalColor = result;
}
