// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// What writing the canonical form costs in memory, against the text it produces: the writer builds that text
/// once in a builder and hands it out as a string, so a few bytes a character is all it may take, whether the
/// defs go in one file or are cut into several (work/m3-fingerprint/progress.md, T11).
/// </summary>
// GC.GetAllocatedBytesForCurrentThread counts one thread, so nothing else NUnit starts may run beside this.
[NonParallelizable]
public class CanonicalDefSplittingAllocationTests
{
    private const int Defs = 100;
    private const int LabelRepeats = 1600;
    private const int LabelsPerDef = 4;
    private const int SplitThreshold = 256 * 1024;

    // Building the text once and handing it out as a string is four bytes a character; this leaves room for
    // the fields of a def beside its text, and for the one copy that cutting the text into files costs.
    private const int BytesAllowedPerCharacter = 8;
    private static readonly RuleValueCatalogue RuleValues = new([]);

    // The bug this catches is a writer that builds the text more than once - as the splitting did when it gave
    // every def a builder of its own, substringed the result and joined the bodies, which took the content
    // fingerprint of 24,500 defs from 947 MB to 2.01 GB (progress.md, T11).
    [TestCase(SplitThreshold, 13)]
    [TestCase(int.MaxValue, 1)]
    public void Of_DefsWrittenCanonically_AllocatesAFewBytesPerCharacterItWrites(int threshold, int defsFiles)
    {
        using var source = SourceFolder();
        using var packs = PackSet.Open([source.PathOf("split")]);
        Assert.That(packs.Errors, Is.Empty);
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        var load = ContentLoad.Of(packs, registry, RuleValues);
        Assert.That(load.Errors, Is.Empty);
        var written = CanonicalContent.Of(load, packs, registry, threshold);
        Assert.That(written.Files.Length - 1, Is.EqualTo(defsFiles));
        var characters = written.Files.Sum(file => file.Text.Length);

        var allocated = Allocation.Measure(1, 1, _ => CanonicalContent.Of(load, packs, registry, threshold));

        Assert.That(
            allocated,
            Is.LessThan((long)characters * BytesAllowedPerCharacter),
            FormattableString.Invariant(
                $"{allocated} B for {characters} characters over {defsFiles} files: {Each(allocated, characters)}"));
    }

    private static string Each(long allocated, int characters) =>
        FormattableString.Invariant($"{(double)allocated / characters:F1} bytes a character");

    private static TestFolder SourceFolder()
    {
        var folder = TestFolder.Create();
        folder.Write("split/pack.json", """
            { "id": "split", "version": "1.0.0", "gameVersions": "(,)" }
            """);
        var defs = Enumerable.Range(1, Defs).Select(GroupText);
        folder.Write("split/defs/source.json", "[" + string.Join(",", defs) + "]");
        return folder;
    }

    // Defs whose text is most of what the writer produces, so what the measurement reports is the cost of
    // that text and not of the fields around it.
    private static string GroupText(int index)
    {
        var label = string.Concat(Enumerable.Repeat("caf\u00e9", LabelRepeats));
        var labels = string.Join(", ", Enumerable.Range(0, LabelsPerDef).Select(part => $"\"{part}{label}\""));
        return $$"""
            { "type": "sample:group", "id": "split:group-{{index}}", "members": [], "measures": [],
              "labels": [{{labels}}], "flags": [], "rates": [] }
            """;
    }
}
