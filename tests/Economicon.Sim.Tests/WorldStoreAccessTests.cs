// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A system declares the stores it reads and writes, and a world that checks fails a system that touches a
/// store any other way (design section 4.4). Every world checks unless the host that builds it says not to,
/// so these tests see the check in a Debug and in a Release test run alike.
/// </summary>
public class WorldStoreAccessTests
{
    private const string Ledger = "a:ledger";
    private const string Vault = "a:vault";
    private const string Audit = "a:audit";
    private const string Posting = "a:posting";

    /// <summary>The calls a system can read a table through.</summary>
    public enum ReadCall
    {
        /// <summary>A column, handed out to read.</summary>
        Column,

        /// <summary>The table's byte form, written out.</summary>
        Bytes,

        /// <summary>The table's hash.</summary>
        Hash,
    }

    [Test]
    public void ChecksStoreAccess_OfAWorldWhoseHostSaidNothingAboutIt_IsOn()
    {
        using var host = new WorldHost();

        var world = host.Build([]);

        Assert.That(world.ChecksStoreAccess, Is.True);
    }

    [TestCase(ReadCall.Column)]
    [TestCase(ReadCall.Bytes)]
    [TestCase(ReadCall.Hash)]
    public void Advance_WhenASystemReadsAStoreItDidNotDeclare_FailsNamingTheSystemTheStoreAndTheRead(ReadCall call)
    {
        using var host = new WorldHost();
        var world = host.Build([new StoresModule("a:bank", [Ledger], stores =>
            [StoresModule.System(Audit, _ => Read(stores[0], call))])]);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'a:audit'").And.Contain("'a:ledger'").And.Contain("reads"));
    }

    [Test]
    public void Advance_WhenASystemWritesAStoreItDeclaredOnlyToRead_FailsNamingTheSystemTheStoreAndTheWrite()
    {
        using var host = new WorldHost();
        var world = host.Build([new StoresModule("a:bank", [Ledger], stores =>
            [StoresModule.System(Audit, _ => stores[0].Write<long>(StoresModule.Column)[0] = 1, reads: [Ledger])])]);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'a:audit'").And.Contain("'a:ledger'").And.Contain("writes")
            .And.Contain("only to read"));
    }

    // The store is another system's to write, and that system has already run: the write comes outside the
    // run of the system that was granted it, from a system that holds the same store and declared nothing.
    [Test]
    public void Advance_WhenASystemWritesAStoreOnlyAnotherSystemDeclared_FailsNamingTheSystemTheStoreAndTheWrite()
    {
        using var host = new WorldHost();
        var module = new StoresModule("a:bank", [Ledger], stores =>
        [
            StoresModule.System(Posting, _ => stores[0].Write<long>(StoresModule.Column)[0] = 1, writes: [Ledger]),
            StoresModule.System(Audit, _ => stores[0].Write<long>(StoresModule.Column)[0] = 2, after: [Posting]),
        ]);
        var world = host.Build([module]);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'a:audit'").And.Contain("'a:ledger'").And.Contain("writes")
            .And.Not.Contain("only to read"));

        // The system that declared the write made it; the one that did not was stopped before its own.
        Assert.That(module.Stores[0].Read<long>(StoresModule.Column)[0], Is.EqualTo(1));
    }

    [Test]
    public void Advance_WhenASystemReadsAndWritesOnlyWhatItDeclared_RunsAndAWriteLetsItReadToo()
    {
        using var host = new WorldHost();
        var module = new StoresModule("a:bank", [Ledger, Vault], stores =>
        [
            StoresModule.System(
                Posting,
                _ => stores[0].Write<long>(StoresModule.Column)[0] =
                    stores[1].Read<long>(StoresModule.Column)[0] + stores[0].Read<long>(StoresModule.Column)[0] + 5,
                reads: [Vault],
                writes: [Ledger]),
        ]);
        var world = host.Build([module]);

        world.Advance();
        world.Advance();

        // Read here, between two ticks, by nobody's system: a host looks at whatever it likes.
        Assert.That(module.Stores[0].Read<long>(StoresModule.Column)[0], Is.EqualTo(10));
    }

    // A mod that reads and writes one store names it in both lists. The bug this catches: the read grant
    // landing after the write grant, which would leave the store the system's only to read.
    [Test]
    public void Advance_WhenASystemDeclaredAStoreBothToReadAndToWrite_MayWriteIt()
    {
        using var host = new WorldHost();
        var module = new StoresModule("a:bank", [Ledger], stores =>
        [
            StoresModule.System(
                Posting,
                _ => stores[0].Write<long>(StoresModule.Column)[0]++,
                reads: [Ledger],
                writes: [Ledger]),
        ]);
        var world = host.Build([module]);

        world.Advance();

        Assert.That(module.Stores[0].Read<long>(StoresModule.Column)[0], Is.EqualTo(1));
    }

    // A restore replaces every value a store holds, so it belongs between two ticks and no system may make
    // one, even the one that declared the store to write: the rows and values a running system is holding
    // would move under it (work/m2-snapshots/progress.md, T3).
    [Test]
    public void Advance_WhenASystemReadsBytesBackIntoAStoreItDeclaredToWrite_FailsNamingTheSystemAndTheStore()
    {
        using var host = new WorldHost();
        var bytes = Array.Empty<byte>();
        var module = new StoresModule("a:bank", [Ledger], stores =>
            [StoresModule.System(Audit, _ => stores[0].ReadBytes(bytes), writes: [Ledger])]);
        var world = host.Build([module]);
        bytes = BytesOfAnyStore(module.Stores[0]);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'a:audit'").And.Contain("'a:ledger'").And.Contain("between two ticks"));
    }

    // State changes inside a tick, by a system that said it would: a write from anywhere else is one no
    // declared write marks, and in a replay one nothing would make again.
    [Test]
    public void Write_ToAWorldsStoreWhileNoSystemIsRunning_FailsNamingTheStoreAndThatNoSystemRuns()
    {
        using var host = new WorldHost();
        var module = new StoresModule("a:bank", [Ledger], static stores => []);
        var world = host.Build([module]);
        world.Advance();

        var failure = Assert.Throws<StoreAccessException>(() => module.Stores[0].Write<long>(StoresModule.Column));

        Assert.That(failure.Message, Does.Contain("'a:ledger'").And.Contain("writes").And.Contain("no system"));
    }

    // With the check off a world costs a tick nothing for it; the store's own write call still marks it, so
    // the write is hashed all the same.
    [Test]
    public void Advance_OfAWorldBuiltNotToCheck_LetsAnUndeclaredWriteThroughAndTheStoreIsHashedAgain()
    {
        using var host = new WorldHost(checksStoreAccess: false);
        var module = new StoresModule("a:bank", [Ledger], stores =>
            [StoresModule.System(Audit, _ => stores[0].Write<long>(StoresModule.Column)[0] = 7)]);
        var world = host.Build([module]);
        var before = module.Stores[0].Hash();
        var hashedBefore = module.Stores[0].HashCount;

        world.Advance();

        Assert.That(world.ChecksStoreAccess, Is.False);
        Assert.That(module.Stores[0].Read<long>(StoresModule.Column)[0], Is.EqualTo(7));
        Assert.That(module.Stores[0].Hash(), Is.Not.EqualTo(before));
        Assert.That(module.Stores[0].HashCount, Is.EqualTo(hashedBefore + 1));
    }

    // The mark comes from the declaration alone here: the system never asks the store for a column to write.
    [TestCase(true)]
    [TestCase(false)]
    public void Hash_AfterASystemThatDeclaredTheStoreToWriteRan_HashesTheStoreAgain(bool checksStoreAccess)
    {
        using var host = new WorldHost(checksStoreAccess: checksStoreAccess);
        var module = new StoresModule("a:bank", [Ledger], static stores =>
            [StoresModule.System(Posting, static tick => { }, writes: [Ledger])]);
        var world = host.Build([module]);
        var before = module.Stores[0].Hash();
        var hashedBefore = module.Stores[0].HashCount;

        world.Advance();

        Assert.That(module.Stores[0].Hash(), Is.EqualTo(before));
        Assert.That(module.Stores[0].HashCount, Is.EqualTo(hashedBefore + 1));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Hash_OfAStoreNoSystemDeclaredToWrite_IsNotHashedAgainHoweverManyTicksReadIt(bool checksStoreAccess)
    {
        using var host = new WorldHost(checksStoreAccess: checksStoreAccess);
        var module = new StoresModule("a:bank", [Ledger, Vault], stores =>
        [
            StoresModule.System(
                Posting,
                tick => stores[0].Write<long>(StoresModule.Column)[0] = stores[1].Read<long>(StoresModule.Column)[0] + tick,
                reads: [Vault],
                writes: [Ledger]),
        ]);
        var world = host.Build([module]);
        var before = module.Stores[1].Hash();
        var hashedBefore = module.Stores[1].HashCount;

        world.Advance();
        world.Advance();

        Assert.That(module.Stores[1].Hash(), Is.EqualTo(before));
        Assert.That(module.Stores[1].HashCount, Is.EqualTo(hashedBefore));
    }

    // The bug this catches: a hash asked for in the middle of a system's run clears the store's own mark, and
    // a value written afterwards through the span the system already held would never be hashed. The mark
    // from the declared write is set when the run ends, whatever the system did with its span meanwhile.
    [TestCase(true)]
    [TestCase(false)]
    public void Hash_AfterASystemHashedItsStoreAndThenWroteThroughTheSpanItHeld_IsTheHashOfWhatItWrote(
        bool checksStoreAccess)
    {
        using var host = new WorldHost(checksStoreAccess: checksStoreAccess);
        var module = new StoresModule("a:bank", [Ledger], stores =>
        [
            StoresModule.System(
                Posting,
                tick =>
                {
                    var held = stores[0].Write<long>(StoresModule.Column);
                    _ = stores[0].Hash();
                    held[0] = 9;
                },
                writes: [Ledger]),
        ]);
        var world = host.Build([module]);

        world.Advance();

        var sameValues = new TableStore(new NamespacedId(Ledger), StoresModule.Rows, typeof(long));
        sameValues.Write<long>(StoresModule.Column)[0] = 9;
        Assert.That(module.Stores[0].Hash(), Is.EqualTo(sameValues.Hash()));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Build_WithASystemDeclaringAStoreNoModuleRegistered_FailsNamingTheSystemItsModuleAndTheStore(
        bool asAWrite)
    {
        using var host = new WorldHost();
        string[] absent = ["a:absent"];
        var builder = host.Builder([new StoresModule("a:bank", [Ledger], stores =>
            [StoresModule.System(Audit, static tick => { }, reads: asAWrite ? null : absent, writes: asAWrite ? absent : null)])]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure.Message, Does.Contain("'a:audit'").And.Contain("'a:bank'").And.Contain("'a:absent'")
            .And.Contain(asAWrite ? "writes" : "reads"));
    }

    private static void Read(TableStore store, ReadCall call)
    {
        switch (call)
        {
            case ReadCall.Column:
                _ = store.Read<long>(StoresModule.Column);
                break;
            case ReadCall.Bytes:
                store.WriteBytes(new ArrayBufferWriter<byte>());
                break;
            default:
                _ = store.Hash();
                break;
        }
    }

    private static byte[] BytesOfAnyStore(TableStore store)
    {
        var writer = new ArrayBufferWriter<byte>();
        store.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }
}
