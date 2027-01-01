// SPDX-License-Identifier: AGPL-3.0-only

cbuffer Material : register(b0, space3)
{
    float4 Colour;
};

// The pass's own light, in a buffer of its own because it changes once a frame where the material above
// changes once a draw (progress.md, T4).
cbuffer Light : register(b1, space3)
{
    float4 SunColour;
    float4 AmbientColour;
    float4 ToTheSun;
};

float4 main(float4 tint : TEXCOORD0, float3 normal : TEXCOORD1, float glow : TEXCOORD2) : SV_Target0
{
    // Interpolating the corners' normals leaves a vector of any length, and a scaled instance scales it too.
    float3 facing = normalize(normal);

    // Clamped, so the sun, the ambient and the cell's own glow together never brighten a surface past its own
    // premultiplied colour, whose channels are at most its alpha, unless the glow alone does. The glow is added
    // after the shading, so a cell that lights itself shows its colour on the night side.
    float3 light = min(
        AmbientColour.rgb + (SunColour.rgb * saturate(dot(facing, ToTheSun.xyz))) + glow, max(glow, 1));
    float4 surface = tint * Colour;
    return float4(surface.rgb * light, surface.a);
}
