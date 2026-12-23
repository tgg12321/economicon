// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The committed sample mod, built the only way it can be built: copied out of the checkout into a folder of
/// its own and restored from the packages this checkout packs, which is what a modder's folder on their own
/// disk is (work/m6-sample-mod/goal.md, *Done when*). What the build lays out is the pack a game loads.
/// </summary>
[Category("Slow")]
public class SampleCodeModBuildTests
{
    // The time a content check of one small pack is given, on a PC the owner is gaming on.
    private static readonly TimeSpan CheckTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(3));

    // What the pack holds once the build has laid it out, in path order: the modder's manifest and content
    // file where they wrote them, and the mod's assembly under code/.
    private static readonly string[] TheManifestTheContentFileAndTheAssembly =
    [
        Path.Combine("code", "SampleCodeMod.dll"),
        Path.Combine("defs", "tallies.json"),
        "pack.json",
    ];

    // The econ built beside these tests, which is the content check a player's game would run on the pack.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private ScratchFolder _folder = null!;
    private BuildResult _build = null!;

    [OneTimeSetUp]
    public async Task BuildTheSampleOutsideTheRepositoryAsync()
    {
        _folder = ScratchFolder.CreateOutsideTheRepository();
        _build = await SampleCodeModBuild.InAsync(_folder);
    }

    [OneTimeTearDown]
    public void RemoveTheFolder() => _folder.Dispose();

    [Test]
    public void SampleCodeMod_BuildsFromThePackedFeedAlone()
    {
        // Nothing of this repository is above the copy and nothing in it reaches back in, so the SDK package
        // and the engine packages it brings are the whole of what this build had.
        Assert.Multiple(() =>
        {
            Assert.That(_build.Errors, Is.Empty, _build.Output);
            Assert.That(_build.ExitCode, Is.Zero, _build.Output);
        });
    }

    [Test]
    public void PackTheBuildLaidOut_HoldsTheManifestTheContentFileAndTheAssembly()
    {
        // The pack is what a player installs. The manifest is compared byte for byte because its fields belong
        // to the mod loader and the build may not write or rewrite one (work/m6-mod-sdk/questions.md, A1).
        Assert.Multiple(() =>
        {
            Assert.That(FilesInThePack(), Is.EqualTo(TheManifestTheContentFileAndTheAssembly), _build.Output);
            Assert.That(
                File.ReadAllBytes(Path.Combine(Pack, "pack.json")),
                Is.EqualTo(File.ReadAllBytes(Path.Combine(Worktree.Root, "samples/SampleCodeMod/pack/pack.json"))));
        });
    }

    [Test]
    public async Task PackTheBuildLaidOut_IsAcceptedByTheContentCheckAsync()
    {
        // The point of the layout: what the build produced loads as a pack, under its own ID, in the same
        // program a game runs.
        var validate = await Command.RunAsync(
            Worktree.Root, CheckTimeout, "dotnet", [Econ, "content", "validate", Pack, "--json"]);

        Assert.Multiple(() =>
        {
            Assert.That(validate.ExitCode, Is.Zero, validate.Output);
            Assert.That(validate.StandardOutput, Does.Contain("\"ok\":true"), validate.Output);
            Assert.That(validate.StandardOutput, Does.Contain("\"id\":\"sample.code\""), validate.Output);
        });
    }

    private string Pack => SampleCodeModBuild.PackIn(_folder);

    /// <summary>What that pack folder holds, as paths within it, in path order.</summary>
    private string[] FilesInThePack() =>
        [.. Directory
            .EnumerateFiles(Pack, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Pack, file))
            .Order(StringComparer.Ordinal)];
}
