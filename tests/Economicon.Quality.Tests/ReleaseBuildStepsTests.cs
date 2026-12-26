// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the release job must keep saying: the game packed by the shared packing step, archived, unpacked into
/// an empty folder and played there with no .NET SDK anywhere near it (work/m7-release-build/goal.md,
/// <i>Each one runs</i>). Every other job of this workflow runs the game where the SDK that built it is still
/// on the path and its own build folders are still beside it, so a download that only starts there would
/// leave all of them green and the player with nothing.
/// </summary>
public class ReleaseBuildStepsTests
{
    private const string Job = "release";

    /// <summary>The job that puts every system's two numbers in one place, and the script it runs.</summary>
    private const string NumbersJob = "release-numbers";
    private const string NumbersScript = "release-numbers.ps1";

    /// <summary>The systems the matrix comes from, which is the script that chooses every job's machines.</summary>
    private const string MatrixFromTheMachinesJob = "include: ${{ fromJSON(needs.machines.outputs.release) }}";

    /// <summary>What a run packs always, and what a run packs when it has a Mac (.github/ci-machines.ps1).</summary>
    private static readonly string[] EveryRunsSystems = ["win-x64", "linux-x64"];
    private static readonly string[] EverySystem = [.. EveryRunsSystems, "osx-arm64"];

    /// <summary>The shared packing step, which is the only way this job may produce a build.</summary>
    private const string PackTargets = "quality/Economicon.Pack.targets";

    /// <summary>The game the job packs, named as the project a game repo would name.</summary>
    private const string TheGameProject = "samples/IdleGame.Run/IdleGame.Run.csproj";

    /// <summary>The system of the matrix row, so the job names no system of its own.</summary>
    private const string TheSystem = "${{ matrix.system }}";

    /// <summary>The scripts the job runs the build through: one starts it, the other plays it.</summary>
    private const string StartScript = "release-start.ps1";
    private const string ControlScript = "idle-control.ps1";

    /// <summary>The script that installs the game's two sample mods beside a copy of the build.</summary>
    private const string ModsScript = "release-mods.ps1";

    /// <summary>
    /// The packs the two sample mods are, which the modded run has to report having loaded: the data mod's
    /// two and the C# mod's two (samples/IdleGameMod, samples/IdleGameCodeMod).
    /// </summary>
    private static readonly string[] ThePacksBothModsBring =
        ["idle.mod", "idle.mod.screens", "idle.code", "idle.code.screens"];

    [Test]
    public void ReleaseJob_PacksTheGameWithTheSharedPackingStep()
    {
        var packing = StepsSaying(PackTargets);

        Assert.Multiple(() =>
        {
            Assert.That(packing, Has.Exactly(1).Items, "one step packs the build");
            // The whole path and not a relative one: a relative project is read against the targets file's
            // own folder, so a step naming one would fail with the project sitting right where it says.
            Assert.That(
                packing[0],
                Does.Contain($"EconomiconPackProject=\"${{{{ github.workspace }}}}/{TheGameProject}\""));
            Assert.That(packing[0], Does.Contain($"EconomiconPackSystem={TheSystem}"));
            Assert.That(
                StepsSaying("dotnet publish samples/"),
                Is.Empty,
                "a publish of its own would prove nothing about the step a game repo calls");
        });
    }

    /// <summary>
    /// The build is archived and expanded somewhere else before anything runs it: a folder played where it was
    /// published still has the project's own build output, its packages and its SDK beside it, so nothing it
    /// left behind can be told from what it carries.
    /// </summary>
    [Test]
    public void ReleaseJob_UnpacksTheArchiveIntoAFolderItDidNotPackInto()
    {
        var packedInto = ValueAfter(StepsSaying(PackTargets)[0], "-p:EconomiconPackFolder=");
        var playedFrom = ValueAfter(StartStep(), "-Build");

        Assert.Multiple(() =>
        {
            Assert.That(playedFrom, Is.Not.Null);
            Assert.That(playedFrom, Is.Not.EqualTo(packedInto), "the build is played where it was unpacked");
            Assert.That(
                ValueAfter(Only(StepsSaying("tar -czf")), "-C"),
                Is.EqualTo(TailOf(packedInto)),
                "the one step that archives takes the folder that was packed");
            Assert.That(
                ValueAfter(
                    Only([.. StepsSaying("tar -xzf")
                        .Where(step => !step.Contains(ModsScript, StringComparison.Ordinal))]),
                    "-C"),
                Is.EqualTo(TailOf(playedFrom)),
                "the step that unpacks the download's own copy fills the folder it is played from");
        });
    }

    /// <summary>
    /// The SDK's folder is moved aside, because taking it off the path does not last: the runner puts it back at
    /// every step. Every step after that one runs the way a player's machine does.
    /// </summary>
    [Test]
    public void ReleaseJob_TakesTheSdkOffTheMachineBeforeItRunsTheBuild()
    {
        var steps = CiWorkflow.StepsOfTheJob(Job);
        var takingItOff = Array.FindIndex(steps, step => step.Contains("DOTNET_ROOT=", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(takingItOff, Is.GreaterThanOrEqualTo(0), "a step takes the SDK off the machine");
            Assert.That(steps[takingItOff], Does.Contain("GITHUB_ENV"), "for every step after it, not its own");
            Assert.That(steps[takingItOff], Does.Contain("-moved-aside"), "on every system: the folder and not the path");
            Assert.That(
                Array.FindIndex(steps, step => step.Contains(StartScript, StringComparison.Ordinal)),
                Is.GreaterThan(takingItOff),
                "the build is started after the SDK is off the machine");
            Assert.That(
                Array.FindIndex(steps, step => step.Contains(ControlScript, StringComparison.Ordinal)),
                Is.GreaterThan(takingItOff),
                "and played after it too");
        });
    }

    /// <summary>
    /// The one step that would go green with an SDK within reach is the one that starts the build, so it runs
    /// before the game is played: a run that started beside an SDK proves nothing about the download.
    /// </summary>
    [Test]
    public void ReleaseJob_StartsTheBuildBeforeItPlaysIt()
    {
        var steps = CiWorkflow.StepsOfTheJob(Job);

        Assert.That(
            Array.FindIndex(steps, step => step.Contains(StartScript, StringComparison.Ordinal)),
            Is.LessThan(Array.FindIndex(steps, step => step.Contains(ControlScript, StringComparison.Ordinal))));
    }

    /// <summary>
    /// The game is played by widget ID with the client that ships, and both of them are the packed binaries:
    /// a client the SDK would have to start could not run on this step at all, and a game started through the
    /// runtime would be the build the gate already plays.
    /// </summary>
    [Test]
    public void ReleaseJob_PlaysThePackedGameWithAClientThatNeedsNoSdk()
    {
        var playing = PlayingStep();
        var publishing = Only(StepsSaying("dotnet publish src/Economicon.Cli"));

        Assert.Multiple(() =>
        {
            Assert.That(playing, Does.Not.Contain("-Assembly"), "the packed program, not a runtime and a dll");
            Assert.That(playing, Does.Not.Contain("-EconAssembly"));
            Assert.That(
                ValueAfter(playing, "-Game"),
                Is.EqualTo($"{ValueAfter(StartStep(), "-Build")}/IdleGame.Run${{{{matrix.extension}}}}"),
                "the program it plays is the one in the folder it unpacked");
            Assert.That(
                ValueAfter(playing, "-Econ"),
                Does.StartWith(ValueAfter(publishing, "-o") ?? "the folder the client was published to"),
                "the client it plays with is the one it published");
            Assert.That(
                publishing,
                Does.Contain("--self-contained"),
                "the client needs no SDK on this step either");
            Assert.That(publishing, Does.Contain($"-r {TheSystem}"), "and is built for the system packed for");
        });
    }

    /// <summary>
    /// A step ending in a pipe reports the last command's code, so a build that never started or a game that
    /// was never played would leave the step green with its problems unread.
    /// </summary>
    [Test]
    public void ReleaseJob_PipesNothingOutOfTheStepsThatRunTheBuild()
    {
        Assert.Multiple(() =>
        {
            Assert.That(StartStep(), Does.Not.Contain("|"));
            Assert.That(PlayingStep(), Does.Not.Contain("|"));
        });
    }

    /// <summary>
    /// The helper stops a stuck run itself, but only once it is serving: a step bound of its own is what ends
    /// a run that never got that far, instead of holding the job to its whole limit.
    /// </summary>
    [Test]
    public void ReleaseJob_BoundsTheStepThatPlaysTheBuild() =>
        Assert.That(PlayingStep(), Does.Contain("timeout-minutes:"));

    /// <summary>
    /// The download itself and everything the driven runs left, uploaded after a failed run too: a build the
    /// owner cannot download is a goal item nobody can check, and a failure on a system he has no copy of is
    /// read from its artifact or it is not read at all.
    /// </summary>
    [Test]
    public void ReleaseJob_UploadsTheBuildAndWhatTheDrivenRunsLeft_AfterAFailureToo()
    {
        var uploads = Uploads();

        Assert.Multiple(() =>
        {
            Assert.That(
                uploads,
                Has.Length.EqualTo(4),
                "the build, its symbols, what the runs left, and what the modded run left");
            Assert.That(uploads, Is.All.Contains("!cancelled()"), "a failed run is uploaded too");
            Assert.That(uploads, Is.All.Contains("if-no-files-found: error"));
            Assert.That(uploads, Is.All.Contains(TheSystem), "named for the system, so three can sit together");
        });
    }

    /// <summary>
    /// The symbols of that same build, packed beside the download and never inside it, and uploaded as an
    /// artifact of their own: a crash report from a player can only be read back to a line of the game
    /// against them, and symbols inside the folder would be a download carrying them to every player
    /// (work/m7-release-build/goal.md, <i>No build contains a path, name or file from the machine that made
    /// it</i>).
    /// </summary>
    [Test]
    public void ReleaseJob_UploadsTheSymbolsBesideTheBuild_AndNotInsideIt()
    {
        var packing = StepsSaying(PackTargets)[0];
        var packedInto = ValueAfter(packing, "-p:EconomiconPackFolder=") ?? "the folder it packed into";
        var symbolsInto = ValueAfter(packing, "-p:EconomiconPackSymbolsFolder=");

        Assert.Multiple(() =>
        {
            Assert.That(symbolsInto, Is.Not.Null, "the packing step says where the symbols go");
            Assert.That(symbolsInto, Is.Not.EqualTo(packedInto));
            Assert.That(symbolsInto, Does.Not.StartWith($"{packedInto}/"), "beside the build, not within it");
            Assert.That(
                Uploads().Where(upload => upload.Contains($"/{TailOf(symbolsInto)}", StringComparison.Ordinal)),
                Has.Exactly(1).Items,
                "one upload of its own is the symbols folder");
        });
    }

    /// <summary>
    /// The job names no system itself: which systems are built is the matrix's, and the matrix is the script
    /// that chooses every other job's machines.
    /// </summary>
    [Test]
    public void ReleaseJob_TakesEverySystemItBuildsFromItsMatrix()
    {
        var job = CiWorkflow.JobNamed(Job);

        Assert.Multiple(() =>
        {
            Assert.That(job, Does.Contain("runs-on: ${{ matrix.os }}"));
            Assert.That(job, Does.Contain("fail-fast: false"), "one system's failure hides no other's");
            Assert.That(job, Does.Contain("timeout-minutes:"));
            Assert.That(job, Does.Contain(MatrixFromTheMachinesJob), "the systems come from one script");
            Assert.That(job, Does.Contain("needs: machines"));
        });
    }

    /// <summary>
    /// Which systems a run packs, and on which events: Windows and Linux x64 on every run, and the Mac every
    /// night and in a run started by hand, which is the Mac this repository's CI gives any job at all
    /// (<c>.github/ci-machines.ps1</c>). A system that quietly left the matrix would leave every other job of
    /// the run green with nothing packed for it, and a Mac that joined every push would put the queue the
    /// owner moved every other Mac job off back in front of each one.
    /// </summary>
    [Test]
    [Category("Slow")]
    public async Task ReleaseJob_PacksWindowsAndLinuxOnEveryRun_AndTheMacEveryNightAndByHand()
    {
        var onAPullRequest = await SystemsPackedAsync("pull_request");
        var onAPushToMain = await SystemsPackedAsync("push");
        var everyNight = await SystemsPackedAsync("schedule");
        var startedByHand = await SystemsPackedAsync("workflow_dispatch");

        Assert.Multiple(() =>
        {
            Assert.That(CiWorkflow.JobNamed(Job), Does.Contain(MatrixFromTheMachinesJob));
            Assert.That(onAPullRequest, Is.EqualTo(EveryRunsSystems));
            Assert.That(onAPushToMain, Is.EqualTo(EveryRunsSystems));
            Assert.That(everyNight, Is.EqualTo(EverySystem));
            Assert.That(startedByHand, Is.EqualTo(EverySystem));
        });
    }

    /// <summary>
    /// A test that packs a build and starts it packs for the machine it is on, and that system has to be one
    /// the release job packs for: a machine outside the three would otherwise prove a download nobody ever
    /// gets, or pack for a system the engine has no native library for and fail there instead.
    /// </summary>
    [Test]
    public void TheSystemAMachineRunningTheseTestsPacksFor_IsOneTheReleaseJobPacksFor() =>
        Assert.That(EverySystem, Does.Contain(ThisMachine.PackedSystem));

    /// <summary>
    /// A Linux runner has no display server and no GPU driver of its own, and the game draws a window: both
    /// belong to the machine rather than to the download, so they are installed before the build is started
    /// and only where that is true. Without them the build a player could run would be reported as a build
    /// that cannot start.
    /// </summary>
    [Test]
    public void ReleaseJob_GivesLinuxADisplayAndAGpuDriver_BeforeItStartsTheBuild()
    {
        var steps = CiWorkflow.StepsOfTheJob(Job);
        var display = Array.FindIndex(steps, step => step.Contains("Xvfb", StringComparison.Ordinal));
        var driver = Array.FindIndex(steps, step => step.Contains("mesa-vulkan-drivers", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(display, Is.GreaterThanOrEqualTo(0), "a step starts a display for the run to draw into");
            Assert.That(driver, Is.GreaterThanOrEqualTo(0), "a step installs the driver the run renders through");
            Assert.That(steps[display], Does.Contain("runner.os == 'Linux'"), "only where that is the machine's");
            Assert.That(steps[driver], Does.Contain("runner.os == 'Linux'"));
            Assert.That(
                Array.FindIndex(steps, step => step.Contains(StartScript, StringComparison.Ordinal)),
                Is.GreaterThan(Math.Max(display, driver)),
                "the build is started once the machine can draw at all");
        });
    }

    /// <summary>
    /// The size of each download and the time it took to draw its first frame, for every system of the run in
    /// one place (work/m7-release-build/goal.md): each packing job prints its own two numbers in a log of its
    /// own, so without this job the owner would read three logs to compare three builds. It waits for as many
    /// reports as the script that chose the machines says, so a system that packed nothing is a red report
    /// rather than a table of two.
    /// </summary>
    [Test]
    public void ReleaseNumbersJob_ReportsTheSizeAndStartTimeOfEveryBuild_AfterAFailureToo()
    {
        var job = CiWorkflow.JobNamed(NumbersJob);

        Assert.Multiple(() =>
        {
            Assert.That(job, Is.Not.Null, $"a workflow job named '{NumbersJob}'");
            Assert.That(job, Does.Contain($"needs: [machines, {Job}]"));

            // Not a skip: a packing job that failed still has numbers to report, and a system that reported
            // none is exactly what this job is for.
            Assert.That(job, Does.Contain("if: ${{ !cancelled() }}"));
            Assert.That(job, Does.Contain("pattern: release-*-run"), "whatever arrived, by name and not a list");
            Assert.That(job, Does.Contain(NumbersScript));
            Assert.That(
                job,
                Does.Contain("-Expected ${{ needs.machines.outputs.builds }}"),
                "as many reports as there are systems, never a number of its own");
        });
    }

    /// <summary>
    /// The goal's mod item, as the job that proves it: a second copy of the same archive with both of the
    /// game's sample mods installed beside the program, started there and required to report each pack the
    /// two mods bring (goal.md, <i>Mods work in it</i>). A copy of its own, so the runs of the download as it
    /// is uploaded say nothing different; the mods are built while there is still an SDK on the machine, and
    /// the run itself happens after there is not.
    /// </summary>
    [Test]
    public void ReleaseJob_InstallsBothModsBesideASecondCopy_AndStartsItRequiringEachPackTheyBring()
    {
        var steps = CiWorkflow.StepsOfTheJob(Job);
        var installing = Array.FindIndex(steps, step => step.Contains(ModsScript, StringComparison.Ordinal));
        var sdkOff = Array.FindIndex(steps, step => step.Contains("DOTNET_ROOT=", StringComparison.Ordinal));
        var started = ModdedStartStep();

        Assert.Multiple(() =>
        {
            Assert.That(installing, Is.GreaterThanOrEqualTo(0), "a step installs both mods");
            Assert.That(installing, Is.LessThan(sdkOff), "the C# mod is built while an SDK is still here");
            Assert.That(
                ValueAfter(steps[installing], "-Build"),
                Is.EqualTo(ValueAfter(started, "-Build")),
                "the copy the mods were installed beside is the copy that is started");
            Assert.That(
                ValueAfter(steps[installing], "-Build"),
                Is.Not.EqualTo(ValueAfter(StartStep(), "-Build")),
                "and it is not the copy the download's own runs are of");
            Assert.That(
                ValueAfter(started, "-Into"),
                Is.Not.EqualTo(ValueAfter(StartStep(), "-Into")),
                "its numbers are left beside the download's own, not over them");
            foreach (var pack in ThePacksBothModsBring)
            {
                Assert.That(started, Does.Contain(pack), "the run must report having loaded it");
            }
        });
    }

    /// <summary>The systems the packing job's matrix holds for one event, in the order the script writes them.</summary>
    private static async Task<string[]> SystemsPackedAsync(string eventName)
    {
        var chosen = await CiMachines.ChooseAsync(eventName);

        return
        [
            .. JsonNode.Parse(chosen["release"])!.AsArray()
                .Select(build => build!["system"]!.GetValue<string>()),
        ];
    }

    // The step that starts the download as it is uploaded, which is the one that names no mod: the job
    // starts the same build twice, once alone and once with both mods installed beside it.
    private static string StartStep() =>
        Only([.. StepsSaying(StartScript).Where(step => !step.Contains("-Mods ", StringComparison.Ordinal))]);

    private static string ModdedStartStep() =>
        Only([.. StepsSaying(StartScript).Where(step => step.Contains("-Mods ", StringComparison.Ordinal))]);

    private static string PlayingStep() => Only(StepsSaying(ControlScript));

    private static string[] Uploads() =>
        [.. CiWorkflow.StepsOfTheJob(Job).Where(step => step.Contains("upload-artifact", StringComparison.Ordinal))];

    private static string[] StepsSaying(string what) =>
        [.. CiWorkflow.StepsOfTheJob(Job).Where(step => step.Contains(what, StringComparison.Ordinal))];

    // The last part of a path a step names, which is what the tar steps say: they run in the runner's temp
    // folder and name nothing outside it, because a path beginning with a drive letter is a machine to one of
    // the two tars a Windows runner may resolve.
    private static string? TailOf(string? path) => path?[(path.LastIndexOf('/') + 1)..];

    private static string Only(string[] steps)
    {
        Assert.That(steps, Has.Exactly(1).Items);
        return steps[0];
    }

    // What a step hands an option: the next word after it, or after it and an "=" where the option carries its
    // value. Null where the step says the option last and hands it nothing.
    private static string? ValueAfter(string step, string option)
    {
        // A workflow expression may be written with spaces inside its braces, which are no word boundary:
        // split on them, a path carrying ${{ matrix.program }} would be three words and none of them a path.
        var words = step
            .Replace("${{ ", "${{", StringComparison.Ordinal)
            .Replace(" }}", "}}", StringComparison.Ordinal)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (option.EndsWith('='))
        {
            return Array.Find(words, word => word.StartsWith(option, StringComparison.Ordinal))
                ?.Substring(option.Length)
                .Trim('"');
        }

        var at = Array.IndexOf(words, option);
        return at < 0 || at + 1 >= words.Length ? null : words[at + 1].Trim('"');
    }
}
