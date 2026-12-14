// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// Why a tunable's starting value is a def at all: a mod patches that def and the world starts the engine's
/// own fill step at what the mod left, with the host and the autosave module knowing nothing about it
/// (goal.md, T5). The base pack on its own is in <see cref="SampleTunableDefaultTests"/>, which may not name
/// a mod.
/// </summary>
public class SampleDataModTunableDefaultTests
{
    /// <summary>What the mod's patch leaves the fill step at, where the pack alone writes 11.</summary>
    private const long ThePatchedFillStep = 23;

    /// <summary>The row the autosave module's one tunable holds.</summary>
    private const int FillStepRow = 0;

    /// <summary>
    /// Where the mod's files are read from: it carries no code, so they are copied beside these tests rather
    /// than arriving through a project reference the way the pack it changes does.
    /// </summary>
    private static string Folder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    // The bug this catches: a tunable default read off the first pack that wrote one, so a mod's patch of it
    // is loaded and resolved and then never reaches the world built after it.
    [Test]
    public void Build_AWorldHandedTheBasePackAndThenTheMod_StartsTheFillStepAtTheValueTheModPatchedIn()
    {
        using var host = new WorldHost { Defs = SampleContent.Of(BasePack.Folder, Folder) };

        var world = host.Build([new AutosaveLoadModule(gridWidth: 4, gridHeight: 4)]);

        Assert.That(world.GetTunable(FillStepRow).Value, Is.EqualTo(ThePatchedFillStep));
    }
}
