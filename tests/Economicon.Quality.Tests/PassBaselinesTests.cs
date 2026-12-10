// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Cli;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a real econ measured as a pass of a comparison makes of the folder it was run in. A pass is given a
/// baseline file nothing is at (<see cref="BenchPass"/>), so the <c>benchmarks/baselines.jsonl</c> of that
/// folder takes no part in a comparison, however broken it is - which is how an A/B run on a machine whose
/// file had one junk line in it died at exit 3 in its first pair (work/bench-ab/progress.md, T17).
/// </summary>
/// <remarks>
/// Against an optimised econ, because econ refuses to measure a build that was not optimised and these tests
/// run in Debug too: this repository's own HEAD, built in Release by the cache that builds a base build
/// (<see cref="BaseBuildCache"/>). Run as a process rather than through <see cref="BenchPass"/>, because a
/// pass inherits the folder econ was run in and only a process of its own can be given another.
/// <para>
/// The econ measured here is built from the <c>HEAD</c> commit and not from the working tree, so what these
/// tests catch, they catch one commit late: the rule they rest on - that a path nothing is at means no
/// baselines rather than an error - is pinned before a commit by <c>BaselineFileTests.ReadFrom_NoFileYet…</c>
/// in the fast tier, and the command line a pass is given by <c>BenchPassTests</c>. Building the working
/// tree's own econ instead would share <c>src/Economicon.Cli/obj</c> with the gate's build, which is how two
/// builds in one folder left one of them failing on the econ.dll the other was writing
/// (work/bench-ab/progress.md, T5).
/// </para>
/// </remarks>
[Category("Slow")]
public class PassBaselinesTests
{
    // Design section 9: 1 a scenario failed, 3 an engine error.
    private const int ScenarioFailed = 1;
    private const int EngineError = 3;

    /// <summary>
    /// A cold base build measured 4.0 s on the owner's PC inside the agent job (work/bench-ab/progress.md,
    /// T5). Two minutes is for a machine that has to restore packages first.
    /// </summary>
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Long enough for the build to start the runtime cold and measure the whole <c>engine</c> suite. That
    /// pass was about a second when this was written (work/bench-ab/progress.md, T3), was 16.4 s when the
    /// suite had eight scenarios (work/m2-field-images/progress.md, T7) and is 18.5 s with the ten it has
    /// now, two of which load content off the disk (work/m3-defs-binding/progress.md, T9). A hosted CI
    /// runner is several times slower again, which is where thirty seconds and then two minutes stopped
    /// healthy passes - the macOS job of this branch stopped one here. Five minutes is what
    /// <c>BenchComparison</c> allows one pass in production, for the reason it gives: a suite is as long as
    /// whoever declared it made it, so this is a stuck-detector and not a budget.
    /// </summary>
    private static readonly TimeSpan RunTimeout = TimeSpan.FromMinutes(5);

    private string _builds = null!;
    private string _econ = null!;

    [OneTimeSetUp]
    public void BuildAnOptimisedEcon()
    {
        _builds = Directory.CreateDirectory(
                Path.Combine(
                    Path.GetTempPath(), "economicon-pass-baseline-tests", Guid.NewGuid().ToString("N")))
            .FullName;
        _econ = new BaseBuildCache(Worktree.Root, _builds, BuildTimeout).Of("HEAD").Econ;
    }

    [OneTimeTearDown]
    public void RemoveTheBuild() => FolderRemoval.Delete(_builds);

    [Test]
    public async Task APass_GivenABaselineFileNothingIsAt_InAFolderWhoseOwnBaselinesCannotBeRead_Measures()
    {
        using var folder = ScratchFolder.Create();
        var cannotBeRead = TheFoldersOwnBaselines(folder);

        var run = await RunInAsync(
            folder, "bench", "engine", "--json", "--baselines", folder.PathOf("nothing-is-at-this.jsonl"));

        Assert.That(File.Exists(cannotBeRead), Is.True, "the file this run must ignore has to be there");
        Assert.That(run.StandardError, Is.Empty);
        using var report = JsonDocument.Parse(run.StandardOutput);
        Assert.That(
            report.RootElement.GetProperty("scenarios").EnumerateArray()
                .Select(static scenario => scenario.GetProperty("scenario").GetString()),
            Does.Contain("engine:diag-load"));

        // One, and not nothing: the baseline it was given is missing, which is a failure of the pass and the
        // verdict of nothing in a comparison (work/bench-ab/questions.md, A3).
        Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
    }

    // The hazard itself, so the test above cannot be passing on a file that was readable after all: the same
    // econ in the same folder, given no baseline file of its own, reads that one and gets no further.
    [Test]
    public async Task ARun_WithNoBaselineFileNamed_InAFolderWhoseBaselinesCannotBeRead_ExitsThreeSayingSo()
    {
        using var folder = ScratchFolder.Create();
        var cannotBeRead = TheFoldersOwnBaselines(folder);

        var run = await RunInAsync(folder, "bench", "engine", "--json");

        Assert.That(run.StandardError, Does.Contain($"Cannot read '{cannotBeRead}' as baselines"));
        Assert.That(run.StandardOutput, Is.Empty);
        Assert.That(run.ExitCode, Is.EqualTo(EngineError));
    }

    // The default baseline file of a folder econ is run in, holding what is not a baseline: the shape of the
    // owner's own file on the day an A/B run died on it.
    private static string TheFoldersOwnBaselines(ScratchFolder folder)
    {
        Directory.CreateDirectory(folder.PathOf("benchmarks"));
        return folder.Write(Path.Combine("benchmarks", "baselines.jsonl"), "not a baseline at all\n");
    }

    // Through the dotnet on the path, as a pass is: econ's own launcher looks for a global .NET install.
    private Task<CommandResult> RunInAsync(ScratchFolder folder, params string[] arguments) =>
        Command.RunAsync(folder.Root, RunTimeout, "dotnet", [_econ, .. arguments]);
}
