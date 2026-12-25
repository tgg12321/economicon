// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What <c>.github/release-start.ps1</c> refuses to do, which is the whole worth of the release job: it starts
/// an unpacked build the way a player's machine does, with no .NET SDK within reach
/// (work/m7-release-build/goal.md, <i>Each one runs</i>). A build missing its runtime or a native library
/// starts perfectly well beside an SDK, so a script that ran anyway would leave the job green and the download
/// broken, and the folders it was handed hold no build at all.
/// </summary>
/// <remarks>
/// None of these starts the program, so none needs a machine that draws. The build that really is started is
/// the release job's own, on every system the matrix packs for.
/// </remarks>
[Category("Slow")] // Starting pwsh takes about a second each time.
public class ReleaseStartTests
{
    private const int Refused = 1;

    /// <summary>The report the packing step leaves beside the program, as that step writes it.</summary>
    private const string PackReport = "release.json";

    /// <summary>A packed Windows build's own report, as the packing step would have written it.</summary>
    private const string APackedReport =
        """{"system":"win-x64","version":"1.0.0","files":262,"bytes":90925085}""";

    /// <summary>The file a player starts, which these folders never hold.</summary>
    private const string TheProgram = "IdleGame.Run.exe";

    /// <summary>Starting pwsh takes about a second; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>
    /// The refusal that matters most, and the one a passing job cannot be told from: this machine has an SDK
    /// on its path, and the folder it is handed holds no build at all, so a script that read the folder first
    /// would refuse for the wrong reason and a script that read neither would start whatever was there.
    /// </summary>
    [Test]
    public async Task StartingABuild_WhereAnSdkIsOnThePath_RefusesAndSaysWhereItFoundOne()
    {
        using var folder = ScratchFolder.Create();

        var started = await StartAsync(folder, environment: null);

        Assert.Multiple(() =>
        {
            Assert.That(started.ExitCode, Is.EqualTo(Refused), started.Output);
            Assert.That(started.Output, Does.Contain("a .NET SDK is on the path"));
            Assert.That(started.Output, Does.Not.Contain(PackReport), "the SDK is read before the folder is");
        });
    }

    /// <summary>
    /// The other way a runtime is in reach: the variable the SDK sets, which a program reads whatever the path
    /// says, so a build with no runtime of its own would start from the machine's.
    /// </summary>
    [Test]
    public async Task StartingABuild_WhereDotnetRootIsSet_RefusesAndSaysWhatItNames()
    {
        using var folder = ScratchFolder.Create();

        var started = await StartAsync(folder, WithoutAnSdkOnThePath(("DOTNET_ROOT", folder.Root)));

        Assert.Multiple(() =>
        {
            Assert.That(started.ExitCode, Is.EqualTo(Refused), started.Output);
            Assert.That(started.Output, Does.Contain("DOTNET_ROOT"));
            Assert.That(started.Output, Does.Contain(folder.Root));
        });
    }

    /// <summary>
    /// A folder the archive never reached, or one expanded somewhere else: without this the script would start
    /// whatever program happened to be in it and report its own numbers as a release build's.
    /// </summary>
    [Test]
    public async Task StartingABuild_FromAFolderThePackingStepNeverWrote_RefusesAndNamesItsReport()
    {
        using var folder = ScratchFolder.Create();

        var started = await StartAsync(folder, WithoutAnSdkOnThePath());

        Assert.Multiple(() =>
        {
            Assert.That(started.ExitCode, Is.EqualTo(Refused), started.Output);
            Assert.That(started.Output, Does.Contain(PackReport));
        });
    }

    /// <summary>
    /// A build whose program the archive lost, which a player would see as a folder of files and nothing to
    /// double-click.
    /// </summary>
    [Test]
    public async Task StartingABuild_WhoseProgramIsNotThere_RefusesAndNamesTheProgram()
    {
        using var folder = ScratchFolder.Create();
        folder.Write(PackReport, APackedReport);

        var started = await StartAsync(folder, WithoutAnSdkOnThePath());

        Assert.Multiple(() =>
        {
            Assert.That(started.ExitCode, Is.EqualTo(Refused), started.Output);
            Assert.That(started.Output, Does.Contain(TheProgram));
        });
    }

    private static async Task<CommandResult> StartAsync(
        ScratchFolder folder, IReadOnlyDictionary<string, string>? environment)
    {
        using var running = RunningCommand.Start(
            Worktree.Root,
            "pwsh",
            [
                "-NoProfile",
                "-File",
                Path.Combine(Worktree.Root, ".github", "release-start.ps1"),
                "-Build",
                folder.Root,
                "-Program",
                TheProgram,
                "-Into",
                folder.PathOf("left"),
                "-Saves",
                folder.PathOf("saves"),
                "-PlayerFolder",
                folder.PathOf("player"),
            ],
            environment);
        return await running.WaitAsync(RunTimeout);
    }

    // This machine's path with every folder a dotnet was found in taken out of it, which is what the release
    // job's own step does to the path it hands every step after it.
    private static Dictionary<string, string> WithoutAnSdkOnThePath(params (string Name, string Value)[] also)
    {
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(folder => !HoldsADotnet(folder));
        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PATH"] = string.Join(Path.PathSeparator, folders),
            ["DOTNET_ROOT"] = string.Empty,
        };

        foreach (var (name, value) in also)
        {
            environment[name] = value;
        }

        return environment;
    }

    private static bool HoldsADotnet(string folder) =>
        File.Exists(Path.Combine(folder, "dotnet")) || File.Exists(Path.Combine(folder, "dotnet.exe"));
}
