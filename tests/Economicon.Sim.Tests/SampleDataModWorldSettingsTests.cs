// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// Why the engine's own numbers for a world are a def of a pack at all: a mod patches that def and the world
/// runs on what the mod left, with the host and the engine knowing nothing about it (goal.md, T4). The other
/// half of the pair - the base pack on its own giving what the pack wrote - is in
/// <see cref="WorldSettingsContentTests"/>, which may not name a mod.
/// </summary>
public class SampleDataModWorldSettingsTests
{
    /// <summary>What the mod's patch leaves the chunk size at, where the pack alone writes 64.</summary>
    private const int ThePatchedChunkSize = 128;

    /// <summary>
    /// Where the mod's files are read from: it carries no code, so they are copied beside these tests rather
    /// than arriving through a project reference the way the pack it changes does.
    /// </summary>
    private static string Folder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    // The bug this catches: a world reading the engine's settings off the first pack that wrote them, so a
    // mod's patch of them is loaded, resolved, and then never reaches the world that was built after it.
    [Test]
    public void Build_AWorldHandedTheBasePackAndThenTheMod_RunsOnTheChunkSizeTheModPatchedIn()
    {
        using var host = WorldSettingsContentTests.Host(SampleContent.Of(BasePack.Folder, Folder));

        var world = host.Builder(WorldSettingsContentTests.OneModule).Build();

        Assert.That(world.ChunkSize, Is.EqualTo(ThePatchedChunkSize));
    }
}
