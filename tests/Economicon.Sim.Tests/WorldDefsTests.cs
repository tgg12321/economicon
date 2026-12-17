// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// How a world is given the defs its systems read: the host names a loaded database on the builder, every
/// module is handed that same one while it registers, and the world keeps it for whoever asks later.
/// </summary>
public class WorldDefsTests
{
    private const string ModuleId = "test:defs";

    /// <summary>The worlds the epic's many-worlds item asks for, each on its own seed.</summary>
    private const int Worlds = 8;

    // Small worlds: what this test watches is the database the eight share, not the load they carry.
    private const int Entities = 160;
    private const int ChurnPerTick = 16;
    private const int FieldRows = 64;
    private const int ChunkSize = 16;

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

    // The reason the database is built once and changed by nobody: eight worlds in one process read the same
    // def objects. A world that copied its content, as an engine whose assets live in the world must, would
    // hold eight copies of every def and grow with the worlds a session opens.
    [Test]
    public void Build_EightCoreLoadWorldsFromOneLoadedDatabase_ReadTheSameDefObjects()
    {
        var loaded = SampleContent.Loaded();

        var (databases, defs) = EightWorldsOn(loaded);

        Assert.That(databases, Is.All.SameAs(loaded));
        Assert.That(defs, Has.Length.EqualTo(Worlds * SampleContent.Defs));
        Assert.That(
            defs.Distinct(ReferenceEqualityComparer.Instance),
            Has.Exactly(SampleContent.Defs).Items,
            "every world read a copy of the defs rather than the database it was handed");
    }

    // Eight core-load worlds on one pool, each handed the same database: what each holds, and every def
    // object each of them reads, slot by slot. The worlds are gone by the time the test looks, which is the
    // point - what the defs are held by is the database, not any world.
    private static (DefDatabase[] Databases, object[] Defs) EightWorldsOn(DefDatabase loaded)
    {
        using var jobs = new JobScheduler(Worlds);
        var built = new List<CoreLoadWorld>(Worlds);
        try
        {
            for (var seed = 1; seed <= Worlds; seed++)
            {
                built.Add(new CoreLoadWorld(
                    new CoreLoadModule(Entities, ChurnPerTick, FieldRows),
                    threads: Worlds,
                    ChunkSize,
                    seed: (ulong)seed,
                    sharedJobs: jobs,
                    defs: loaded));
            }

            var databases = built.Select(world => world.World.Defs).ToArray();
            return (databases, [.. databases.SelectMany(EveryDefOf)]);
        }
        finally
        {
            built.ForEach(world => world.Dispose());
        }
    }

    private static IEnumerable<object> EveryDefOf(DefDatabase defs) =>
        Enumerable.Range(0, defs.Count).Select(slot => defs.Get<object>(slot));
}
