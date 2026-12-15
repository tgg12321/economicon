// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;
using TestMod.Authority;

namespace Economicon.Session.Tests;

/// <summary>
/// What a group of peers refuses before any peer has ticked: a world that runs a system of the authority
/// tier, whose results hold on one machine alone, and peers that do not run the same modules at the same
/// versions (goal.md, Done when 3).
/// </summary>
[TestFixture]
internal sealed class SessionStartCheckTests
{
    [Test]
    public void Build_AWorldRunningAnAuthorityTierSystem_RefusesTheGroupNamingTheSystem()
    {
        using var ordering = new WorldHost();
        using var other = new WorldHost();
        var setup = Setup(
            [ordering.Build(new ClimateModule()), other.Build(new ClimateModule())],
            [[new ClimateModule()], [new ClimateModule()]]);

        var refused = Assert.Throws<SessionStartRefusedException>(() => setup.Build());
        Assert.That(refused!.Message, Does.Contain("authority:warming").And.Contains("tier A"));
    }

    private static PeerGroupBuilder Setup(IReadOnlyList<World> worlds, IReadOnlyList<IReadOnlyList<IModule>> modules) =>
        new(worlds)
        {
            SlotCount = worlds.Count,
            TurnDelay = 2,
            CommandTypes = [],
            Modules = modules,
        };
}
