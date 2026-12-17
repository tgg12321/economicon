// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The modules a save records (design section 6): the head names every module of the saved world at the
/// version that built it, in the world's own module order, so a load matches each version to its module by
/// position and refuses a save whose modules are not the ones loading it.
/// </summary>
public class SavedModuleTests
{
    // Whoever writes a save asks the world for its modules rather than listing the ones it built itself:
    // the engine's own modules come first and the game's after them, and every one of them is in the head.
    // The bug this catches is a writer that records only the modules handed to the builder, which would
    // leave a save that loads into a world the engine has since added a module to.
    [Test]
    public void AllOf_TheModulesOfAWorld_GivesEveryOneOfThemInTheWorldsOwnOrder()
    {
        using var host = new SnapshotHost();
        var world = host.Build([new TradeModule(), new ExtraStoreModule()]);

        var modules = SavedModule.AllOf(world);

        Assert.Multiple(() =>
        {
            Assert.That(modules, Has.Length.EqualTo(world.ModuleCount));
            Assert.That(
                modules.Select(module => module.Id),
                Is.EqualTo(Enumerable.Range(0, world.ModuleCount).Select(at => world.ModuleIdAt(at))),
                "in the world's own module order, so a version is matched to its module by position");
            Assert.That(
                modules.Select(module => module.Version),
                Is.EqualTo(Enumerable.Range(0, world.ModuleCount).Select(at => world.ModuleVersionAt(at))));
        });
    }

    // A save of no world at all is a mistake in whoever is writing it, not an empty head.
    [Test]
    public void AllOf_NoWorldAtAll_Refuses()
    {
        Assert.That(() => SavedModule.AllOf(null!), Throws.ArgumentNullException);
    }
}
