// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Render;

/// <summary>
/// What lights each render pass this frame. A light belongs to the frame that gave it, so a frame begins by
/// forgetting every pass's light and a pass is given one again before the first lit mesh drawn into it.
/// </summary>
internal sealed class PassLights
{
    // All three are made once, so a frame allocates nothing.
    private readonly SceneLight[] _lights = new SceneLight[SpriteQueue.PassCount];
    private readonly SceneLightConstants[] _constants = new SceneLightConstants[SpriteQueue.PassCount];
    private readonly bool[] _given = new bool[SpriteQueue.PassCount];

    internal bool Has(RenderPass pass) => _given[(int)pass];

    /// <summary>The light the pass was given this frame, or null if it was given none.</summary>
    internal SceneLight? Of(RenderPass pass) => _given[(int)pass] ? _lights[(int)pass] : null;

    /// <summary>The same light as the lit shader's constants, zero for a pass that was given none.</summary>
    internal SceneLightConstants ConstantsOf(RenderPass pass) => Has(pass) ? _constants[(int)pass] : default;

    internal void Forget() => _given.AsSpan().Clear();

    internal void Forget(RenderPass pass) => _given[(int)pass] = false;

    /// <summary>Gives the pass the light its lit meshes are shaded by for the rest of this frame.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The light is one <see cref="SceneLight"/> refuses.</exception>
    /// <exception cref="InvalidOperationException">The pass was already given a light this frame.</exception>
    internal void Give(RenderPass pass, in SceneLight light)
    {
        light.ThrowIfItCannotLightAScene(nameof(light));
        if (_given[(int)pass])
        {
            throw new InvalidOperationException(
                $"The {pass} pass was already given this frame's light: a pass draws with one light a frame.");
        }

        _lights[(int)pass] = light;
        _constants[(int)pass] = SceneLightConstants.Of(light);
        _given[(int)pass] = true;
    }
}
