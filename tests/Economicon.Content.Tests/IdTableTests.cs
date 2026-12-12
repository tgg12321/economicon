// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The table every snapshot carries, which maps the dense integers a world's bytes use back to
/// <c>pack:name</c> (design sections 4.3 and 6). A dense integer means nothing outside the run that assigned
/// it, so a save can only be read with another pack list if the table says what each number named.
/// </summary>
public class IdTableTests
{
    private static readonly NamespacedId Level = new("engine:core-load-level");

    private static readonly NamespacedId Field = new("engine:core-load-field");

    private static readonly NamespacedId Total = new("engine:core-load-total");

    private static readonly int[] ContentDenseIds = [1, 5];

    private static readonly int[] StoreDenseIds = [0, 2];

    [Test]
    public void Build_TheStoresOfAWorld_MapsEachDenseIdToItsNameAndBack()
    {
        var table = StoresInRegistrationOrder();

        var stores = SectionOf(table, IdTable.StoreSection);

        Assert.Multiple(() =>
        {
            Assert.That(NameIn(stores, 0), Is.EqualTo(Level));
            Assert.That(NameIn(stores, 1), Is.EqualTo(Field));
            Assert.That(NameIn(stores, 2), Is.EqualTo(Total));
            Assert.That(DenseIdIn(stores, Level), Is.Zero);
            Assert.That(DenseIdIn(stores, Field), Is.EqualTo(1));
            Assert.That(DenseIdIn(stores, Total), Is.EqualTo(2));
            Assert.That(stores.Count, Is.EqualTo(3));
        });
    }

    [Test]
    public void TryGetName_ADenseIdTheSectionHasNot_IsFalse()
    {
        var stores = SectionOf(StoresInRegistrationOrder(), IdTable.StoreSection);

        Assert.Multiple(() =>
        {
            Assert.That(stores.TryGetName(3, out _), Is.False);
            Assert.That(stores.TryGetName(-1, out _), Is.False);
        });
    }

    [Test]
    public void TryGetDenseId_ANameTheSectionHasNot_IsFalse()
    {
        var stores = SectionOf(StoresInRegistrationOrder(), IdTable.StoreSection);

        Assert.That(stores.TryGetDenseId(new NamespacedId("engine:tunables"), out _), Is.False);
    }

    // The section this goal leaves empty: m3-defs-database fills it with the dense IDs it gives defs.
    [Test]
    public void TryGetSection_TheContentSectionOfATableNoContentFilled_IsFalse()
    {
        var table = StoresInRegistrationOrder();

        Assert.Multiple(() =>
        {
            Assert.That(table.TryGetSection(IdTable.ContentSection, out _), Is.False);
            Assert.That(table.SectionCount, Is.EqualTo(1));
        });
    }

    [Test]
    public void Add_ADenseIdTheSectionAlreadyHas_IsRefusedNamingTheIdAndBothNames() =>
        Assert.That(
            () => new IdTableBuilder()
                .Add(IdTable.StoreSection, 0, Level)
                .Add(IdTable.StoreSection, 0, Field),
            Throws.ArgumentException
                .With.Message.Contains("engine:stores")
                .And.Message.Contains("0")
                .And.Message.Contains(Level.ToString())
                .And.Message.Contains(Field.ToString()));

    [Test]
    public void Add_ANameTheSectionAlreadyHas_IsRefusedNamingTheNameAndBothIds() =>
        Assert.That(
            () => new IdTableBuilder()
                .Add(IdTable.StoreSection, 0, Level)
                .Add(IdTable.StoreSection, 7, Level),
            Throws.ArgumentException
                .With.Message.Contains("engine:stores")
                .And.Message.Contains(Level.ToString())
                .And.Message.Contains("0")
                .And.Message.Contains("7"));

    // Each section numbers on its own: a store and a def may share a dense integer.
    [Test]
    public void Add_TheSameDenseIdAndNameInAnotherSection_IsKept()
    {
        var table = new IdTableBuilder()
            .Add(IdTable.StoreSection, 0, Level)
            .Add(IdTable.ContentSection, 0, Level)
            .Build();

        Assert.Multiple(() =>
        {
            Assert.That(table.SectionCount, Is.EqualTo(2));
            Assert.That(NameIn(SectionOf(table, IdTable.ContentSection), 0), Is.EqualTo(Level));
        });
    }

    [Test]
    public void Add_ANegativeDenseId_IsRefused() =>
        Assert.That(
            () => new IdTableBuilder().Add(IdTable.StoreSection, -1, Level),
            Throws.TypeOf<ArgumentOutOfRangeException>());

    [TestCase(true)]
    [TestCase(false)]
    public void Add_AnIdWithNoText_IsRefused(bool theSection) =>
        Assert.That(
            () => new IdTableBuilder().Add(
                theSection ? default : IdTable.StoreSection,
                0,
                theSection ? Level : default),
            Throws.ArgumentException);

    // One byte form for one table: a section's entries are in ascending order of their dense ID, and the
    // sections in ascending order of their own ID, whatever order they were added in.
    [Test]
    public void SectionAt_OfATableAddedOutOfOrder_IsInAscendingOrderOfIdWithItsEntriesInAscendingOrder()
    {
        var table = new IdTableBuilder()
            .Add(IdTable.StoreSection, 2, Total)
            .Add(IdTable.StoreSection, 0, Level)
            .Add(IdTable.ContentSection, 5, Field)
            .Add(IdTable.ContentSection, 1, Level)
            .Build();

        Assert.Multiple(() =>
        {
            Assert.That(table.SectionAt(0).Id, Is.EqualTo(IdTable.ContentSection));
            Assert.That(table.SectionAt(1).Id, Is.EqualTo(IdTable.StoreSection));
            Assert.That(DenseIdsOf(table.SectionAt(0)), Is.EqualTo(ContentDenseIds));
            Assert.That(DenseIdsOf(table.SectionAt(1)), Is.EqualTo(StoreDenseIds));
        });
    }

    [Test]
    public void SectionAt_AnIndexTheTableHasNot_IsRefused()
    {
        var table = StoresInRegistrationOrder();

        Assert.Multiple(() =>
        {
            Assert.That(() => table.SectionAt(1), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => table.SectionAt(-1), Throws.TypeOf<ArgumentOutOfRangeException>());
        });
    }

    [Test]
    public void Build_NothingAdded_IsATableWithNoSection()
    {
        var table = new IdTableBuilder().Build();

        Assert.That(table.SectionCount, Is.Zero);
    }

    internal static IdTable StoresInRegistrationOrder() =>
        new IdTableBuilder()
            .Add(IdTable.StoreSection, 0, Level)
            .Add(IdTable.StoreSection, 1, Field)
            .Add(IdTable.StoreSection, 2, Total)
            .Build();

    internal static IdTableSection SectionOf(IdTable table, NamespacedId section)
    {
        Assert.That(table.TryGetSection(section, out var found), Is.True, $"the table must hold '{section}'");
        return found!;
    }

    private static int[] DenseIdsOf(IdTableSection section) =>
        [.. Enumerable.Range(0, section.Count).Select(section.DenseIdAt)];

    private static NamespacedId NameIn(IdTableSection section, int denseId)
    {
        Assert.That(section.TryGetName(denseId, out var name), Is.True, $"dense ID {denseId} must be in the section");
        return name;
    }

    private static int DenseIdIn(IdTableSection section, NamespacedId name)
    {
        Assert.That(section.TryGetDenseId(name, out var denseId), Is.True, $"'{name}' must be in the section");
        return denseId;
    }
}
