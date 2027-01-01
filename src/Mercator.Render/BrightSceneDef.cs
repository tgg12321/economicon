// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Render;

/// <summary>Pack fields of a <see cref="BrightScene"/>.</summary>
public sealed class BrightSceneDef
{
    /// <inheritdoc cref="BrightScene.Exposure"/>
    public required Fixed64 Exposure { get; init; }

    /// <inheritdoc cref="BrightScene.BloomThreshold"/>
    public required Fixed64 BloomThreshold { get; init; }

    /// <inheritdoc cref="BrightScene.BloomStrength"/>
    public required Fixed64 BloomStrength { get; init; }

    /// <inheritdoc cref="BrightScene.BloomWidth"/>
    public required Fixed64 BloomWidth { get; init; }

    /// <inheritdoc cref="BrightScene.CoarseBloom"/>
    public required bool CoarseBloom { get; init; }
}
