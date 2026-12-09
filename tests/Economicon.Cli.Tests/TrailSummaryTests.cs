// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The summary <c>econ hash-trail --json</c> prints: one entry per section of the trail that was written,
/// read back from the bytes that landed in the file, so what the summary says and what CI compares can never
/// disagree (questions.md, A4).
/// </summary>
public class TrailSummaryTests
{
    private const string Trail = "engine";

    private const string Path = "/tmp/trail.txt";

    // Two sections, the first of two lines: the shape of a real trail, short enough that its folds can be
    // computed outside this code (tmp/t7/fold.py).
    private const string FirstSection = "engine:a";
    private const string SecondSection = "engine:b";

    private static readonly byte[] Bytes = Encoding.UTF8.GetBytes(
        "engine:a one ok 0000000000000001\nengine:a fold 2 00000000000000ff\nengine:b two ok 0000000000000002\n");

    // FNV-1a 64 over each section's own bytes, line feeds and all, computed by a reference of its own
    // (tmp/t7/fold.py, progress.md T7).
    private const string FirstFingerprint = "af2f246a2025048b";
    private const string SecondFingerprint = "39ecd0e6d4202221";

    private static readonly string[] BothSections = [FirstSection, SecondSection];

    private static readonly int[] TheirLines = [2, 1];

    private static readonly string[] BothFingerprints = [FirstFingerprint, SecondFingerprint];

    [Test]
    public void Of_ATrailOfTwoSections_NamesEachSectionInTheOrderItWasWritten()
    {
        var summary = TrailSummary.Of(Trail, Path, Bytes);

        Assert.That(
            summary.Sections.Select(section => section.Section), Is.EqualTo(BothSections));
    }

    [Test]
    public void Of_ASectionOfTwoLines_CountsBothOfThem()
    {
        var summary = TrailSummary.Of(Trail, Path, Bytes);

        Assert.That(summary.Sections.Select(section => section.Lines), Is.EqualTo(TheirLines));
    }

    // The number a mismatch is read off: a section whose bytes moved folds differently, and a section whose
    // bytes did not keeps its number, however the sections beside it changed.
    [Test]
    public void Of_ASectionsFingerprint_IsTheFoldOfThatSectionsBytesAlone()
    {
        var summary = TrailSummary.Of(Trail, Path, Bytes);

        Assert.That(
            summary.Sections.Select(section => section.Fingerprint), Is.EqualTo(BothFingerprints));
    }

    [Test]
    public void Of_ASectionWrittenAfterAnother_FoldsTheSameAsItWouldAlone()
    {
        var alone = TrailSummary.Of(Trail, Path, Encoding.UTF8.GetBytes("engine:b two ok 0000000000000002\n"));

        Assert.That(alone.Sections.Single().Fingerprint, Is.EqualTo(SecondFingerprint));
    }

    [Test]
    public void Of_TheTrailAndThePath_AreTheOnesItWasGiven()
    {
        var summary = TrailSummary.Of(Trail, Path, Bytes);

        Assert.Multiple(() =>
        {
            Assert.That(summary.Trail, Is.EqualTo(Trail));
            Assert.That(summary.Path, Is.EqualTo(Path));
        });
    }

    // The boundary: a file whose last line was cut off is not a trail, and saying so beats summarizing bytes
    // nobody wrote (docs/agents/workflow.md, *Keep the goal the size it was approved at*).
    [Test]
    public void Of_BytesWhoseLastLineHasNoLineFeed_SaysThatIsNotALine()
    {
        var cutOff = Encoding.UTF8.GetBytes("engine:a one ok 0000000000000001");

        Assert.That(
            () => TrailSummary.Of(Trail, Path, cutOff),
            Throws.ArgumentException.With.Message.Contains("line feed"));
    }

    [Test]
    public void Of_ALineThatNamesNoSection_SaysSo()
    {
        var nameless = Encoding.UTF8.GetBytes("nameless\n");

        Assert.That(
            () => TrailSummary.Of(Trail, Path, nameless),
            Throws.ArgumentException.With.Message.Contains("nameless"));
    }
}
