// SPDX-License-Identifier: AGPL-3.0-only

// SDL_gpu keeps a fragment shader's textures and samplers in register space 2.
Texture2D<float4> Texture : register(t0, space2);
SamplerState Sampler : register(s0, space2);

float4 main(float2 texCoord : TEXCOORD0) : SV_Target0
{
    return Texture.Sample(Sampler, texCoord);
}
