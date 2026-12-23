// SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The reference pictures every machine's captures are compared against (<c>.github/sample-references</c>)
/// and the provenance committed beside each of them (work/m4-sample-ci/goal.md, *Done when*, "Six stored
/// references and a stated comparison rule"). A reference nobody can trace is one nobody can judge: these
/// hold each picture to the capture specification it was taken at and to the run that drew it, and hold the
/// folder to exactly the machines CI compares on, so a machine without a reference of its own cannot be
/// quietly left comparing against nothing.
/// </summary>
/// <remarks>Slow: the machines are read by running the workflow's own script, which starts pwsh.</remarks>
[Category("Slow")]
public class SampleReferenceTests
{
    // The capture specification the references are taken at (.github/sample-capture.ps1). A reference drawn
    // at any other size, seed or tick is not the picture CI captures and compares.
    private const int ReferenceWidth = 2560;
    private const int ReferenceHeight = 1440;
    private const int CaptureSeed = 1;
    private const long CaptureTick = 120;

    private static readonly string[] Variants = ["base", "modded"];

    private static readonly string References =
        Path.Combine(Worktree.Root, ".github", "sample-references");

    [Test]
    public async Task SampleReferences_AreCommittedForEveryMachineThatCaptures_InBothVariants()
    {
        var expected = await ExpectedNamesAsync();

        Assert.Multiple(() =>
        {
            foreach (var name in expected)
            {
                var picture = Path.Combine(References, $"{name}.png");
                Assert.That(File.Exists(picture), Is.True, $"a committed reference for {name}");
                var drawn = new PngDecoder().Read(File.ReadAllBytes(picture), picture);
                Assert.That(
                    (drawn.Width, drawn.Height),
                    Is.EqualTo((ReferenceWidth, ReferenceHeight)),
                    $"{name} is not the size the captures are taken at");
            }
        });
    }

    [Test]
    public async Task SampleReferenceProvenance_SaysWhereEachPictureCameFrom_AndAnswersForThatPicture()
    {
        var expected = await ExpectedNamesAsync();

        Assert.Multiple(() =>
        {
            foreach (var name in expected)
            {
                var written = Path.Combine(References, $"{name}.provenance.json");
                Assert.That(File.Exists(written), Is.True, $"provenance for {name}");
                using var provenance = JsonDocument.Parse(File.ReadAllText(written));
                AssertProvenance(provenance.RootElement, name);
            }
        });
    }

    // Anything else in the folder is a reference no machine compares against, or a machine's leftovers after
    // it stopped capturing: either way it would sit there looking like evidence nobody reads.
    [Test]
    public async Task SampleReferences_HoldNothingBeyondThosePicturesAndTheirProvenance()
    {
        var expected = await ExpectedNamesAsync();
        string[] belongs =
        [
            .. expected.Select(name => $"{name}.png"),
            .. expected.Select(name => $"{name}.provenance.json"),
        ];

        var found = Directory.GetFiles(References).Select(Path.GetFileName).ToArray();

        Assert.That(found, Is.EquivalentTo(belongs));
    }

    private static void AssertProvenance(JsonElement provenance, string name)
    {
        var trail = name["sample-".Length..name.LastIndexOf('-')];
        var variant = name[(name.LastIndexOf('-') + 1)..];
        var picture = Path.Combine(References, $"{name}.png");
        var bytes = File.ReadAllBytes(picture);
        var capture = provenance.GetProperty("capture");

        // Which machine it came from, in the same words the file name and the matrix use, so no reference can
        // be read as another system's.
        Assert.That(
            $"{Text(provenance, "system")}-{Text(provenance, "architecture")}",
            Is.EqualTo(trail),
            $"{name} records a machine other than the one its name says");
        Assert.That(Text(provenance, "picture"), Is.EqualTo($"{name}.png"));

        // The backend that drew it and the revision it was drawn from: what a later difference is diagnosed
        // against before anybody replaces a reference.
        Assert.That(Text(provenance, "gpuBackend"), Is.Not.Empty);
        Assert.That(Text(provenance, "revision"), Has.Length.EqualTo(40));

        // The capture specification, written out rather than referred to, so a reference taken at another
        // seed, size or tick than CI captures at cannot pass unnoticed.
        Assert.That(capture.GetProperty("seed").GetInt32(), Is.EqualTo(CaptureSeed));
        Assert.That(capture.GetProperty("tick").GetInt64(), Is.EqualTo(CaptureTick));
        Assert.That(capture.GetProperty("width").GetInt32(), Is.EqualTo(ReferenceWidth));
        Assert.That(capture.GetProperty("height").GetInt32(), Is.EqualTo(ReferenceHeight));
        Assert.That(capture.GetProperty("variant").GetString(), Is.EqualTo(variant));
        Assert.That(
            capture.GetProperty("press").GetBoolean(),
            Is.EqualTo(string.Equals(variant, "modded", StringComparison.Ordinal)),
            $"{name} records a press the capture of that variant does not make");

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

    /// <summary>Both variants of every machine CI compares on.</summary>
    private static async Task<string[]> ExpectedNamesAsync()
    {
        var trails = await CiMachines.TrailsThatCaptureAsync();
        Assert.That(trails, Is.Not.Empty, "machines that capture the sample scene");

        return [.. trails.SelectMany(trail => Variants.Select(variant => $"sample-{trail}-{variant}"))];
    }
}
