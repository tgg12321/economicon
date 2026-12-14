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

    /// <summary>Half of one, the Fixed64 the test pack's decimal text names.</summary>
    private static Fixed64 Half => Fixed64.FromRaw(1L << 31);
}
