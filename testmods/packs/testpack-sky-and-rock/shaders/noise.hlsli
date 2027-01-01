// SPDX-License-Identifier: AGPL-3.0-only

float3 Random(int3 cell)
{
    uint3 mixed = (asuint(cell) * 1664525u) + 1013904223u;
    mixed.x += mixed.y * mixed.z;
    mixed.y += mixed.z * mixed.x;
    mixed.z += mixed.x * mixed.y;
    mixed ^= mixed >> 16;
    mixed.x += mixed.y * mixed.z;
    mixed.y += mixed.z * mixed.x;
    mixed.z += mixed.x * mixed.y;
    return float3(mixed >> 8) / 16777216.0;
}

float Slope(int3 cell, float3 within, int3 corner)
{
    return dot((Random(cell + corner) * 2) - 1, within - corner);
}

// Smooth noise from about -0.7 to 0.7, one bump to each step of 1.
float Noise(float3 at)
{
    float3 whole = floor(at);
    int3 cell = int3(whole);
    float3 within = at - whole;
    float3 share = within * within * within * ((within * ((within * 6) - 15)) + 10);
    float4 ends = lerp(
        float4(Slope(cell, within, int3(0, 0, 0)), Slope(cell, within, int3(0, 1, 0)),
            Slope(cell, within, int3(0, 0, 1)), Slope(cell, within, int3(0, 1, 1))),
        float4(Slope(cell, within, int3(1, 0, 0)), Slope(cell, within, int3(1, 1, 0)),
            Slope(cell, within, int3(1, 0, 1)), Slope(cell, within, int3(1, 1, 1))),
        share.x);
    float2 sides = lerp(ends.xz, ends.yw, share.y);
    return lerp(sides.x, sides.y, share.z);
}

float Layers(float3 at, int count)
{
    float sum = 0;
    float strength = 0.6;
    for (int layer = 0; layer < count; layer++)
    {
        sum += strength * Noise(at);
        at = (at.yzx * 2.03) + 17.3;
        strength *= 0.5;
    }

    return sum;
}
