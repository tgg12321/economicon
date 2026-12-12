// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The ID table's byte form. A table comes out of a save, a replay or another player, so every rule of the
/// form is checked as it is read and the one exception a bad table raises is
/// <see cref="ByteFormatException"/>, which says which byte of the table went wrong.
/// </summary>
public class IdTableBytesTests
{
    private const int Limit = 4096;

    private const int MaxSections = 8;

    private const int MaxEntries = 64;

    private static readonly NamespacedId Level = new("engine:core-load-level");

    private static readonly NamespacedId Field = new("engine:core-load-field");

    [Test]
    public void Read_OfTheBytesWriteBytesGave_IsTheSameTable()
    {
        var bytes = BytesOf(IdTableTests.StoresInRegistrationOrder());

        var read = ReadTable(bytes);
        var stores = IdTableTests.SectionOf(read, IdTable.StoreSection);

        Assert.Multiple(() =>
        {
            Assert.That(read.SectionCount, Is.EqualTo(1));
            Assert.That(stores.Count, Is.EqualTo(3));
            Assert.That(stores.NameAt(0), Is.EqualTo(Level));
            Assert.That(stores.NameAt(1), Is.EqualTo(Field));
            Assert.That(stores.DenseIdAt(2), Is.EqualTo(2));
            Assert.That(BytesOf(read), Is.EqualTo(bytes));
        });
    }

    [Test]
    public void Read_OfATableWithNoSection_IsATableWithNoSection() =>
        Assert.That(ReadTable(BytesOf(new IdTableBuilder().Build())).SectionCount, Is.Zero);

    // Two sections and the content section among them: the bytes of the shape a snapshot of a loaded world
    // carries, frozen in a committed file. CI holds Windows x64, Linux x64 and macOS ARM64 to them.
    [Test]
    public void WriteBytes_OfATableOfBothSections_IsTheBytesOfTheGoldenFile()
    {
        var table = new IdTableBuilder()
            .Add(IdTable.StoreSection, 0, Level)
            .Add(IdTable.StoreSection, 1, Field)
            .Add(IdTable.ContentSection, 0, new NamespacedId("base:grain"))
            .Build();

        Golden.Verify(Described(BytesOf(table)), "IdTable.Bytes");
    }

    [Test]
    public void Read_OfATableWhoseVersionIsNotTheFormsOwn_IsRefusedNamingTheVersion()
    {
        var bytes = BytesOf(IdTableTests.StoresInRegistrationOrder());
        bytes[0] = 2;

        AssertRefuses(() => ReadTable(bytes), "IdTable.Version", "found 2");
    }

    [Test]
    public void Read_OfASectionWithNoText_IsRefusedNamingTheSectionId() =>
        AssertRefuses(
            () => ReadTable(Crafted([new RawSection(default, [(0, Level)])])),
            "IdTable.SectionId",
            "has no text");

    [Test]
    public void Read_OfSectionsNotInAscendingOrderOfTheirId_IsRefusedNamingBothSections() =>
        AssertRefuses(
            () => ReadTable(Crafted(
            [
                new RawSection(IdTable.StoreSection, [(0, Level)]),
                new RawSection(IdTable.ContentSection, [(0, Field)]),
            ])),
            "IdTable.SectionId",
            "engine:content",
            "engine:stores");

    [Test]
    public void Read_OfTheSameSectionTwice_IsRefused() =>
        AssertRefuses(
            () => ReadTable(Crafted(
            [
                new RawSection(IdTable.StoreSection, [(0, Level)]),
                new RawSection(IdTable.StoreSection, [(0, Field)]),
            ])),
            "IdTable.SectionId");

    [Test]
    public void Read_OfEntriesNotInAscendingOrderOfTheirDenseId_IsRefusedNamingBothIds() =>
        AssertRefuses(
            () => ReadTable(Crafted([new RawSection(IdTable.StoreSection, [(1, Level), (0, Field)])])),
            "IdTable.DenseId",
            "0 does not come after 1");

    [Test]
    public void Read_OfTheSameDenseIdTwice_IsRefused() =>
        AssertRefuses(
            () => ReadTable(Crafted([new RawSection(IdTable.StoreSection, [(0, Level), (0, Field)])])),
            "IdTable.DenseId");

    [Test]
    public void Read_OfTheSameNameTwiceInOneSection_IsRefusedNamingTheName() =>
        AssertRefuses(
            () => ReadTable(Crafted([new RawSection(IdTable.StoreSection, [(0, Level), (1, Level)])])),
            "IdTable.Name",
            Level.ToString());

    [Test]
    public void Read_OfANameWithNoText_IsRefusedNamingTheDenseIdItIsOf() =>
        AssertRefuses(
            () => ReadTable(Crafted([new RawSection(IdTable.StoreSection, [(4, default)])])),
            "IdTable.Name",
            "dense ID 4");

    // A dense ID is written as an unsigned number, so the four bytes can say more than a dense ID ever is.
    [Test]
    public void Read_OfADenseIdPastWhatADenseIdHolds_IsRefusedNamingTheLimit()
    {
        var bytes = Crafted([new RawSection(IdTable.StoreSection, [(0, Level)])]);
        var denseId = bytes.Length - (sizeof(uint) + sizeof(uint) + Level.ToString().Length);
        Array.Fill(bytes, byte.MaxValue, denseId, sizeof(uint));

        AssertRefuses(() => ReadTable(bytes), "IdTable.DenseId", "2147483647");
    }

    [Test]
    public void Read_OfMoreSectionsThanTheCallerAccepts_IsRefusedNamingTheLimit() =>
        AssertRefuses(
            () => ReadTable(BytesOf(IdTableTests.StoresInRegistrationOrder()), maxSections: 0),
            "IdTable.SectionCount (Count)",
            "limit of 0");

    [Test]
    public void Read_OfMoreEntriesInOneSectionThanTheCallerAccepts_IsRefusedNamingTheLimit() =>
        AssertRefuses(
            () => ReadTable(BytesOf(IdTableTests.StoresInRegistrationOrder()), maxEntries: 2),
            "IdTable.EntryCount (Count)",
            "limit of 2");

    [TestCase(-1, MaxEntries)]
    [TestCase(MaxSections, -1)]
    public void Read_WithALimitThatIsNegative_IsRefused(int maxSections, int maxEntries) =>
        Assert.That(
            () => ReadTable(BytesOf(IdTableTests.StoresInRegistrationOrder()), maxSections, maxEntries),
            Throws.TypeOf<ArgumentOutOfRangeException>());

    // A table that stops anywhere short of its end - a download cut off, a disk that filled - must be turned
    // away, never read as a shorter table.
    [Test]
    public void Read_OfATableCutShortAtAnyByte_IsRefusedWithTheFormatException()
    {
        var bytes = BytesOf(IdTableTests.StoresInRegistrationOrder());

        Assert.That(CutsNotRefused(bytes), Is.Empty);
    }

    // One byte of the table changed, at every byte and to every value that changes it: whatever it says, the
    // table either reads or is refused with the format exception.
    [Test]
    public void Read_OfATableWithOneByteChanged_IsRefusedWithTheFormatExceptionOrRead()
    {
        var bytes = BytesOf(IdTableTests.StoresInRegistrationOrder());

        Assert.That(ChangesNotRefused(bytes), Is.Empty);
    }

    // Every refusal of a table is the format exception, says what it was reading, and starts by saying
    // which byte went wrong.
    private static void AssertRefuses(Action read, string what, params string[] says)
    {
        var refusal = Assert.Throws<ByteFormatException>(() => read())!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo(what));
            Assert.That(refusal.Message, Does.StartWith("At byte "));
            foreach (var said in says)
            {
                Assert.That(refusal.Message, Does.Contain(said));
            }
        });
    }

    private static byte[] BytesOf(IdTable table)
    {
        var writer = new ByteWriter(Limit);
        table.WriteBytes(writer);
        return writer.Written.ToArray();
    }

    private static IdTable ReadTable(byte[] bytes, int maxSections = MaxSections, int maxEntries = MaxEntries)
    {
        var reader = new ByteReader(bytes);
        var table = IdTable.Read(ref reader, maxSections, maxEntries);
        reader.ExpectEnd();
        return table;
    }

    // The form written by hand, with none of the builder's rules applied, so a test can hand the reader a
    // table no writer of ours would produce.
    private static byte[] Crafted(RawSection[] sections)
    {
        var writer = new ByteWriter(Limit);
        writer.WriteUInt32(1);
        writer.WriteCount(sections.Length);
        foreach (var section in sections)
        {
            writer.WriteNamespacedId(section.Id);
            writer.WriteCount(section.Entries.Length);
            foreach (var (denseId, name) in section.Entries)
            {
                writer.WriteUInt32((uint)denseId);
                writer.WriteNamespacedId(name);
            }
        }

        return writer.Written.ToArray();
    }

    private static List<int> CutsNotRefused(byte[] bytes)
    {
        var notRefused = new List<int>();
        for (var cut = 0; cut < bytes.Length; cut++)
        {
            try
            {
                _ = ReadTable(bytes[..cut]);
                notRefused.Add(cut);
            }
            catch (ByteFormatException)
            {
                // Turned away, as a table cut short must be.
            }
        }

        return notRefused;
    }

    private static List<string> ChangesNotRefused(byte[] bytes)
    {
        var notRefused = new List<string>();
        for (var at = 0; at < bytes.Length; at++)
        {
            foreach (var bit in Enumerable.Range(0, 8))
            {
                var changed = bytes.ToArray();
                changed[at] ^= (byte)(1 << bit);
                try
                {
                    _ = ReadTable(changed);
                }
                catch (ByteFormatException)
                {
                    continue;
                }
                catch (Exception other)
                {
                    notRefused.Add(string.Create(
                        CultureInfo.InvariantCulture,
                        $"byte {at} bit {bit} raised {other.GetType().Name}: {other.Message}"));
                }
            }
        }

        return notRefused;
    }

    private static string Described(byte[] bytes)
    {
        var lines = new StringBuilder();
        for (var at = 0; at < bytes.Length; at += 8)
        {
            var row = bytes.AsSpan(at, int.Min(8, bytes.Length - at));
            lines.Append(string.Create(CultureInfo.InvariantCulture, $"{at:x4}: "))
                .Append(string.Join(' ', row.ToArray().Select(static one => one.ToString("x2", CultureInfo.InvariantCulture))))
                .Append('\n');
        }

        return lines.ToString();
    }

    private sealed record RawSection(NamespacedId Id, (int DenseId, NamespacedId Name)[] Entries);
}
