// SPDX-License-Identifier: AGPL-3.0-only

Texture2D<float4> Texture : register(t0, space2);
SamplerState Sampler : register(s0, space2);

cbuffer Material : register(b0, space3)
{
    float4 Colour;
};

float4 main(float4 tint : TEXCOORD0, float2 uv : TEXCOORD1) : SV_Target0
{
    return Texture.Sample(Sampler, uv) * tint * Colour;
}
