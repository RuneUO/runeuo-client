float4x4 MatrixTransform;
float2 Viewport;
float2 SourceTexel;

sampler WorldSampler : register(s0);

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
    // Keep pixel alignment identical to the default world composite.
    output.Position.x -= 0.5f / Viewport.x;
    output.Position.y += 0.5f / Viewport.y;
    output.TexCoord = input.TexCoord.xy;
    return output;
}

float ColorDistance(float4 first, float4 second)
{
    float4 delta = abs(first - second);
    return max(max(delta.r, delta.g), max(delta.b, delta.a));
}

float4 Similar(float4 distance)
{
    return 1.0f - saturate((distance - 0.045f) * 8.0f);
}

float4 Different(float4 distance)
{
    return saturate((distance - 0.17f) * 4.0f);
}

float4 PixelShader_SmoothWorld(PS_INPUT input) : COLOR0
{
    float2 horizontal = float2(SourceTexel.x, 0.0f);
    float2 vertical = float2(0.0f, SourceTexel.y);
    float2 uv = input.TexCoord;
    float4 center = tex2D(WorldSampler, uv);
    float4 left = tex2D(WorldSampler, uv - horizontal);
    float4 right = tex2D(WorldSampler, uv + horizontal);
    float4 top = tex2D(WorldSampler, uv - vertical);
    float4 bottom = tex2D(WorldSampler, uv + vertical);
    float4 topLeft = tex2D(WorldSampler, uv - horizontal - vertical);
    float4 topRight = tex2D(WorldSampler, uv + horizontal - vertical);
    float4 bottomLeft = tex2D(WorldSampler, uv - horizontal + vertical);
    float4 bottomRight = tex2D(WorldSampler, uv + horizontal + vertical);

    float4 cardinal = float4(
        ColorDistance(center, left), ColorDistance(center, right),
        ColorDistance(center, top), ColorDistance(center, bottom)
    );
    float4 diagonal = float4(
        ColorDistance(center, topLeft), ColorDistance(center, topRight),
        ColorDistance(center, bottomLeft), ColorDistance(center, bottomRight)
    );

    // A small bilateral pass reduces near-color speckle without averaging
    // across material boundaries or softening high-contrast details.
    float4 weight = 1.0f - saturate((cardinal - 0.035f) * 10.0f);
    float3 grain =
        (left.rgb - center.rgb) * weight.x + (right.rgb - center.rgb) * weight.y
        + (top.rgb - center.rgb) * weight.z + (bottom.rgb - center.rgb) * weight.w;
    float3 rgb = center.rgb + grain * (0.26f / max(1.0f, dot(weight, 1.0f)));

    // Evaluate the four orientations together (top-left, top-right,
    // bottom-left, bottom-right). A stair-step must have a contrasting
    // exterior and the center color continuing into the opposite corner.
    float4 exterior = Different(min(min(cardinal.xyxy, cardinal.zzww), diagonal));
    float4 interior = Similar(max(max(cardinal.yxyx, cardinal.wwzz), diagonal.wzyx));

    if (any(exterior * interior > 0.0f))
    {
        float4 horizontalCoherence = float4(
            ColorDistance(left, topLeft), ColorDistance(right, topRight),
            ColorDistance(left, bottomLeft), ColorDistance(right, bottomRight)
        );
        float4 verticalCoherence = float4(
            ColorDistance(top, topLeft), ColorDistance(top, topRight),
            ColorDistance(bottom, bottomLeft), ColorDistance(bottom, bottomRight)
        );
        float4 coherent = Similar(max(horizontalCoherence, verticalCoherence));
        float4 alpha = abs(float4(left.a, right.a, top.a, bottom.a) - center.a);
        float4 coverage = 1.0f - saturate(max(alpha.xyxy, alpha.zzww) * 8.0f);
        float4 corner = 0.085f * exterior * interior * coherent * coverage;

        // Preserve coverage and only feather coherent diagonals, not straight
        // contours, single-pixel line art, isolated highlights or cutouts.
        rgb += (left.rgb - center.rgb) * (corner.x + corner.z)
            + (right.rgb - center.rgb) * (corner.y + corner.w)
            + (top.rgb - center.rgb) * (corner.x + corner.y)
            + (bottom.rgb - center.rgb) * (corner.z + corner.w);
    }

    return float4(rgb, center.a);
}

technique SmoothWorldTechnique
{
    pass p0
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PixelShader_SmoothWorld();
    }
}
