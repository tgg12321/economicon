// SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The reference pictures the sample screen's captures are compared against
/// (<c>.github/sample-screen-references</c>) and the provenance committed beside each of them
/// (work/m5-sample-screen/goal.md, T7). A reference nobody can trace is one nobody can judge: these hold
/// each picture to the case it was taken at and to the run that drew it, hold a machine to all five of
/// its cases, and keep a picture no machine compares against from sitting in the folder looking like
/// evidence.
/// </summary>
/// <remarks>Slow: the machines are read by running the workflow's own script, which starts pwsh.</remarks>
[Category("Slow")]
public class SampleScreenReferenceTests
{
    /// <summary>
    /// The five cases and the one specification each is captured at
    /// (<c>.github/sample-screen-capture.ps1</c>). A reference drawn at any other size, scale or set of
    /// packs is not the picture CI captures and compares.
    /// </summary>
    private static readonly Specification[] Cases =
        [
            new("fullhd", 1920, 1080, "1", 100, "1/1", "base"),
            new("quadhd", 2560, 1440, "4/3", 100, "4/3", "base"),
            new("ultrahd", 3840, 2160, "2", 100, "2/1", "base"),
            new("playerscaled", 1920, 1080, "1", 125, "5/4", "base"),
            new("modded", 1920, 1080, "1", 100, "1/1", "modded"),
            new("codemod", 1920, 1080, "1", 100, "1/1", "base"),
        ];

    /// <summary>The tick every reference shows, which is the tick the helper captures at.</summary>
    private const long CaptureTick = 120;

    private static readonly string References =
        Path.Combine(Worktree.Root, ".github", "sample-screen-references");

    // A machine that captures and has no reference for one of the six cases is a machine whose comparison
    // has nothing to compare with, which is a red step in CI and no reference here to fix it with. Read from
    // the machines that capture, not from the folder, so a machine missing all six is caught too.
    [Test]
    public async Task SampleScreenReferences_AreCommittedForEveryCase_OfEveryMachineTheCheckCapturesOn()
    {
        var trails = await CiMachines.TrailsThatCaptureAsync();
        Assert.That(trails, Is.Not.Empty, "machines that capture the screen");

        Assert.Multiple(() =>
        {
            foreach (var trail in trails)
            {
                var found = Cases
                    .Where(specification => File.Exists(PictureOf(trail, specification.Case)))
                    .Select(specification => specification.Case);

                Assert.That(found, Is.EquivalentTo(Cases.Select(specification => specification.Case)), trail);
            }
        });
    }

    // The picture's own pixels: a reference of another size is not the capture's picture, and the comparison
    // would say only that two pictures differ.
    [Test]
    public void SampleScreenReferences_AreTheSizeTheirCaseIsCapturedAt()
    {
        Assert.Multiple(() =>
        {
            foreach (var (name, specification) in Committed())
            {
                var picture = Path.Combine(References, $"{name}.png");
                var drawn = new PngDecoder().Read(File.ReadAllBytes(picture), picture);

                Assert.That(
                    (drawn.Width, drawn.Height),
                    Is.EqualTo((specification.Width, specification.Height)),
                    $"{name} is not the size its case is captured at");
            }
        });
    }

    [Test]
    public void SampleScreenReferenceProvenance_SaysWhereEachPictureCameFrom_AndAnswersForThatPicture()
    {
        Assert.Multiple(() =>
        {
            foreach (var (name, specification) in Committed())
            {
                var written = Path.Combine(References, $"{name}.provenance.json");
                Assert.That(File.Exists(written), Is.True, $"provenance for {name}");
                using var provenance = JsonDocument.Parse(File.ReadAllText(written));
                AssertProvenance(provenance.RootElement, name, specification);
            }
        });
    }

    // Anything else in the folder is a reference no machine compares against, or a machine's leftovers after
    // it stopped capturing: either way it would sit there looking like evidence nobody reads.
    [Test]
    public void SampleScreenReferences_HoldNothingBeyondThosePicturesAndTheirProvenance()
    {
        string[] belongs =
        [
            .. Committed().Select(committed => $"{committed.Name}.png"),
            .. Committed().Select(committed => $"{committed.Name}.provenance.json"),
        ];

        var found = Directory.GetFiles(References).Select(Path.GetFileName).ToArray();

        Assert.That(found, Is.EquivalentTo(belongs));
    }

    // A reference for a machine CI never captures on is a picture nothing is held to, and it would hide that
    // the machine stopped capturing.
    [Test]
    public async Task SampleScreenReferences_AreCommittedOnlyForMachinesTheCheckCapturesOn()
    {
        var capturing = await CiMachines.TrailsThatCaptureAsync();
        Assert.That(capturing, Is.Not.Empty, "machines that capture");

        Assert.That(TrailsCovered(), Is.SubsetOf(capturing));
    }

    private static void AssertProvenance(JsonElement provenance, string name, Specification specification)
    {
        var trail = TrailOf(name);
        var picture = Path.Combine(References, $"{name}.png");
        var bytes = File.ReadAllBytes(picture);
        var capture = provenance.GetProperty("capture");

        // Which machine and which case it came from, in the same words the file name, the matrix and the
        // helper use, so no reference can be read as another system's or another case's.
        Assert.That(
            $"{Text(provenance, "system")}-{Text(provenance, "architecture")}",
            Is.EqualTo(trail),
            $"{name} records a machine other than the one its name says");
        Assert.That(Text(provenance, "case"), Is.EqualTo(specification.Case));
        Assert.That(Text(provenance, "picture"), Is.EqualTo($"{name}.png"));

        // The card and the backend that drew it and the revision it was drawn from: what a later difference
        // is diagnosed against before anybody replaces a reference.
        Assert.That(Text(provenance, "gpuBackend"), Is.Not.Empty);
        Assert.That(Text(provenance, "gpu"), Is.Not.Empty);
        Assert.That(Text(provenance, "revision"), Has.Length.EqualTo(40));

        // The capture specification, written out rather than referred to, so a reference taken at another
        // size, scale or tick than CI captures at cannot pass unnoticed.
        Assert.That(Text(capture, "helper"), Is.EqualTo(".github/sample-screen-capture.ps1"));
        Assert.That(capture.GetProperty("tick").GetInt64(), Is.EqualTo(CaptureTick));
        Assert.That(capture.GetProperty("width").GetInt32(), Is.EqualTo(specification.Width));
        Assert.That(capture.GetProperty("height").GetInt32(), Is.EqualTo(specification.Height));
        Assert.That(Text(capture, "displayScale"), Is.EqualTo(specification.DisplayScale));
        Assert.That(capture.GetProperty("playerScale").GetInt32(), Is.EqualTo(specification.PlayerScale));
        Assert.That(Text(capture, "scale"), Is.EqualTo(specification.Scale));
        Assert.That(Text(capture, "variant"), Is.EqualTo(specification.Variant));
        Assert.That(capture.GetProperty("publicationTick").GetInt64(), Is.EqualTo(CaptureTick));

        // The arguments as the helper passes them, so the picture can be drawn again by hand from the
        // provenance alone.
        Assert.That(
            Text(capture, "arguments"),
            Is.EqualTo(
                $"--tick {CaptureTick} --size {specification.Width}x{specification.Height} "
                + $"--display-scale {specification.DisplayScale} --player-scale {specification.PlayerScale} "
                + $"--variant {specification.Variant}"));

        // How the file was obtained and why it is the reference, and the fingerprint that ties the words to
        // this picture: a provenance that no longer answers for the file beside it is not provenance.
        Assert.That(Text(provenance, "obtained"), Is.Not.Empty);
        Assert.That(Text(provenance, "reason"), Is.Not.Empty);
        Assert.That(
            Convert.ToHexStringLower(SHA256.HashData(bytes)),
            Is.EqualTo(Text(provenance, "sha256")),
            $"{name} is not the picture its provenance records");
        Assert.That(provenance.GetProperty("bytes").GetInt64(), Is.EqualTo(bytes.Length));
    }

    private static string Text(JsonElement provenance, string field) =>
        provenance.GetProperty(field).GetString() ?? string.Empty;

    /// <summary>Every reference picture in the folder, with the specification its case is captured at.</summary>
    private static (string Name, Specification Specification)[]
        Committed() =>
    [
        .. TrailsCovered().SelectMany(trail => Cases.Select(specification =>
            ($"screen-{trail}-{specification.Case}", specification))),
    ];

    /// <summary>The machines the folder holds a picture for, read from the pictures themselves.</summary>
    private static string[] TrailsCovered() =>
    [
        .. Directory.GetFiles(References, "screen-*.png")
            .Select(Path.GetFileNameWithoutExtension)
            .Select(name => TrailOf(name!))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];

    private static string TrailOf(string name) =>
        name["screen-".Length..name.LastIndexOf('-')];

    private static string PictureOf(string trail, string sizeCase) =>
        Path.Combine(References, $"screen-{trail}-{sizeCase}.png");

    /// <summary>One case as the capture helper records it: what it is drawn at, and from which packs.</summary>
    private sealed record Specification(
        string Case,
        int Width,
        int Height,
        string DisplayScale,
        int PlayerScale,
        string Scale,
        string Variant);
}
