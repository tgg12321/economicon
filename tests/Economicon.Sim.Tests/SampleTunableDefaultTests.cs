// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The engine's own tunable, read from the sample base pack the way a game reads its balance numbers: the
/// autosave module names a fill step in its code, the pack writes one beside its world settings, and the
/// world runs on the pack's (goal.md, T5). The other half of the pair - the same pack with a mod over it -
/// is in a file of the mod's own, which this one may not name.
/// </summary>
public class SampleTunableDefaultTests
{
    /// <summary>What the pack's def gives the fill step, where the module's code names 7.</summary>
    private const long ThePacksFillStep = 11;

    /// <summary>The row the autosave module's one tunable holds, the only one of this world.</summary>
    private const int FillStepRow = 0;

    /// <summary>A grid small enough to fill in a fast test; the fill is the same at any size.</summary>
    private static AutosaveLoadModule SmallGrid => new(gridWidth: 4, gridHeight: 4);

    // The bug this catches: the engine's own balance numbers staying in C# while only a game's own modules
    // could be modded, which is the base-game-is-the-first-mod rule broken in the engine itself.
    [Test]
    public void Build_AWorldHandedTheSampleBasePack_StartsTheFillStepAtThePacksValue()
    {
        using var host = new WorldHost { Defs = SampleContent.Loaded() };
        var module = SmallGrid;

        var world = host.Build([module]);

        Assert.Multiple(() =>
        {
            Assert.That(world.GetTunable(FillStepRow).Value, Is.EqualTo(ThePacksFillStep));
            Assert.That(
                module.Grid.Read<long>(0)[1], Is.EqualTo(ThePacksFillStep),
                "the fill the module ran while it registered, which walks the grid by the step it read");
        });
    }
}
