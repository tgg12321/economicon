// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using NUnit.Framework;

namespace Mercator.Quality.Tests;

[Category("Slow")]
public class DotnetBuildTests
{
    // Many times what the build needs to reach the script (0.7 s measured), a third of what the script sleeps.
    // Not scaled on CI (ChildProcessTimeout): three times over it would reach the sleep it must stop short of.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private const string RunsAScriptThatOutlivesTheTimeout = """
        <Project DefaultTargets="Build">
          <Target Name="Restore" />
          <Target Name="Build">
            <Exec Command="pwsh -NoProfile -File sleep.ps1" />
          </Target>
        </Project>
        """;

    // Exec starts the script through a shell, so it is a grandchild of dotnet build, as a compiler is in a
    // real build. It ends by itself, so a failed test leaves nothing behind for long.
    private const string RecordsItsProcessIdThenSleeps = """
        $PID | Set-Content -LiteralPath script.pid
        Start-Sleep -Seconds 30
        """;

    private const string SaysHowManyHelpersItMayStart = """
        <Project DefaultTargets="Build">
          <Target Name="Restore" />
          <Target Name="Build"><Error Code="HELPERS" Text="$(MSBuildNodeCount)" /></Target>
        </Project>
        """;

    private const string SaysWhetherItSharesACompiler = """
        <Project DefaultTargets="Build">
          <Target Name="Restore" />
          <Target Name="Build"><Error Code="COMPILER" Text="shared: '$(UseSharedCompilation)'" /></Target>
        </Project>
        """;

    // Far longer than a build that compiles nothing takes, and reached only by one that hangs.
    private static readonly TimeSpan TimeToSayANumber = TimeSpan.FromMinutes(5);

    [Test]
    public void Run_OfABuildThatOutlivesItsTimeout_ThrowsAndLeavesNoBuildProcessRunning()
    {
        using var folder = ScratchFolder.Create();
        var project = folder.Write("Slow.proj", RunsAScriptThatOutlivesTheTimeout);
        folder.Write("sleep.ps1", RecordsItsProcessIdThenSleeps);

        Assert.That(async () => await DotnetBuild.RunAsync(project, Timeout), Throws.TypeOf<TimeoutException>());

        Assert.That(folder.PathOf("script.pid"), Does.Exist, "The build did not reach its script before the timeout.");
        var script = int.Parse(File.ReadAllText(folder.PathOf("script.pid")), CultureInfo.InvariantCulture);
        Assert.That(() => IsRunning(script), Is.False.After(5).Seconds.PollEvery(100).MilliSeconds);
    }

    [Test]
    public async Task Run_OnAnyMachine_LetsTheBuildStartNoMoreHelpersThanAllowed()
    {
        // The build says how many MSBuild was told it may start: the number that wins over dotnet's own.
        using var folder = ScratchFolder.Create();
        var project = folder.Write("Helpers.proj", SaysHowManyHelpersItMayStart);

        var build = await DotnetBuild.RunAsync(project, TimeToSayANumber);

        Assert.That(build.Errors, Has.Count.EqualTo(1), build.Output);
        Assert.That(
            build.Errors[0].Message,
            Is.EqualTo($"{Math.Min(DotnetBuild.MostHelpers, Environment.ProcessorCount)}"),
            build.Output);
    }

    // An agent's session turns sharing off for its own builds, and with that a build here outlives its limit.
    [Test]
    public async Task Run_InAnySession_LetsTheBuildShareACompiler()
    {
        using var folder = ScratchFolder.Create();
        var project = folder.Write("Compiler.proj", SaysWhetherItSharesACompiler);

        var build = await DotnetBuild.RunAsync(project, TimeToSayANumber);

        Assert.That(build.Errors, Has.Count.EqualTo(1), build.Output);
        Assert.That(build.Errors[0].Message, Does.Not.Contain("false").IgnoreCase, build.Output);
    }

    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            // What GetProcessById throws for an id no process has: there is no call that only asks.
            return false;
        }
    }
}
