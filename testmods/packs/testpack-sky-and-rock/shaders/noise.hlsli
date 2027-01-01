// SPDX-License-Identifier: AGPL-3.0-only

static const uint3 Spread = uint3(0x8da6b343u, 0xd8163841u, 0xcb1ab31fu);

uint4 Mixed(uint4 bits)
{
    bits = (bits ^ (bits >> 15)) * 0x2c1b3c6du;
    return bits ^ (bits >> 14);
}

// Three numbers from 0 to 1 that always belong to this cell.
float3 Random(int3 cell)
{
    uint3 spread = asuint(cell) * Spread;
    uint bits = Mixed((spread.x ^ spread.y ^ spread.z).xxxx).x;
    return float3((bits >> uint3(0, 11, 22)) & uint3(2047, 2047, 1023)) / float3(2047, 2047, 1023);
}

// The pull of four corners of a cell on a point that lies this far from each.
float4 Pull(uint4 corners, float4 x, float4 y, float z)
{
    uint4 bits = Mixed(corners);
    float4 sum = (float4(bits & 1023) - 511.5) * x;
    sum += (float4((bits >> 10) & 1023) - 511.5) * y;
    sum += (float4(bits >> 22) - 511.5) * z;
    return sum / 511.5;
}

// Smooth noise from about -0.7 to 0.7, one bump to each step of 1.
float Noise(float3 at)
{
    float3 whole = floor(at);
    float3 within = at - whole;
    float3 share = within * within * within * ((within * ((within * 6) - 15)) + 10);
    uint3 low = asuint(int3(whole)) * Spread;
    uint3 high = low + Spread;
    uint4 sides = uint4(low.x, high.x, low.x, high.x) ^ uint4(low.yy, high.yy);
    float4 x = within.x - float4(0, 1, 0, 1);
    float4 y = within.y - float4(0, 0, 1, 1);
    float4 near = lerp(Pull(sides ^ low.z, x, y, within.z), Pull(sides ^ high.z, x, y, within.z - 1), share.z);
    float2 row = lerp(near.xy, near.zw, share.y);
    return lerp(row.x, row.y, share.x);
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
