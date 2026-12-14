// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Where a tunable's starting value comes from: a module names one in its own code, and a def of the loaded
/// packs stands in its place, so a mod changes a game's balance numbers without touching its code
/// (goal.md, T5). A default a pack gives is in place before the module that registered the tunable returns,
/// so the module reads the pack's value for its own setting-up too.
/// </summary>
public class TunableDefaultContentTests
{
    /// <summary>The rows of the tunables module's two tunables, which are in ordinal ID order.</summary>
    private const int RateRow = 0;

    private const int ShareRow = 1;

    /// <summary>What the pack gives the rate, which is not the 2 the module registered.</summary>
    private const long PacksRate = 7;

    // The bug this catches: a world running on the number the module's code names however a pack is modded,
    // so a game's balance lives in C# and a modder cannot reach it.
    [Test]
    public void Build_AWorldWhosePackGivesAWholeTunablesDefault_StartsItAtThePacksValueAndNotTheModulesOwn()
    {
        using var pack = TunableDefaultsPack.GivingWhole((TunablesModule.Rate, PacksRate));
        using var host = new WorldHost { Defs = pack.Loaded() };
        var module = new TunablesModule(withASystem: false);

        var world = host.Build([module]);

        Assert.Multiple(() =>
        {
            Assert.That(world.GetTunable(RateRow).Value, Is.EqualTo(PacksRate));
            Assert.That(
                module.RateOfTheWorld!.Default, Is.EqualTo(PacksRate),
                "the value the module itself reads while it registers, which it may set its stores up from");
        });
    }

    // The bug this catches: only whole numbers reading their default from content, leaving every price, rate
    // and ratio of a game in its code.
    [Test]
    public void Build_AWorldWhosePackGivesAFixedTunablesDefault_StartsItAtThePacksValue()
    {
        using var pack = TunableDefaultsPack.GivingFixed(TunablesModule.Share, "0.5");
        using var host = new WorldHost { Defs = pack.Loaded() };

        var world = host.Build([new TunablesModule(withASystem: false)]);

        Assert.That(world.GetTunable(ShareRow).Value, Is.EqualTo(Half.Raw));
    }

    // The bug this catches: a tunable no pack gives a default for losing the value its module named, which
    // would break every world the engine's own scenarios build from no content at all.
    [Test]
    public void Build_AWorldWhosePackGivesNoDefaultForATunable_StartsItAtTheValueItsModuleRegistered()
    {
        using var pack = TunableDefaultsPack.GivingWhole((TunablesModule.Rate, PacksRate));
        using var host = new WorldHost { Defs = pack.Loaded() };

        var world = host.Build([new TunablesModule(withASystem: false)]);

        Assert.That(world.GetTunable(ShareRow).Value, Is.EqualTo(Fixed64.One.Raw));
    }

    // The bug this catches: a modder's number outside what the engine can run on reaching the world, where
    // it would be clamped quietly or break a system far from the def that set it.
    [Test]
    public void Build_APackDefaultOutsideTheTunablesRange_IsRefusedNamingTheTunableAndTheDef()
    {
        using var pack = TunableDefaultsPack.GivingWhole((TunablesModule.Rate, TunablesModule.HighestRate + 1));
        using var host = new WorldHost { Defs = pack.Loaded() };
        var builder = host.Builder([new TunablesModule(withASystem: false)]);

        var refused = Assert.Throws<WorldLoadException>(() => _ = builder.Build());

        Assert.That(
            refused!.Message,
            Does.Contain(TunablesModule.Rate).And.Contain("defaults:one").And.Contain("0 to 10"));
    }

    // The bug this catches: a Fixed64 def read as a whole number (or the other way about), which would set a
    // tunable to a value billions of times off without saying anything.
    [Test]
    public void Build_APackDefaultOfTheWrongKindOfValue_IsRefusedNamingTheTunableAndTheDef()
    {
        using var pack = TunableDefaultsPack.GivingWhole((TunablesModule.Share, 1));
        using var host = new WorldHost { Defs = pack.Loaded() };
        var builder = host.Builder([new TunablesModule(withASystem: false)]);

        var refused = Assert.Throws<WorldLoadException>(() => _ = builder.Build());

        Assert.That(
            refused!.Message,
            Does.Contain(TunablesModule.Share).And.Contain("defaults:one").And.Contain("whole-number"));
    }

    // The bug this catches: two packs each giving one tunable a default and whichever was read last winning,
    // so a game's balance would depend on the order its mods happen to load in.
    [Test]
    public void Build_TwoDefsGivingOneTunableADefault_IsRefusedNamingBoth()
    {
        using var pack = TunableDefaultsPack.GivingWhole(
            (TunablesModule.Rate, PacksRate), (TunablesModule.Rate, PacksRate));
        using var host = new WorldHost { Defs = pack.Loaded() };
        var builder = host.Builder([new TunablesModule(withASystem: false)]);

        var refused = Assert.Throws<WorldLoadException>(() => _ = builder.Build());

        Assert.That(
            refused!.Message, Does.Contain("defaults:one").And.Contain("defaults:two").And.Contain("patch"));
    }

    // The bug this catches: a mistyped tunable name silently giving nothing a default, leaving the modder to
    // wonder why the number he set does nothing.
    [Test]
    public void Build_APackDefaultNamingSomethingThatIsNotAnId_IsRefusedNamingTheDef()
    {
        using var pack = TunableDefaultsPack.GivingWhole(("Rate", PacksRate));
        using var host = new WorldHost { Defs = pack.Loaded() };
        var builder = host.Builder([new TunablesModule(withASystem: false)]);

        var refused = Assert.Throws<WorldLoadException>(() => _ = builder.Build());

        Assert.That(refused!.Message, Does.Contain("defaults:one").And.Contain("pack:name"));
    }

    // The bug this catches: a world refusing to build because a mod it is loaded without left a default
    // behind, which would make every pack that touches a tunable depend on the module that declares it.
    [Test]
    public void Build_APackDefaultForATunableNoModuleRegistered_BuildsTheWorldAnyway()
    {
        using var pack = TunableDefaultsPack.GivingWhole(("z:nothing", PacksRate));
        using var host = new WorldHost { Defs = pack.Loaded() };

        var world = host.Build([new TunablesModule(withASystem: false)]);

        Assert.That(world.GetTunable(RateRow).Value, Is.EqualTo(TunablesModule.DefaultRate));
    }
    /// <summary>Half of one, the Fixed64 the test pack's decimal text names.</summary>
    private static Fixed64 Half => Fixed64.FromRaw(1L << 31);
}
