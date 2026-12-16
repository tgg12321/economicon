// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A mod's system that throws, in a world of the stand-in mod's modules (testmods/TestMod) with one more
/// module loaded beside them the way a mod is loaded: the world faults, names the system and the module by
/// the <c>pack:name</c> IDs they registered under, refuses to run on, and comes back from a snapshot taken
/// before the failure (goal.md, <i>Moddability</i>). Nothing of the engine's knows either mod, so what a
/// test sees here is what any mod's system gets.
/// </summary>
public class ModFaultTests
{
    /// <summary>The tick the extra module's system throws on, and the tick the snapshot is taken at.</summary>
    private const int FailsAt = 3;

    /// <summary>The ticks the world has run once it has gone on past the tick that broke it.</summary>
    private const int TicksAfterTheRestore = FailsAt + 1;

    [Test]
    public void Fault_OfTheModsWorldWhoseLoadedSystemThrew_NamesThatSystemAndItsModuleByTheirIds()
    {
        using var mod = TheModsWorldWithTheBreakingModule();
        mod.AdvanceTo(FailsAt);

        Assert.Throws<InvalidOperationException>(mod.World.Advance);

        var fault = mod.World.Fault!;
        Assert.Multiple(() =>
        {
            Assert.That(fault.Tick, Is.EqualTo(FailsAt));
            Assert.That(fault.Source.ToString(), Is.EqualTo(ThrowingModule.SystemId));
            Assert.That(fault.Module.ToString(), Is.EqualTo(ThrowingModule.Named));
            Assert.That(fault.ErrorMessage, Is.EqualTo(ThrowingModule.Said));
        });
    }

    /// <summary>
    /// The bug this catches: a world whose mod broke it runs the next tick on half a tick's writes, so the
    /// mod's stores go on from a state no tick of the world ever left.
    /// </summary>
    [Test]
    public void Advance_OfTheModsWorldAfterItsLoadedSystemThrew_IsRefusedNamingTheSystemThatBrokeIt()
    {
        using var mod = TheModsWorldWithTheBreakingModule();
        mod.AdvanceTo(FailsAt);
        Assert.Throws<InvalidOperationException>(mod.World.Advance);

        var refused = Assert.Throws<WorldFaultedException>(mod.World.Advance)!;

        Assert.Multiple(() =>
        {
            Assert.That(refused.RefusedCall, Is.EqualTo(nameof(World.Advance)));
            Assert.That(refused.Message, Does.Contain(ThrowingModule.SystemId).And.Contain(ThrowingModule.Named));
            Assert.That(mod.World.Tick, Is.EqualTo(FailsAt));
        });
    }

    /// <summary>
    /// The bug this catches: a restore puts the mod's stores back but leaves the world faulted, so the one
    /// thing that gets a mod's world back still cannot run it on.
    /// </summary>
    [Test]
    public void Advance_OfTheModsWorldRestoredFromBeforeItsLoadedSystemThrew_RunsTheTickOnAndWritesTheModsStores()
    {
        using var mod = TheModsWorldWithTheBreakingModule();
        mod.AdvanceTo(FailsAt);
        var beforeTheFailure = WorldSnapshot.Of(mod.World);
        Assert.Throws<InvalidOperationException>(mod.World.Advance);

        beforeTheFailure.RestoreInto(mod.World);
        mod.World.Advance();

        var floor = (TableStore)mod.World.GetStore(FloorModule.Floor);
        Assert.Multiple(() =>
        {
            Assert.That(mod.World.Fault, Is.Null);
            Assert.That(mod.World.Tick, Is.EqualTo(TicksAfterTheRestore));
            Assert.That(
                floor.Read<long>(FloorModule.WarmthColumn).ToArray(),
                Is.EqualTo(FloorModule.WarmthAfter(TicksAfterTheRestore)));
        });
    }

    // The mod's own modules with one more loaded beside them, whose system throws once on FailsAt: the
    // second run of that tick, after the restore, finishes as any tick of the mod's world does.
    private static ModWorld TheModsWorldWithTheBreakingModule() =>
        new(alsoLoading: new ThrowingModule(FailsAt));
}
