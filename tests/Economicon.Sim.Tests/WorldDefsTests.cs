// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// How a world is given the defs its systems read: the host names a loaded database on the builder, every
/// module is handed that same one while it registers, and the world keeps it for whoever asks later.
/// </summary>
public class WorldDefsTests
{
    private const string ModuleId = "test:defs";

    // A world a host named no content to still has to be buildable: every world the engine's own tests build
    // is one, and a module that reads a def in it must get an answer, not a null reference.
    [Test]
    public void Build_AWorldHandedNoDefs_HandsItsModulesADatabaseOfNoDefs()
    {
        DefDatabase? handed = null;
        using var host = new WorldHost();

        var world = host.Build([new RegisteringModule(ModuleId, builder => handed = builder.Defs)]);

        Assert.That(handed, Is.Not.Null);
        Assert.That(handed!.Count, Is.Zero);
        Assert.That(world.Defs, Is.SameAs(handed));
    }

    // The point of a database built once and changed by nobody: the world hands the loaded one straight to
    // its modules, with no copy of its own, so a module's captured reference reads the host's defs.
    [Test]
    public void Build_AWorldHandedALoadedDatabase_HandsThatSameDatabaseToItsModules()
    {
        var loaded = SampleContent.Loaded();
        DefDatabase? handed = null;
        using var host = new WorldHost { Defs = loaded };

        var world = host.Build([new RegisteringModule(ModuleId, builder => handed = builder.Defs)]);

        Assert.That(handed, Is.SameAs(loaded));
        Assert.That(world.Defs, Is.SameAs(loaded));
        Assert.That(handed!.Count, Is.EqualTo(SampleContent.Defs));
    }
}
