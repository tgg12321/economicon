// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// CI's content check of the packs the engine ships (<c>.github/sample-validation.ps1</c>), run the way CI
/// runs it. The step exists to prove the sample base pack, and that pack under the sample data mod, load with
/// their defs checked, their packs in load order and their fingerprint whole
/// (work/m3-acceptance/goal.md, *Done when*, "Samples validated in CI"), so the ways it could go green having
/// proved none of that - a load that exited red, a run that only opened the manifests, a pack listed with no
/// reason for its place, a fingerprint missing one of its parts - are tested here against a stand-in build
/// rather than left to one CI run to show.
/// </summary>
[Category("Slow")]
public class SampleValidationTests
{
    private const int Held = 0;
    private const int Refused = 1;

    /// <summary>Two loads of the sample packs and starting pwsh; two minutes means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    // econ.dll is beside these tests because the project references Economicon.Cli, so it is the one the
    // solution build produced in this configuration, with the module catalog the shipped binary has.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private static readonly string Script = Path.Combine(Worktree.Root, ".github", "sample-validation.ps1");

    private static readonly string BasePack = Path.Combine(Worktree.Root, "samples", "SampleBasePack", "pack");

    // Found on disk rather than named: a test that spelled the data pack out would be a file that knows the
    // mod, and no file but the pack's own may be one (SamplePackNamesTests). Bringing files and no code is
    // what a data mod is, but it no longer picks this one out on its own - another sample ships a data mod
    // of its own game - so the pack it changes is what tells them apart.
    private static string DataMod => TheSamplesThatChangeTheBasePackWithoutCode()[0];

    // What the real build prints for each of the two loads, captured once: the stand-in cases below start
    // from the real report and take one thing out of it, so no case can pass over a shape econ never writes.
    private string _basePackReport = string.Empty;
    private string _moddedReport = string.Empty;

    [OneTimeSetUp]
    public async Task CaptureWhatTheRealBuildReports()
    {
        _basePackReport = await ValidateAsync(BasePack);
        _moddedReport = await ValidateAsync(BasePack, DataMod);
    }

    [Test]
    public async Task SampleValidation_OverTheShippedPacks_ExitsZero_AndAccountsForBothLoads()
    {
        var held = await ValidateSamplesAsync("dotnet", Econ);

        Assert.Multiple(() =>
        {
            Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
            Assert.That(held.StandardOutput, Does.Contain(SampleFingerprintLines.BasePack));
            Assert.That(held.StandardOutput, Does.Contain(SampleFingerprintLines.BasePackAndDataMod));

            // The second pack of the modded load, with the reason it sits after the pack it depends on, and
            // that the defs were checked. The pack itself goes unnamed here; see DataMod above.
            Assert.That(held.StandardOutput, Does.Contain("follows-dependency after sample"));
            Assert.That(held.StandardOutput, Does.Contain("defs checked"));

            // The fingerprint and the three parts it is folded from.
            Assert.That(held.StandardOutput, Does.Contain("value=0x"));
            Assert.That(held.StandardOutput, Does.Contain("module=sample:base/1.0.0"));
            Assert.That(held.StandardOutput, Does.Contain("hash=0x"));
        });
    }

    // Each case takes one of the things the step is red without out of what the build prints. A step that
    // stopped checking that thing would go green over the same output, which is the whole way this gate can
    // rot: the script has to say which load, and what about it, is not there any more.
    [TestCase("\"errors\":{\"total\":0", "\"errors\":{\"total\":2", "2 content error")]
    [TestCase("\"defsChecked\":true", "\"defsChecked\":false", "without checking the defs")]
    [TestCase("\"reason\":\"id-tie-break\"", "\"reason\":\"\"", "no reason")]
    [TestCase("\"follows\":\"sample\"", "\"follows\":\"elsewhere\"", "elsewhere")]
    [TestCase("\"packs\":{\"total\":1", "\"packs\":{\"total\":2", "pack folder")]
    [TestCase(
        "\"packs\":[{\"id\":\"sample\",\"version\":\"1.0.0\"}],\"modules\"",
        "\"packs\":[],\"modules\"",
        "no pack in it")]
    [TestCase("\"modules\":[{", "\"modules\":[],\"left\":[{", "no module in it")]
    [TestCase("\"fingerprint\":{\"value\":\"", "\"fingerprint\":{\"value\":null,\"left\":\"", "no fingerprint")]
    [TestCase("\"contentHash\":\"", "\"contentHash\":null,\"left\":\"", "no content hash")]
    [TestCase("\"shown\":[{\"type\":", "\"shown\":[],\"left\":[{\"type\":", "no def with its pack, file and line")]
    public async Task SampleValidation_WhenABuildStopsReportingOneOfTheThingsChecked_ExitsRed_AndNamesIt(
        string reported, string insteadOf, string says)
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, reported, insteadOf, exitCode: Held);

        var refused = await ValidateSamplesAsync(standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain(says));
        });
    }

    // The exit code is its own check: a build that printed a whole, sound report and still exited red failed
    // at something the report does not carry, and the step must not read past that.
    [Test]
    public async Task SampleValidation_WhenALoadExitsRedOverASoundReport_ExitsRed_AndNamesTheExitCode()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, "\"ok\":true", "\"ok\":true", exitCode: 3);

        var refused = await ValidateSamplesAsync(standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("exited 3"));
        });
    }

    // The finder below takes the first pack it matches. A second data mod of this base pack committed
    // beside the one on disk would leave it a choice to make, which is a failure here rather than a load of
    // whichever folder the file system named first.
    [Test]
    public void TheSamplesThatChangeTheBasePackWithoutCode_AreOnePack()
    {
        var found = TheSamplesThatChangeTheBasePackWithoutCode();

        Assert.That(found, Has.Length.EqualTo(1), string.Join(", ", found));
    }

    [Test]
    public async Task SampleValidation_WhenTheBuildCannotRun_ExitsRed()
    {
        using var folder = ScratchFolder.Create();

        var refused = await ValidateSamplesAsync("dotnet", folder.PathOf("no-such-econ.dll"));

        Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
    }

    /// <summary>
    /// A stand-in build: it prints what the real one printed for a load of that many packs, with one thing
    /// replaced, and exits with the code given. Nothing but the two reports and the exit code is pretended.
    /// </summary>
    private string WriteStandIn(ScratchFolder folder, string reported, string insteadOf, int exitCode)
    {
        folder.Write("load-1.json", _basePackReport.Replace(reported, insteadOf, StringComparison.Ordinal));
        folder.Write("load-2.json", _moddedReport.Replace(reported, insteadOf, StringComparison.Ordinal));

        return folder.Write(
            "stand-in-econ.ps1",
            """
            $packs = @($args | Where-Object { $_ -notlike '-*' -and $_ -ne 'content' -and $_ -ne 'validate' })
            Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot "load-$($packs.Count).json")
            exit EXIT
            """.Replace("EXIT", exitCode.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
    }

    private static Task<CommandResult> ValidateSamplesAsync(string econ, string? assembly = null) =>
        Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            [
                "-NoProfile",
                "-File",
                Script,
                "-Econ",
                econ,
                .. assembly is null ? Array.Empty<string>() : new[] { "-Assembly", assembly },
            ]);

    /// <summary>What the real build prints over these packs, which every stand-in report starts from.</summary>
    private static async Task<string> ValidateAsync(params string[] packs)
    {
        var validate = await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [Econ, "content", "validate", .. packs, "--json"]);

        Assert.That(validate.ExitCode, Is.EqualTo(Held), validate.Output);
        return validate.StandardOutput;
    }

    /// <summary>
    /// The pack folder of every sample that changes the base pack above and brings no code of its own: a
    /// sample folder with a manifest, no project beside it, and the base pack's ID among the packs its
    /// manifest depends on. The repo commits one of those; that it is one is a test above.
    /// </summary>
    private static string[] TheSamplesThatChangeTheBasePackWithoutCode()
    {
        var basePack = DeclaredIn(BasePack).Id;
        return
        [
            .. Directory
                .EnumerateDirectories(Path.Combine(Worktree.Root, "samples"))
                .Where(sample => !Directory.EnumerateFiles(sample, "*.csproj").Any())
                .Select(sample => Path.Combine(sample, "pack"))
                .Where(pack => System.IO.File.Exists(Path.Combine(pack, PackManifest.FileName)))
                .Where(pack => DeclaredIn(pack).Dependencies.Any(
                    dependency => string.Equals(dependency.Id, basePack, StringComparison.Ordinal))),
        ];
    }

    /// <summary>What a pack folder's manifest declares, read with the engine's own reader.</summary>
    private static PackManifest DeclaredIn(string pack) => PackManifest
        .Read(pack, System.IO.File.ReadAllBytes(Path.Combine(pack, PackManifest.FileName)))
        .Manifest!;
}
