// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The environment the release tests start a download in, which is the only thing that makes their proof
/// worth anything: no .NET SDK within reach, and a shell that still starts in it. On Linux and macOS both
/// live in the same folder, so the two pull against each other and a mistake either way is silent - the
/// shell not starting at all, or the SDK still sitting on the path while the test reports a player's machine.
/// </summary>
public class WithoutAnSdkTests
{
    /// <summary>Starting pwsh takes about a second; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>What pwsh prints when it looked for a dotnet and found none.</summary>
    private const string NoDotnet = "no dotnet";

    /// <summary>
    /// The shell is found by its full path and not on the path the tests hand the program, which is the
    /// path it has been taken out of on the systems where it shares a folder with the SDK.
    /// </summary>
    [Test]
    public void FoundOnThePath_AProgramInAFolderOnIt_IsThatFilesFullPath()
    {
        using var folder = ScratchFolder.Create();
        var program = folder.Write(ThisMachine.ProgramNamed("pwsh"), "");

        var found = WithoutAnSdk.FoundOnThePath(folder.Root, "pwsh");

        Assert.That(found, Is.EqualTo(program));
    }

    /// <summary>
    /// A program no folder on the path holds is said so by name, rather than leaving a test to start an
    /// empty string and read whatever the operating system says about it.
    /// </summary>
    [Test]
    public void FoundOnThePath_AProgramNoFolderOnItHolds_SaysSoByName()
    {
        using var folder = ScratchFolder.Create();

        var looking = () => WithoutAnSdk.FoundOnThePath(folder.Root, "pwsh");

        Assert.That(looking, Throws.InstanceOf<FileNotFoundException>().With.Message.Contains("pwsh"));
    }

    /// <summary>
    /// Both halves at once, on the machine the tests are really running on: the shell starts in the
    /// environment, and from inside it there is no dotnet to be found. Without the first the release tests
    /// cannot run at all on Linux or macOS; without the second they would run beside the SDK that built the
    /// game and prove nothing about a download.
    /// </summary>
    [Test]
    [Category("Slow")] // Starting pwsh takes about a second.
    public async Task OnThePath_StartsTheShellAndLeavesNoDotnetWithinReach()
    {
        using var running = RunningCommand.Start(
            Worktree.Root,
            WithoutAnSdk.Shell,
            ["-NoProfile", "-Command",
             $"try {{ (Get-Command dotnet -ErrorAction Stop).Source }} catch {{ '{NoDotnet}' }}"],
            WithoutAnSdk.OnThePath());

        var run = await running.WaitAsync(RunTimeout);

        Assert.That(run.ExitCode, Is.Zero, run.Output);
        Assert.That(run.StandardOutput.Trim(), Is.EqualTo(NoDotnet), run.Output);
    }
}
