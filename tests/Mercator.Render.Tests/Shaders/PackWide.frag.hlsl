// SPDX-License-Identifier: AGPL-3.0-only

cbuffer Values : register(b0, space3)
{
    float4 Rows[17];
};

float4 main(float4 tint : TEXCOORD0) : SV_Target0
{
    return tint * Rows[16];
}
