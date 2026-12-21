// SPDX-License-Identifier: AGPL-3.0-only

cbuffer Material : register(b0, space3)
{
    float4 Colour;
};

float4 main(float4 tint : TEXCOORD0) : SV_Target0
{
    return tint * Colour;
}
