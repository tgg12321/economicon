// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Runtime.CompilerServices;
using Economicon.Sim;
using Economicon.Sim.Tests;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A save of a world whose state is decimal, loaded back into a world of the same modules: every store comes
/// back at the hash it was saved at, and a store the build has moved a version on is brought up by its
/// module's step with the decimal values it held (work/m2-tier-a-stores/goal.md, "Saves").
/// </summary>
public class DecimalSaveTests
{
    // The bug this catches: a save path that reads a decimal column back through a whole-number reader, or
    // normalises a zero's sign or a NaN's payload on the way out or in, which leaves the loaded world at a
    // different store hash than the saved one though every other value matches.
    [Test]
    public void Load_OfASaveOfDecimalColumnsAndComponents_GivesEveryStoreTheSavedWorldsHash()
    {
        using var wrote = new SnapshotHost();
        var saved = Saves.Advanced(wrote.Build(new DriftModule()), Saves.FewTicks);
        var bytes = Saves.BytesOf(
            WorldSnapshot.Of(saved), Saves.ModulesOf(saved), SavedStoreVersion.AllOf(saved), session: null);
        using var loads = new SnapshotHost();
        var into = loads.Build(new DriftModule());
        using var from = new MemoryStream(bytes, writable: false);

        SaveReader.Load(from, into, Saves.Limits);

        Assert.Multiple(() =>
        {
            Assert.That(
                WorldLook.HashesOfTheStores(into),
                Is.EqualTo(WorldLook.HashesOfTheStores(saved)),
                "every store's hash");
            Assert.That(
                WorldLook.HexOfTheStores(into), Is.EqualTo(WorldLook.HexOfTheStores(saved)), "every store's bytes");
        });
    }

    // A save written before the module turned its readings around loads into the newer build through the
    // step that module registered, and the step moves the values nothing may normalise. The bug this catches
    // is a step whose table is read back through a whole-number reader, which would leave the wide column at
    // the bits of the rows it was handed rather than the ones it wrote.
    [Test]
    public void Load_OfASaveWhoseDecimalStoreIsAVersionBehind_RunsTheModulesMigrationOverItsDecimalValues()
    {
        using var wrote = new SnapshotHost();
        var saved = Saves.Advanced(wrote.Build(new DriftModule()), Saves.FewTicks);
        var bytes = Saves.BytesOf(
            WorldSnapshot.Of(saved), Saves.ModulesOf(saved), SavedStoreVersion.AllOf(saved), session: null);
        using var loads = new SnapshotHost(checksStoreAccess: false);
        var newer = new DriftModule(version: 2, broughtUpFromVersion1: NewestReadingFirst);
        var into = loads.Build(newer);
        using var from = new MemoryStream(bytes, writable: false);

        var loaded = SaveReader.Load(from, into, Saves.Limits);

        Assert.Multiple(() =>
        {
            Assert.That(
                SpecialDecimals.BitsOf(newer.Drift.Read<double>(DriftModule.WideColumn).ToArray()),
                Is.EqualTo(SpecialDecimals.BitsOf(SpecialDecimals.Binary64.Reverse())),
                "the wide column, newest reading first");
            Assert.That(
                SpecialDecimals.BitsOf(newer.Drift.Read<float>(DriftModule.NarrowColumn).ToArray()),
                Is.EqualTo(SpecialDecimals.BitsOf(SpecialDecimals.Binary32)),
                "the narrow column the step leaves as it was");
            Assert.That(HashOfTheDriftStore(into), Is.EqualTo(HashOfAStoreOfTheMigratedReadings()), "the store's hash");
            Assert.That(
                loaded.Metadata.Stores,
                Does.Contain(new SavedStoreVersion(DriftModule.DriftId, 1)),
                "the head still says what version the save was written at");
        });
    }

    // Widening a table store's column type codes left the byte form of a store of whole-number columns alone:
    // the codes a lockstep store writes kept their numbers and every column of such a store is still eight
    // bytes wide, so a save written before the change holds exactly what this build writes and loads with no
    // version step. The bug this catches is a later change to the column codes or to a column's width that
    // nothing else notices, which would quietly turn every save a player already has into bytes this build
    // reads as another column type.
    [Test]
    public void Load_OfASaveWrittenBeforeTheColumnTypeCodesWidened_GivesTheStateHashThatBuildRecorded()
    {
        var (stateHash, bytes) = PreDecimalSave();
        using var saved = new MemoryStream(bytes, writable: false);
        using var host = new SnapshotHost();
        var into = host.Build(new TradeModule());

        var loaded = SaveReader.Load(saved, into, Saves.Limits);

        Assert.Multiple(() =>
        {
            Assert.That(WorldLook.StateHashOf(into), Is.EqualTo(stateHash), "the state hash the old build recorded");
            Assert.That(into.Tick, Is.EqualTo(Saves.FewTicks), "the tick the old build saved at");
            Assert.That(loaded.Metadata.Modules, Is.EqualTo(Saves.Modules), "the modules the old build named");
        });
    }

    /// <summary>
    /// The save the build before this goal's change wrote, and the state hash that build recorded for the
    /// world it saved, read from the file committed beside this one: lines opening with <c>#</c> say where it
    /// came from, then the hash, then the save's bytes as hex.
    /// </summary>
    private static (ulong StateHash, byte[] Bytes) PreDecimalSave([CallerFilePath] string testFile = "")
    {
        var lines = File.ReadAllLines(
            Path.Combine(Path.GetDirectoryName(testFile)!, "PreDecimalColumns.save.txt"))
            .Where(line => !line.StartsWith('#'))
            .ToArray();
        return (
            ulong.Parse(lines[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            Convert.FromHexString(string.Concat(lines.Skip(1))));
    }

    /// <summary>
    /// Version 2 of the drift store lists the readings newest first, so the step turns the wide column around.
    /// Reordering rows is exact for every value a decimal column can hold, which arithmetic on them is not, so
    /// what the step wrote is asserted by its bits rather than against a tolerance.
    /// </summary>
    private static TableStore NewestReadingFirst(TableStore from)
    {
        from.Write<double>(DriftModule.WideColumn).Reverse();
        return from;
    }

    /// <summary>
    /// The hash a store holding the migrated readings comes to, read off a world of the newer module written
    /// to directly: what the load has to leave the migrated store at.
    /// </summary>
    private static string HashOfAStoreOfTheMigratedReadings()
    {
        using var host = new SnapshotHost(checksStoreAccess: false);
        var module = new DriftModule(version: 2);
        var world = host.Build(module);
        SpecialDecimals.Binary64.Reverse().ToArray().CopyTo(module.Drift.Write<double>(DriftModule.WideColumn));
        SpecialDecimals.Binary32.CopyTo(module.Drift.Write<float>(DriftModule.NarrowColumn));
        return HashOfTheDriftStore(world);
    }

    private static string HashOfTheDriftStore(World world) => WorldLook.HashesOfTheStores(world)
        .Single(line => line.StartsWith(DriftModule.DriftId + " ", StringComparison.Ordinal));
}
