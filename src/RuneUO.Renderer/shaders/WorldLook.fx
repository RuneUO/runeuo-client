float4x4 MatrixTransform;
float2 SourceTexel;
float2 GrainOffset;
float AmbientLight;

sampler SceneSampler : register(s0);
// Slots 1 and 2 hold the hue tables for the whole session.
sampler GlowSampler : register(s4);
sampler LightSampler : register(s5);

struct VS_INPUT
{
    float4 Position : POSITION0;
    float3 TexCoord : TEXCOORD0;
};

struct PS_INPUT
{
    float4 Position : POSITION0;
    float2 TexCoord : TEXCOORD0;
};

PS_INPUT VertexShaderFunction(VS_INPUT input)
{
    PS_INPUT output;
    output.Position = mul(input.Position, MatrixTransform);
    output.TexCoord = input.TexCoord.xy;
    return output;
}

float3 Scene(float2 uv)
{
    return tex2D(SceneSampler, uv).rgb;
}

float3 Saturation(float3 color, float amount)
{
    return lerp(dot(color, float3(0.299f, 0.587f, 0.114f)).xxx, color, amount);
}

float3 Glow(float2 uv, float threshold)
{
    float3 glow = tex2D(GlowSampler, uv).rgb;
    return glow * smoothstep(threshold, threshold + 0.35f, max(glow.r, max(glow.g, glow.b)));
}

// Light added by lamps and torches on top of the ambient level, 0 to 1.
float LampLight(float2 uv)
{
    float3 light = tex2D(LightSampler, uv).rgb;
    return saturate((max(light.r, max(light.g, light.b)) - AmbientLight) / (1.001f - AmbientLight));
}

float Vignette(float2 uv, float inner, float outer)
{
    return 1.0f - smoothstep(inner, outer, length((uv - 0.5f) * float2(1.0f, 0.85f)));
}

float Grain(float2 pixel)
{
    float3 p = frac(pixel.xyx * 0.1031f);
    p += dot(p, p.yzx + 33.33f);
    return frac((p.x + p.y) * p.z) - 0.5f;
}

float3 Filmic(float3 x)
{
    return saturate((x * (2.51f * x + 0.03f)) / (x * (2.43f * x + 0.59f) + 0.14f));
}

// Contrast adaptive: already crisp pixels are sharpened less.
float3 Sharpen(float2 uv, float amount)
{
    float3 center = Scene(uv);
    float3 top = Scene(uv - float2(0.0f, SourceTexel.y));
    float3 bottom = Scene(uv + float2(0.0f, SourceTexel.y));
    float3 left = Scene(uv - float2(SourceTexel.x, 0.0f));
    float3 right = Scene(uv + float2(SourceTexel.x, 0.0f));
    float3 low = min(center, min(min(top, bottom), min(left, right)));
    float3 high = max(center, max(max(top, bottom), max(left, right)));
    float3 weight = -amount * sqrt(saturate(min(low, 1.0f - high) / max(high, 0.001f)));
    return saturate((center + (top + bottom + left + right) * weight) / (1.0f + 4.0f * weight));
}

// Averages a 4x4 block with four bilinear taps.
float4 PixelShader_Downsample(PS_INPUT input) : COLOR0
{
    float2 uv = input.TexCoord;
    float3 color = Scene(uv + SourceTexel * float2(-1.0f, -1.0f)) + Scene(uv + SourceTexel * float2(1.0f, -1.0f))
        + Scene(uv + SourceTexel * float2(-1.0f, 1.0f)) + Scene(uv + SourceTexel * float2(1.0f, 1.0f));
    return float4(color * 0.25f, 1.0f);
}

float4 Blur(float2 uv, float2 direction)
{
    float3 color = Scene(uv) * 0.1964f;
    color += (Scene(uv + direction * 1.4118f) + Scene(uv - direction * 1.4118f)) * 0.2969f;
    color += (Scene(uv + direction * 3.2941f) + Scene(uv - direction * 3.2941f)) * 0.0945f;
    color += (Scene(uv + direction * 5.1765f) + Scene(uv - direction * 5.1765f)) * 0.0104f;
    return float4(color, 1.0f);
}

float4 PixelShader_BlurHorizontal(PS_INPUT input) : COLOR0
{
    return Blur(input.TexCoord, float2(SourceTexel.x * 1.28f, 0.0f));
}

float4 PixelShader_BlurVertical(PS_INPUT input) : COLOR0
{
    return Blur(input.TexCoord, float2(0.0f, SourceTexel.y * 1.28f));
}

float4 PixelShader_Cinematic(PS_INPUT input) : COLOR0
{
    float2 uv = input.TexCoord;
    float3 color = Scene(uv) + (Glow(uv, 0.25f) + LampLight(uv) * float3(0.16f, 0.09f, 0.03f)) * 0.60f;
    float brightness = dot(color, float3(0.299f, 0.587f, 0.114f));

    // Cold shadows, warm highlights.
    color = Filmic(color * 0.92f);
    color *= lerp(float3(0.80f, 1.02f, 1.18f), float3(1.12f, 1.00f, 0.84f), smoothstep(0.10f, 0.60f, brightness));
    color = Saturation(color, 0.94f);
    return float4(saturate(color) * lerp(0.45f, 1.0f, Vignette(uv, 0.28f, 0.72f)), 1.0f);
}

float4 PixelShader_DarkFantasy(PS_INPUT input) : COLOR0
{
    float2 uv = input.TexCoord;
    float3 color = Sharpen(uv, 0.08f);

    // Only warm tones keep their color.
    float warm = saturate((color.r - color.b) * 2.2f - 0.35f);
    color = Saturation(color, lerp(0.28f, 1.15f, warm)) * lerp(float3(0.88f, 0.96f, 1.06f), 1.0f, warm);
    color = pow(saturate(color), 0.72f);
    color = color * color * (3.0f - 2.0f * color) * 0.95f + Glow(uv, 0.36f) * 0.45f;
    color += Grain(floor(uv / SourceTexel) + GrainOffset) * 0.05f;
    return float4(saturate(color) * lerp(0.35f, 1.0f, Vignette(uv, 0.22f, 0.74f)), 1.0f);
}

float4 PixelShader_CrispHD(PS_INPUT input) : COLOR0
{
    float2 uv = input.TexCoord;
    float3 color = Sharpen(uv, 0.10f);
    color += (color - tex2D(GlowSampler, uv).rgb) * 0.18f;
    color = pow(saturate(color), 0.86f);

    // Muted colors gain more than vivid ones.
    float vividness = max(color.r, max(color.g, color.b)) - min(color.r, min(color.g, color.b));
    return float4(saturate(Saturation(color, 1.40f - 0.40f * vividness)), 1.0f);
}

#define WORLD_LOOK_TECHNIQUE(name) \
    technique name \
    { \
        pass p0 \
        { \
            VertexShader = compile vs_3_0 VertexShaderFunction(); \
            PixelShader = compile ps_3_0 PixelShader_##name(); \
        } \
    }

WORLD_LOOK_TECHNIQUE(Downsample)
WORLD_LOOK_TECHNIQUE(BlurHorizontal)
WORLD_LOOK_TECHNIQUE(BlurVertical)
WORLD_LOOK_TECHNIQUE(Cinematic)
WORLD_LOOK_TECHNIQUE(DarkFantasy)
WORLD_LOOK_TECHNIQUE(CrispHD)
