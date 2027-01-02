// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using NUnit.Framework;

namespace Mercator.Quality.Tests;

/// <summary>
/// No program a test starts, and nothing that program starts, runs on once the test is over: not when the test
/// host is killed before any cleanup of its own can run, and not when the program itself ended first and left
/// something behind. A fixture program compiled with <see cref="RunningCommand"/> itself stands in for the
/// test host, because the one these tests run in cannot be killed to see what becomes of its programs.
/// </summary>
public class ProgramsLeftRunningTests
{
    /// <summary>Cold starts of the runtime, three in a row for the stand-in host. A give-up wait, not a budget.</summary>
    private static readonly TimeSpan UntilAProgramRuns = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>Well short of the minute after which a program of the fixture ends by itself.</summary>
    private static readonly TimeSpan UntilAStoppedProgramIsGone = TimeSpan.FromSeconds(20);

    private readonly List<Process> _programs = [];
    private ScratchFolder _folder = null!;
    private string _fixture = null!;

    [OneTimeSetUp]
    public async Task BuildTheFixtureProgram()
    {
        _folder = ScratchFolder.Create();
        var project = FixtureProject.Write(
            _folder, simTier: null, Source, referencesCore: false, executable: true);
        foreach (var compiledIn in new[] { "RunningCommand.cs", "ProgramOutput.cs", "ProcessTable.cs", "ProgramsLeftRunning.cs", "CommandResult.cs", "BuildTurns.cs", "TempFolder.cs" })
        {
            _folder.Write(
                compiledIn,
                await File.ReadAllTextAsync(
                    Path.Combine(Worktree.Root, "tests", "Mercator.Quality.Tests", compiledIn)));
        }

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);
        Assert.That(build.ExitCode, Is.Zero, build.Output);
        _fixture = FixtureProject.BuiltProgramPath(_folder);
    }

    // A failed test's programs hold the folder open, so they are stopped here before it is removed.
    [TearDown]
    public void StopWhatATestLeft()
    {
        foreach (var program in _programs)
        {
            program.Kill();
            program.WaitForExit();
            program.Dispose();
        }

        _programs.Clear();
    }

    [OneTimeTearDown]
    public void RemoveTheFixtureProgram() => _folder.Dispose();

    [Test]
    public void Start_InATestHostThatIsThenKilled_EndsTheProgramAndWhatItStarted()
    {
        var host = Process.Start(new ProcessStartInfo("dotnet", [_fixture, "host", "killed"]) { UseShellExecute = false });
        _programs.Add(host!);
        var program = TheProgramNamed("killed-starter");
        var startedByIt = TheProgramNamed("killed");

        host!.Kill();

        Assert.Multiple(() =>
        {
            Assert.That(program.WaitForExit(UntilAStoppedProgramIsGone), Is.True, "the program ended");
            Assert.That(startedByIt.WaitForExit(UntilAStoppedProgramIsGone), Is.True, "what it started ended");
        });
    }

    /// <summary>
    /// A host can be killed at any moment, and the one right after a start is as good as another: on a hosted
    /// Mac 2 kills of 150 fell between a program's start and the word of it reaching what ends it, and the
    /// program ran on (run 52871553026). This host never gets any further than that moment.
    /// </summary>
    [Test]
    public void Start_InATestHostKilledBeforeItDoesAnythingMore_EndsTheProgramAndWhatItStarted()
    {
        var host = Process.Start(new ProcessStartInfo("dotnet", [_fixture, "held-host", "held"]) { UseShellExecute = false });
        _programs.Add(host!);
        var program = TheProgramNamed("held-starter");
        var startedByIt = TheProgramNamed("held");

        host!.Kill();

        Assert.Multiple(() =>
        {
            Assert.That(program.WaitForExit(UntilAStoppedProgramIsGone), Is.True, "the program ended");
            Assert.That(startedByIt.WaitForExit(UntilAStoppedProgramIsGone), Is.True, "what it started ended");
        });
    }

    [Test]
    public async Task WaitAsync_OnAProgramThatEndedButLeftAnotherHoldingItsOutput_StopsTheOneItLeft()
    {
        using var command = RunningCommand.Start(_folder.Root, "dotnet", [_fixture, "leave", "holding"]);
        var left = WhatIsLeftOnceTheProgramHasEnded("holding");

        await Assert.ThrowsAsync<TimeoutException>(() => command.WaitAsync(TimeSpan.FromSeconds(1)));

        Assert.That(left.WaitForExit(UntilAStoppedProgramIsGone), Is.True);
    }

    [Test]
    public void Dispose_OfAProgramThatEndedButLeftAnother_StopsTheOneItLeft()
    {
        var command = RunningCommand.Start(_folder.Root, "dotnet", [_fixture, "leave", "unwaited"]);
        var left = WhatIsLeftOnceTheProgramHasEnded("unwaited");

        command.Dispose();

        Assert.That(left.WaitForExit(UntilAStoppedProgramIsGone), Is.True);
    }

    /// <summary>A test host killed while a build of its had a turn: the turn goes to the next build.</summary>
    [Test]
    public async Task TakeAsync_OfATurnWhoseHolderIsThenKilled_GetsIt()
    {
        Process.Start("dotnet", [_fixture, "turn", "holder"]).Dispose();
        var holder = TheProgramNamed("holder");
        var waiting = new BuildTurns(Beside("holder-turns"), atOnce: 1).TakeAsync();
        Assert.That(waiting.IsCompleted, Is.False, "the holder has the one turn");

        holder.Kill();

        using var turn = await waiting.WaitAsync(UntilAStoppedProgramIsGone);
    }

    private Process WhatIsLeftOnceTheProgramHasEnded(string name)
    {
        var left = TheProgramNamed(name);
        var program = TheProgramNamed(name + "-starter");
        File.WriteAllText(Beside(name + ".end"), "");
        Assert.That(program.WaitForExit(UntilAProgramRuns), Is.True, "the program itself ended");
        return left;
    }

    private string Beside(string fileName) => Path.Combine(Path.GetDirectoryName(_fixture)!, fileName);

    private Process TheProgramNamed(string name)
    {
        var file = Beside(name + ".pid");
        var id = 0;
        Assert.That(
            SpinWait.SpinUntil(() => TheIdNamedIn(file, out id), UntilAProgramRuns), Is.True, $"{name} started");
        var program = Process.GetProcessById(id);
        _programs.Add(program);
        return program;
    }

    // The wait is for a name that can be read and not only for a file that is there: a file just moved into
    // place can be held for a moment by something else on the machine - a scanner opening what appeared - and
    // on a busy PC that moment is long enough for a reader to meet it. The number is never half of one,
    // whenever it is read, because the program writes it elsewhere and moves it in whole (see NameThis).
    private static bool TheIdNamedIn(string file, out int id)
    {
        id = 0;
        try
        {
            return int.TryParse(File.ReadAllText(file), CultureInfo.InvariantCulture, out id);
        }
        catch (Exception notYet) when (notYet is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private const string Source = """
        // SPDX-License-Identifier: AGPL-3.0-only

        using System.Diagnostics;
        using System.Globalization;
        using Mercator.Quality.Tests;

        namespace Scratch;

        /// <summary>
        /// <c>wait name</c> names itself and waits; <c>start name</c> starts one of those and waits too;
        /// <c>leave name</c> starts one and ends once it is told to; <c>host name</c> starts a <c>start</c>
        /// as a test would, and <c>held-host name</c> does nothing more once it has started it;
        /// <c>turn name</c> takes the one turn of a folder, then names itself and waits.
        /// </summary>
        public static class Fixture
        {
            // Every program ends by itself after this, so a failing test leaves nothing for good.
            private static readonly TimeSpan AtMost = TimeSpan.FromMinutes(1);

            /// <summary>Does what the first argument says under the name the second gives.</summary>
            public static int Main(string[] arguments)
            {
                ArgumentNullException.ThrowIfNull(arguments);
                var name = arguments[1];
                switch (arguments[0])
                {
                    case "held-host":
                        ProgramsLeftRunning.JustStarted = Wait;
                        goto case "host";
                    case "host":
                        using (RunningCommand.Start(AppContext.BaseDirectory, "dotnet", [Program, "start", name]))
                        {
                            Wait();
                        }

                        break;
                    case "start":
                        NameThis(name + "-starter");
                        using (Process.Start("dotnet", [Program, "wait", name]))
                        {
                            Wait();
                        }

                        break;
                    case "leave":
                        NameThis(name + "-starter");
                        Process.Start("dotnet", [Program, "wait", name]).Dispose();
                        SpinWait.SpinUntil(() => File.Exists(Beside(name + ".end")), AtMost);
                        break;
                    case "turn":
                        using (new BuildTurns(Beside(name + "-turns"), atOnce: 1).TakeAsync().GetAwaiter().GetResult())
                        {
                            NameThis(name);
                            Wait();
                        }

                        break;
                    default:
                        NameThis(name);
                        Wait();
                        break;
                }

                return 0;
            }

            private static string Program => Beside("Fixture.dll");

            private static string Beside(string fileName) => Path.Combine(AppContext.BaseDirectory, fileName);

            private static void Wait()
            {
                using var never = new ManualResetEvent(initialState: false);
                never.WaitOne(AtMost);
            }

            // Moved into place whole, so a test never reads half a number.
            private static void NameThis(string name)
            {
                var file = Beside(name);
                File.WriteAllText(file, Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
                File.Move(file, file + ".pid");
            }
        }

        """;
}
