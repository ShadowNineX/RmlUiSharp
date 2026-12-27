namespace RmlUiSharp.Direct3D12;

public sealed partial class Direct3D12Renderer
{
    // RmlUi 6.3 GL3 filter matrices, operating on premultiplied RGBA.
    private const string LayerShader = """
        cbuffer Filter : register(b0) { float4 control; float4 tint; float4 bounds; };
        Texture2D sourceImage : register(t0);
        Texture2D auxiliaryImage : register(t1);
        SamplerState imageSampler : register(s0);
        struct Vertex { float4 position : SV_Position; float2 uv : TEXCOORD; };
        Vertex VS(uint id : SV_VertexID) {
            Vertex v; float2 p = float2((id << 1) & 2, id & 2);
            v.uv = p; v.position = float4(p.x * 2 - 1, 1 - p.y * 2, 0, 1); return v;
        }
        float4 texel(Texture2D image, int2 p) {
            uint w, h; image.GetDimensions(w, h);
            if (p.x < 0 || p.y < 0 || p.x >= int(w) || p.y >= int(h) ||
                p.x < bounds.x || p.y < bounds.y || p.x >= bounds.z || p.y >= bounds.w) return 0;
            return image.Load(int3(p, 0));
        }
        float4 bounded(Texture2D image, float2 p) {
            uint w, h; image.GetDimensions(w, h);
            if (p.x < -0.5 || p.y < -0.5 || p.x > float(w) + 0.5 || p.y > float(h) + 0.5) return 0;
            p -= 0.5; int2 b = int2(floor(p)); float2 f = frac(p);
            return lerp(lerp(texel(image, b), texel(image, b + int2(1, 0)), f.x),
                        lerp(texel(image, b + int2(0, 1)), texel(image, b + int2(1, 1)), f.x), f.y);
        }
        float4 gaussian(float2 pixel, float2 axis, float sigma) {
            uint w, h; sourceImage.GetDimensions(w, h);
            sigma = min(max(sigma, 0), 2.0 * max(w, h));
            if (sigma < 0.001) return bounded(sourceImage, pixel);
            float stride = max(1.0, ceil(3 * sigma / 12)); float4 sum = 0; float weightSum = 0;
            [loop] for (int i = -12; i <= 12; ++i) {
                float d = i * stride; if (abs(d) > 3 * sigma && i != 0) continue;
                float x = d / sigma; float weight = exp(-0.5 * x * x);
                sum += bounded(sourceImage, pixel + axis * d) * weight; weightSum += weight;
            }
            return sum / weightSum;
        }
        float4 PS(Vertex v) : SV_Target {
            int op = int(control.x); float x = control.y;
            uint sourceW, sourceH; sourceImage.GetDimensions(sourceW, sourceH);
            float4 source = bounded(sourceImage, v.uv * float2(sourceW, sourceH)), result = source; float3 rgb = source.rgb;
            if (op == 1) result = source * saturate(x);
            else if (op == 2) result.rgb = rgb * x;
            else if (op == 3) result.rgb = rgb * x + source.a * (0.5 - 0.5*x);
            else if (op == 4) { x = saturate(x); result.rgb = rgb * (1 - 2*x) + source.a*x; }
            else if (op == 5) result.rgb = lerp(rgb, dot(rgb, float3(.2126,.7152,.0722)).xxx, x);
            else if (op == 6) result.rgb = lerp(rgb, float3(dot(rgb,float3(.393,.769,.189)), dot(rgb,float3(.349,.686,.168)), dot(rgb,float3(.272,.534,.131))), x);
            else if (op == 7) {
                float s = sin(x), c = cos(x);
                result.rgb = float3(dot(rgb,float3(.213+.787*c-.213*s,.715-.715*c-.715*s,.072-.072*c+.928*s)),
                    dot(rgb,float3(.213-.213*c+.143*s,.715+.285*c+.140*s,.072-.072*c-.283*s)),
                    dot(rgb,float3(.213-.213*c-.787*s,.715-.715*c+.715*s,.072+.928*c+.072*s)));
            } else if (op == 8) result.rgb = float3(dot(rgb,float3(.213+.787*x,.715-.715*x,.072-.072*x)),
                    dot(rgb,float3(.213-.213*x,.715+.285*x,.072-.072*x)), dot(rgb,float3(.213-.213*x,.715-.715*x,.072+.928*x)));
            else if (op == 9 || op == 10) { uint w,h; sourceImage.GetDimensions(w,h); result = gaussian(v.uv * float2(w,h), op == 9 ? float2(1,0) : float2(0,1), x); }
            else if (op == 11) { uint w,h; auxiliaryImage.GetDimensions(w,h); float4 shadow = tint * bounded(auxiliaryImage, v.uv * float2(w,h) - control.zw).a; result = source + shadow * (1-source.a); }
            else if (op == 12) result = source * auxiliaryImage.Sample(imageSampler, v.uv).a;
            return result;
        }
        """;
}
