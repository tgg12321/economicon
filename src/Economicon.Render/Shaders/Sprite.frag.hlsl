// SPDX-License-Identifier: AGPL-3.0-only

// SDL_gpu keeps a fragment shader's textures and samplers in register space 2 (SDL_gpu.h, SDL_CreateGPUShader).
Texture2D<float4> Texture : register(t0, space2);
SamplerState Sampler : register(s0, space2);

// Both the texel and the tint are premultiplied, so their product is premultiplied too and the pipeline's
// blending (source + destination * (1 - source alpha)) composes it right (work/m4-render-core/progress.md, T3).
float4 main(float2 texCoord : TEXCOORD0, float4 tint : TEXCOORD1) : SV_Target0
{
    return Texture.Sample(Sampler, texCoord) * tint;
}
