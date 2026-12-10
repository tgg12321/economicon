// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// One pass of the frame's fixed sequence (design section 10). Every frame runs them in the order they are
/// declared here, whatever order the work was given in.
/// </summary>
public enum RenderPass
{
    /// <summary>
    /// Where shadow casters are drawn. It runs and draws nothing: nothing casts a shadow until meshes and
    /// lights exist, so it takes no sprite.
    /// </summary>
    Shadows,

    /// <summary>The world, drawn through the scene's camera.</summary>
    Scene,

    /// <summary>What is drawn over the world and moves with it, such as selections and markers.</summary>
    Overlays,

    /// <summary>The interface, which does not move with the world.</summary>
    Ui,
}
