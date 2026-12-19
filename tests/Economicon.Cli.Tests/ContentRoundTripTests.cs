// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;
using static System.FormattableString;

namespace Economicon.Cli.Tests;

/// <summary>
/// The sample base pack's round trip read as content and not as a hash: load the pack, write the loaded defs
/// back out as def files, load those files again, and compare the two databases def by def and field by
/// field. The fingerprint over the same round trip is <see cref="ContentFingerprintRoundTripTests"/>; it is
/// a hash of the canonical text, so a def or a field the writer leaves out is missing from both sides of
/// that comparison and hashes equal. Reading the defs themselves is what catches it
/// (work/m3-acceptance/goal.md, "The round trip remains in the full gate").
/// </summary>
public class ContentRoundTripTests
{
    [Test]
    public void RoundTrip_OfTheSampleBasePack_LoadsEveryDefAgainUnderTheSameNameAndSlot()
    {
        using var folder = PackFolder.Create();
        var defTypes = Registered();
        using var written = WrittenRoundTrip.Of(BasePack.Folder, defTypes, folder.PathOf("written"));

        Assert.Multiple(() =>
        {
            Assert.That(SlotsOf(written.After), Is.EqualTo(SlotsOf(written.Before)));
            Assert.That(written.After.Database!.Count, Is.EqualTo(written.Before.Database!.Count));
            Assert.That(written.After.ReferencesResolved, Is.EqualTo(written.Before.ReferencesResolved));
            Assert.That(written.After.DefsChecked, Is.EqualTo(written.Before.DefsChecked));
        });
    }

    [Test]
    public void RoundTrip_OfTheSampleBasePack_LoadsEveryFieldOfEveryDefWithTheSameValue()
    {
        using var folder = PackFolder.Create();
        var defTypes = Registered();
        using var written = WrittenRoundTrip.Of(BasePack.Folder, defTypes, folder.PathOf("written"));

        Assert.Multiple(() =>
        {
            Assert.That(Fields(written.After, defTypes), Is.EqualTo(Fields(written.Before, defTypes)));
            Assert.That(Fields(written.Before, defTypes), Is.Not.Empty);
        });
    }

    /// <summary>
    /// Every def's name and the slot the database gave it, by name: a slot is the dense ID a reference and a
    /// save carry, so content that reloads under another slot is content a save would read as another def.
    /// </summary>
    private static string[] SlotsOf(ContentLoad load) =>
    [
        .. load.Defs
            .OrderBy(def => def.Id.ToString(), StringComparer.Ordinal)
            .Select(def => load.Database!.TryGetSlot(def.Id, out var slot)
                ? Invariant($"{def.Id} at slot {slot}")
                : Invariant($"{def.Id} has no slot")),
    ];

    /// <summary>
    /// Every field of every def as the engine prints it: the def, the field's path, what it holds, its value
    /// and, for a reference, the slot it points at. The defs are walked in slot order rather than in the
    /// order the load left them, because that order is the order the files were read in and the written form
    /// is one file a pack; the pack, file and line each value came from are left out for the same reason,
    /// since the second load's values come from the written files.
    /// </summary>
    private static string[] Fields(ContentLoad load, DefTypeRegistry defTypes) =>
    [
        .. load.Defs
            .OrderBy(def => load.Database!.TryGetSlot(def.Id, out var slot) ? slot : int.MaxValue)
            .SelectMany(def => DefPrinter.FieldsOf(def, defTypes).Select(
                field => Invariant(
                    $"{def.Id} {field.Path} {field.Kind} {field.Value} -> {field.Reference.DenseId}"))),
    ];

    private static DefTypeRegistry Registered() => ModuleDefTypes.Of(new SampleModule(), new EngineDefsModule());

    /// <summary>
    /// One round trip held open: the load of the packs as they are committed, and the load of the canonical
    /// def files written from it. Both pack sets stay open until the comparison is done, because a load
    /// reads the files of the set it came from.
    /// </summary>
    private sealed class WrittenRoundTrip : IDisposable
    {
        private readonly PackSet _first;
        private readonly PackSet _second;

        private WrittenRoundTrip(PackSet first, PackSet second, ContentLoad before, ContentLoad after)
        {
            _first = first;
            _second = second;
            Before = before;
            After = after;
        }

        /// <summary>The load of <c>source</c> itself.</summary>
        public ContentLoad Before { get; }

        /// <summary>The load of the canonical def files written from <see cref="Before"/>.</summary>
        public ContentLoad After { get; }

        public static WrittenRoundTrip Of(string source, DefTypeRegistry defTypes, string into)
        {
            var first = PackSet.Open([source]);
            var before = LoadOf(first, defTypes);
            CanonicalContent.Of(before, first, defTypes).WriteTo(into);

            // A folder per pack of the load, named by the pack the defs were declared in (CanonicalContent).
            var second = PackSet.Open([.. Directory.GetDirectories(into).Order(StringComparer.Ordinal)]);
            return new WrittenRoundTrip(first, second, before, LoadOf(second, defTypes));
        }

        public void Dispose()
        {
            _first.Dispose();
            _second.Dispose();
        }

        private static ContentLoad LoadOf(PackSet packs, DefTypeRegistry defTypes)
        {
            Assert.That(
                packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
            var load = ContentLoad.Of(packs, defTypes, new RuleValueCatalogue([]));
            Assert.That(
                load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
            Assert.That(load.Database, Is.Not.Null);
            return load;
        }
    }
}
