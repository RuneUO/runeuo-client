#define NONE 0
#define HUED 1
#define PARTIAL_HUED 2
#define HUE_TEXT_NO_BLACK 3
#define HUE_TEXT 4
#define LAND 5
#define LAND_COLOR 6
#define SPECTRAL 7
#define SHADOW 8
#define LIGHTS 9
#define EFFECT_HUED 10
#define GUMP 20

const static float3 LIGHT_DIRECTION = float3(0.0f, 1.0f, 1.0f);

const static float HUE_ROWS = 1024;
const static float HUE_COLUMNS = 16;
const static float HUE_WIDTH = 32;
const static float HUES_PER_TEXTURE = HUE_ROWS * HUE_COLUMNS;

float4x4 MatrixTransform;
float4x4 WorldMatrix;
float2 Viewport;
float Brightlight;
float CircleOfTransparencyRadius;
// xy: projected map offset (before zoom), z: seconds (wraps at 4096), w: enabled.
float4 WaterAnimation;

sampler DrawSampler : register(s0);
sampler HueSampler0 : register(s1);
sampler HueSampler1 : register(s2);

struct VS_INPUT
{
	float4 Position : POSITION0;
	float3 Normal	: NORMAL0;
	float3 TexCoord : TEXCOORD0;
	float3 Hue		: TEXCOORD1;
};

struct PS_INPUT
{
	float4 Position : POSITION0;
	float3 TexCoord : TEXCOORD0;
	float3 Normal	: TEXCOORD1;
	float3 Hue		: TEXCOORD2;
	float3 PixelPos : TEXCOORD3;
	float2 WaterPos : TEXCOORD4;
};

float3 get_rgb(float gray, float hue)
{
    float halfPixelX = (1.0f / (HUE_COLUMNS * HUE_WIDTH)) * 0.5f;
    float hueColumnWidth = 1.0f / HUE_COLUMNS;
    float hueStart = frac(hue / HUE_COLUMNS);
    
    float xPos = hueStart + gray / HUE_COLUMNS;
    xPos = clamp(xPos, hueStart + halfPixelX, hueStart + hueColumnWidth - halfPixelX);
    float yPos = (hue % HUES_PER_TEXTURE) / (HUES_PER_TEXTURE - 1);
    return tex2D(HueSampler0, float2(xPos, yPos)).rgb;
}

float get_light(float3 norm)
{
	float3 light = normalize(LIGHT_DIRECTION);
	float3 normal = normalize(norm);
	float base = (max(dot(normal, light), 0.0f) / 2.0f) + 0.5f;

	// At 45 degrees (the angle the flat tiles are lit at) it must come out
	// to (cos(45) / 2) + 0.5 or 0.85355339...
	return base + ((Brightlight * (base - 0.85355339f)) - (base - 0.85355339f));
}

float3 get_colored_light(float shader, float gray)
{
	float2 texcoord = float2(gray, (shader - 0.5) / 63);

	return tex2D(HueSampler1, texcoord).rgb;
}

// Value noise (x) and its gradient (yz). It repeats every 256 cells, so a layer that
// drifts in multiples of 1/16 cell per second is seamless when the clock wraps.
float3 sea_noise(float2 p)
{
	float2 cell = floor(p);
	float2 f = p - cell;
	float4 corner = cell.xyxy + float4(0.0f, 0.0f, 1.0f, 1.0f);
	// The half cell absorbs the rounding of 1/256 in the shaders FNA writes for OpenGL.
	corner -= 256.0f * floor((corner + 0.5f) / 256.0f);

	float4 x = frac(corner.xzxz * 0.1031f);
	float4 y = frac(corner.yyww * 0.1031f);
	float4 mixed = x * (x + 2.0f * y + 66.66f) + 33.33f * y;
	float4 h = frac((x + y + 2.0f * mixed) * (x + mixed));

	float2 blend = f * f * (3.0f - 2.0f * f);
	float2 slope = 6.0f * f * (1.0f - f);
	float3 k = float3(h.y - h.x, h.z - h.x, h.x - h.y - h.z + h.w);

	return float3(
		h.x + k.x * blend.x + k.y * blend.y + k.z * blend.x * blend.y,
		slope * (k.xy + k.z * blend.yx)
	);
}

float3 apply_sea(float4 color, float2 pos, float time)
{
	// Only water-coloured texels: stone, sand and painted foam share some wet tiles.
	float water = saturate((max(color.g, color.b) - color.r) * 8.0f);

	// Slow, wide gusts bend the wave fronts and decide where the sea is rough.
	float3 gust = sea_noise(float2(dot(pos, float2(0.0031f, 0.0012f)), dot(pos, float2(-0.0016f, 0.0052f))) + time * float2(0.0625f, -0.0625f));
	float2 bend = (gust.xy - 0.5f) * float2(1.6f, 1.1f);

	// x runs along the wave fronts and y across them.
	float3 swell = sea_noise(float2(dot(pos, float2(0.0072f, 0.0030f)), dot(pos, float2(-0.0088f, 0.0236f))) + bend + time * float2(0.0625f, -0.5f));
	float3 chop = sea_noise(float2(dot(pos, float2(0.0236f, -0.0075f)), dot(pos, float2(0.0160f, 0.0610f))) - bend + swell.x * 0.9f + time * float2(-0.125f, -0.625f));
	float3 ripple = sea_noise(float2(dot(pos, float2(0.0530f, 0.0260f)), dot(pos, float2(-0.0480f, 0.1320f))) + chop.x * 1.1f + time * float2(0.25f, -0.875f));

	float rough = smoothstep(0.30f, 0.75f, gust.x);
	float height = swell.x * 0.50f + chop.x * 0.32f + ripple.x * 0.18f;
	float light = swell.z * 0.09f + chop.z * 0.10f + ripple.z * 0.07f;

	// Flatten the tile art, whose pattern repeats every tile.
	float luma = dot(color.rgb, float3(0.299f, 0.587f, 0.114f));
	float3 body = color.rgb * lerp(1.0f, clamp(0.26f * color.a / max(luma, 0.01f), 0.85f, 1.35f), 0.6f);

	// Thin broken lines on the leading face of the chop, brightest on top of a swell.
	// Green water (swamps) only gets the light, not the foam.
	float fold = (1.0f - abs(2.0f * chop.x - 1.0f)) * smoothstep(-0.50f, 0.50f, chop.z);
	float top = smoothstep(0.35f, 0.75f, swell.x) * saturate((color.b - color.r) * 8.0f);
	float crest = smoothstep(0.55f, 1.0f, fold) * (0.20f + 0.80f * top);
	float foam = smoothstep(0.80f, 1.0f, fold) * top * rough * smoothstep(0.40f, 0.70f, ripple.x);

	float3 sea = body * (0.68f + 0.50f * height + light * (0.6f + 0.5f * rough));
	sea += float3(0.03f, 0.09f, 0.11f) * crest * color.a;
	sea = lerp(sea, float3(0.66f, 0.78f, 0.84f) * color.a, foam * 0.55f);

	return lerp(color.rgb, saturate(sea), water);
}

PS_INPUT VertexShaderFunction(VS_INPUT IN)
{
	PS_INPUT OUT;
	
	float4 cameraPosition = mul(IN.Position, WorldMatrix);
	OUT.Position = mul(cameraPosition, MatrixTransform);
	OUT.WaterPos = cameraPosition.xy + WaterAnimation.xy;
	
	OUT.Position.x -= 0.5 / Viewport.x;
	OUT.Position.y += 0.5 / Viewport.y;

	OUT.TexCoord = IN.TexCoord;
	OUT.Normal = IN.Normal;
	OUT.Hue = IN.Hue;
	OUT.PixelPos = OUT.Position.xyz;

	return OUT;
}

float4 PixelShader_Hue(PS_INPUT IN) : COLOR0
{	
	float4 color = tex2D(DrawSampler, IN.TexCoord.xy);
		
	if (color.a == 0.0f)
		discard;

	int mode = int(IN.Hue.y);
	float alpha = IN.Hue.z;

	bool useTrans = false;
	if (alpha > 1.0f)
	{
		useTrans = true;
		alpha -= 1.0f;
	}

	if (alpha == 0.0f)
		discard;

	float hue = IN.Hue.x;

	if (mode >= GUMP)
	{
		mode -= GUMP;

		if (color.r < 0.02f)
		{
			hue = 0;
		}
	}

	if (mode == HUED || (mode == PARTIAL_HUED && color.r == color.g && color.r == color.b))
	{
		color.rgb = get_rgb(color.r, hue);
	}
	else if (mode == HUE_TEXT_NO_BLACK)
	{
		if (color.r > 0.04f || color.g > 0.04f || color.b > 0.04f)
		{
			color.rgb = get_rgb(1.0f, hue);
		}
	}
	else if (mode == HUE_TEXT)
	{
		// 31 is max red, so this is just selecting the color of the darkest pixel in the hue
		color.rgb = get_rgb(1.0f, hue);
	}
	else if (mode == LAND)
	{
		color.rgb *= get_light(IN.Normal);
	}
	else if (mode == LAND_COLOR)
	{
		color.rgb = get_rgb(color.r, hue) * get_light(IN.Normal);
	}
	else if (mode == SPECTRAL)
	{
		alpha = 1.0f - (color.r * 1.5f);
		color.r = 0;
		color.g = 0;
		color.b = 0;
	}
	else if (mode == SHADOW)
	{
		alpha = 0.4f;
		color.r = 0;
		color.g = 0;
		color.b = 0;
	}
	else if (mode == LIGHTS)
	{
		color.rgb = get_colored_light(IN.Hue.x - 1, color.r);
	}
	else if (mode == EFFECT_HUED)
	{
		color.rgb = get_rgb(color.g, hue);
	}

	if (useTrans && CircleOfTransparencyRadius > 0)
	{
		float2 pixelDist = IN.PixelPos.xy * Viewport * 0.5;
		float ratio = length(pixelDist) / CircleOfTransparencyRadius;

		if (ratio < 0.85f)
			discard;

		if (ratio < 1.0f)
		{
			float t = (ratio - 0.85f) / 0.15f;
			alpha *= t * t * t;

			if (alpha < 0.02f)
				discard;
		}
	}

    // Never move the geometry or sample outside the atlas entry, so shores and
    // transparent edges stay put. Preserve explicit hues (selection, out-of-range
    // and death/greyscale).
    if (WaterAnimation.w > 0.5f && IN.TexCoord.z > 0.5f && (mode == NONE || mode == LAND))
    {
        color.rgb = apply_sea(color, IN.WaterPos, WaterAnimation.z);
    }

	return color * alpha;
}

technique HueTechnique
{
	pass p0
	{
		VertexShader = compile vs_3_0 VertexShaderFunction();
		PixelShader = compile ps_3_0 PixelShader_Hue();
	}
}

