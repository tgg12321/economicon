// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;

namespace Economicon.Quality.Tests;

/// <summary>
/// A built program that stands in for another build's <c>econ</c>, so a test can drive
/// <see cref="Economicon.Cli.BenchPass"/> against a build whose every run it chose. One build serves a whole
/// test fixture: each test writes its own script of runs and passes the script's name as the suite.
/// </summary>
/// <remarks>
/// It answers <c>bench &lt;script&gt; --json --baselines &lt;file&gt;</c>, which is the whole of what a pass is
/// asked (<see cref="Economicon.Cli.BenchPass"/>), and writes down what it was asked
/// (<see cref="ArgumentsOf"/>). A line of a script is one run, and a script shorter than the runs starts
/// again at its first line:
/// <list type="bullet">
/// <item><c>ok &lt;pack:name&gt;=&lt;median ns&gt; ...</c> - a report of those scenarios, exit 0.</item>
/// <item><c>failed ...</c> - the same report with every scenario failing, exit 1.</item>
/// <item><c>allocating ...</c> - the same report with every scenario having allocated 24 bytes, exit 0.</item>
/// <item><c>hitching ...</c> - the same report with every scenario having had 3 hitches, exit 0.</item>
/// <item><c>truncated ...</c> - the first 40 characters of that report, exit 0.</item>
/// <item><c>nothing</c> - nothing on either stream, exit 0.</item>
/// <item><c>not-json</c> - a sentence on each stream, exit 0.</item>
/// <item><c>exit &lt;code&gt;</c> - a sentence on standard error, and that exit code.</item>
/// <item><c>print &lt;text&gt;</c> - that text on standard output, exit 0.</item>
/// <item><c>spin [&lt;script&gt;]</c> - names itself in <c>&lt;script&gt;.pid</c> (its process id and the
/// ticks it started at), starts itself on the script named after it if there is one, and never ends while the test host that wrote
/// the script runs (<see cref="HostFile"/>).</item>
/// </list>
/// </remarks>
internal sealed class FixtureEcon : IDisposable
{
    /// <summary>
    /// How far one process's reading of another's start time may be from the reading that process took of
    /// itself. On Linux the runtime derives <see cref="Process.StartTime"/> from the reading process's own
    /// estimate of when the machine booted, so two processes disagree about the same start time by a
    /// fraction of a millisecond (0.55 ms and 1.34 ms measured; work/bench-ab/progress.md, T14). A second is
    /// far above that disagreement and far below the time an id takes to come round to another process, so
    /// an id a stopped run left behind is still not mistaken for the run.
    /// </summary>
    private static readonly TimeSpan StartTimesAgreeWithin = TimeSpan.FromSeconds(1);

    private readonly ScratchFolder _folder;
    private readonly string _output;
    private int _scripts;

    private FixtureEcon(ScratchFolder folder, string econ, string output)
    {
        _folder = folder;
        _output = output;
        Econ = econ;
    }

    /// <summary>The assembly <see cref="Economicon.Cli.BenchPass"/> is pointed at.</summary>
    public string Econ { get; }

    /// <summary>Builds the fixture once, for a whole test fixture to share.</summary>
    public static async Task<FixtureEcon> BuildAsync()
    {
        var folder = ScratchFolder.Create();
        try
        {
            var project = FixtureProject.Write(
                folder, simTier: null, Source, referencesCore: false, executable: true);
            var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout);
            if (build.ExitCode != 0)
            {
                throw new InvalidOperationException($"The fixture econ did not build: {build.Output}");
            }

            var econ = FixtureProject.BuiltProgramPath(folder);
            return new FixtureEcon(folder, econ, Path.GetDirectoryName(econ) ?? folder.Root);
        }
        catch
        {
            folder.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Writes a script of one line per run and answers the suite name that runs it. The name is new every
    /// time, so no two scripts of a fixture share a file or a count of the runs so far.
    /// </summary>
    public string Script(params string[] runs)
    {
        _scripts++;
        var suite = $"script{_scripts}";
        File.WriteAllLines(Beside(suite + ".txt"), runs);
        using var host = Process.GetCurrentProcess();
        File.WriteAllText(
            HostFile(suite), FormattableString.Invariant($"{Environment.ProcessId} {host.StartTime.Ticks}"));
        return suite;
    }

    /// <summary>
    /// The arguments the last run of <paramref name="suite"/> was given, one per element: every run of one
    /// script is asked the same, so this is what the build was asked for that suite.
    /// </summary>
    public string[] ArgumentsOf(string suite) => File.ReadAllLines(Beside(suite + ".args"));

    /// <summary>
    /// What the last run of <paramref name="suite"/> was given for the variable that asks a build to measure
    /// the whole suite in the process it was started in, or empty where it was given none
    /// (<c>BenchInOneProcess</c>).
    /// </summary>
    public string InOneProcessAskedOf(string suite) => File.ReadAllText(Beside(suite + ".env"));

    /// <summary>The file a <c>spin</c> run of <paramref name="suite"/> named itself in.</summary>
    public string ProcessIdFile(string suite) => Beside(suite + ".pid");

    /// <summary>
    /// The file naming the process a <c>spin</c> run of <paramref name="suite"/> ends with, as the run names
    /// itself: this test host.
    /// </summary>
    public string HostFile(string suite) => Beside(suite + ".host");

    /// <summary>Whether the process a <c>spin</c> run of <paramref name="suite"/> named is still running.</summary>
    public bool IsRunning(string suite)
    {
        using var run = TheRunNamedIn(ProcessIdFile(suite));
        return run is not null;
    }

    /// <summary>
    /// Stops whatever a <c>spin</c> run left running, then removes the build. A pass that is given up on
    /// stops its child itself, and on Windows what the child started too; on Unix what the child started is
    /// left (work/bench-ab/questions.md, A7), so this is where it goes, and it goes even when a test failed.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(_output))
        {
            foreach (var processIdFile in Directory.EnumerateFiles(_output, "*.pid"))
            {
                Stop(processIdFile);
            }
        }

        _folder.Dispose();
    }

    private static void Stop(string processIdFile)
    {
        using var left = TheRunNamedIn(processIdFile);
        if (left is null)
        {
            return;
        }

        // Not the tree: the runtime's tree kill signals the test host's own process group, which is how it
        // hung CI's macOS job once (work/m0-build-guarantees/progress.md, *The macOS hang*). A spin run of
        // the fixture has nothing under it that is still to stop.
        left.Kill();
        left.WaitForExit();
    }

    // The one process the run named, or none when it has gone. Its start time is matched as well as its id,
    // because an id a stopped run left behind can have been given to something else of the owner's by now -
    // and during a gate run on this PC most of what starts is dotnet too, so the name alone proves nothing.
    // The run wrote its own reading of that time and this one is a reading from another process, so the two
    // are matched to the second and not exactly (<see cref="StartTimesAgreeWithin"/>).
    private static Process? TheRunNamedIn(string processIdFile)
    {
        var named = File.ReadAllText(processIdFile).Split(' ');
        var id = int.Parse(named[0], CultureInfo.InvariantCulture);
        var startedAt = long.Parse(named[1], CultureInfo.InvariantCulture);
        Process run;
        try
        {
            run = Process.GetProcessById(id);
        }
        catch (ArgumentException)
        {
            // What GetProcessById throws for an id no process has, which is what a stopped run leaves.
            return null;
        }

        if (!run.HasExited && Math.Abs(run.StartTime.Ticks - startedAt) < StartTimesAgreeWithin.Ticks)
        {
            return run;
        }

        run.Dispose();
        return null;
    }

    private string Beside(string fileName) => Path.Combine(_output, fileName);

    private const string Source = """"
        // SPDX-License-Identifier: AGPL-3.0-only

        using System.Diagnostics;
        using System.Globalization;

        namespace Scratch;

        /// <summary>
        /// Stands in for a built econ. <c>bench &lt;script&gt; --json</c> does what the line of
        /// <c>&lt;script&gt;.txt</c> at this run's turn says, so a sequence of runs prints the spread the test
        /// chose. A script and the count of its runs so far live beside this program, so two scripts never meet.
        /// </summary>
        public static class Fixture
        {
            private const string TheMachine =
                """
                "machine":{"cpu":"Fixture CPU","architecture":"x64","os":"windows","logicalProcessors":4}
                """;

            /// <summary>Does what this run's line of the script says and exits with the code it asks for.</summary>
            public static int Main(string[] arguments)
            {
                ArgumentNullException.ThrowIfNull(arguments);
                if (arguments is not ["bench", var script, "--json", "--baselines", var baselines])
                {
                    Console.Error.WriteLine(
                        $"Usage: Fixture bench <script> --json --baselines <file>. Got: "
                        + string.Join(' ', arguments));
                    return 2;
                }

                // Written down before anything is measured, so a test can read what a pass asks a build for
                // whatever the run then does - a run that never ends included. The variable beside them is
                // the one a parent sets to ask for the whole suite in one process: an econ of any commit is
                // started the same way, so what tells them apart is what each reads.
                File.WriteAllLines(Beside(script + ".args"), arguments);
                File.WriteAllText(
                    Beside(script + ".env"),
                    Environment.GetEnvironmentVariable("ECONOMICON_BENCH_IN_ONE_PROCESS") ?? string.Empty);
                return Do(script, baselines, TheLineOfThisRun(script));
            }

            // The n-th line for the n-th run, around again at the end so a shorter script still answers.
            private static string TheLineOfThisRun(string script)
            {
                var lines = File.ReadAllLines(Beside(script + ".txt"));
                var counter = Beside(script + ".count");
                var run = File.Exists(counter)
                    ? int.Parse(File.ReadAllText(counter), CultureInfo.InvariantCulture)
                    : 0;
                File.WriteAllText(counter, (run + 1).ToString(CultureInfo.InvariantCulture));
                return lines[run % lines.Length];
            }

            private static int Do(string script, string baselines, string line)
            {
                switch (line.Split(' '))
                {
                    case ["nothing"]:
                        return 0;
                    case ["not-json"]:
                        Console.Out.WriteLine("Fixture measured something, but this is not a report.");
                        Console.Error.WriteLine("Fixture also had something to say on standard error.");
                        return 0;
                    case ["truncated", .. var scenarios]:
                        Console.Out.WriteLine(ReportOf(scenarios, passes: true)[..40]);
                        return 0;
                    case ["exit", var code]:
                        Console.Error.WriteLine($"Fixture exited {code} without measuring.");
                        return int.Parse(code, CultureInfo.InvariantCulture);
                    case ["print", ..]:
                        Console.Out.WriteLine(line["print ".Length..]);
                        return 0;
                    case ["spin", .. var next]:
                        return Spin(script, baselines, next);
                    case ["failed", .. var scenarios]:
                        Console.Out.WriteLine(ReportOf(scenarios, passes: false));
                        return 1;
                    case ["ok", .. var scenarios]:
                        Console.Out.WriteLine(ReportOf(scenarios, passes: true));
                        return 0;
                    case ["allocating", .. var scenarios]:
                        Console.Out.WriteLine(ReportOf(scenarios, passes: true, allocated: AllocatedBytes));
                        return 0;
                    case ["hitching", .. var scenarios]:
                        Console.Out.WriteLine(ReportOf(scenarios, passes: true, hitches: Hitches));
                        return 0;
                    default:
                        Console.Error.WriteLine($"Fixture cannot do '{line}'.");
                        return 2;
                }
            }

            // A run that never ends, with no sleeping (quality/BannedSymbols.txt): whoever started it stops
            // it, and it stops itself once its test host has gone, killed before it could. It names itself - its id and the ticks it started at, so an id given to something else
            // later cannot be mistaken for it - and starts itself on the script named after it first, so a
            // test can see what becomes of what a pass started.
            private static int Spin(string script, string baselines, string[] next)
            {
                using var self = Process.GetCurrentProcess();
                // Moved into place whole, so a test never reads half of it.
                File.WriteAllText(
                    Beside(script + ".naming"),
                    FormattableString.Invariant($"{Environment.ProcessId} {self.StartTime.Ticks}"));
                File.Move(Beside(script + ".naming"), Beside(script + ".pid"), overwrite: true);
                using var started = next is [var child]
                    ? Process.Start(
                        "dotnet",
                        [Beside("Fixture.dll"), "bench", child, "--json", "--baselines", baselines])
                    : null;

                var host = File.ReadAllText(Beside(script + ".host")).Split(' ');
                var looked = Stopwatch.GetTimestamp();
                while (true)
                {
                    if (Stopwatch.GetElapsedTime(looked) < BetweenLooksAtTheHost)
                    {
                        continue;
                    }

                    if (!IsRunning(host))
                    {
                        return 0;
                    }

                    looked = Stopwatch.GetTimestamp();
                }
            }

            private static readonly TimeSpan BetweenLooksAtTheHost = TimeSpan.FromSeconds(1);

            // By its start time too, to the second, for the reasons FixtureEcon matches a run that way.
            private static bool IsRunning(string[] named)
            {
                try
                {
                    using var process = Process.GetProcessById(int.Parse(named[0], CultureInfo.InvariantCulture));
                    var startedAt = long.Parse(named[1], CultureInfo.InvariantCulture);
                    return !process.HasExited
                        && Math.Abs(process.StartTime.Ticks - startedAt) < TimeSpan.TicksPerSecond;
                }
                catch (Exception gone) when (gone is ArgumentException or InvalidOperationException)
                {
                    // No process has the id, or it ended between the two looks at it.
                    return false;
                }
            }

            // What an `allocating` run reports its measured ticks allocated: a number no real measurement
            // would land on by chance, so a test can assert it. Named in this class's own remarks too.
            private const long AllocatedBytes = 24;

            // What a `hitching` run reports as its count of measured ticks over the scenario's maximum
            // budget. Every other kind of run reports none, so a hitch count a test reads off a report can
            // only have come from a run of this kind.
            private const int Hitches = 3;

            // One BenchReport-shaped object, a scenario per "<pack:name>=<median in nanoseconds>" given.
            private static string ReportOf(
                string[] scenarios, bool passes, long allocated = 0, int hitches = 0)
            {
                var measured = new List<string>(scenarios.Length);
                foreach (var scenario in scenarios)
                {
                    var named = scenario.Split('=');
                    measured.Add(
                        ScenarioOf(
                            named[0], long.Parse(named[1], CultureInfo.InvariantCulture), passes, allocated,
                            hitches));
                }

                var failed = passes ? 0 : measured.Count;
                return $$"""
                    {"suite":"fixture",{{TheMachine}},"baselineFile":"fixture.jsonl","passed":{{measured.Count - failed}},"failed":{{failed}},"scenarios":[{{string.Join(',', measured)}}]}
                    """;
            }

            private static string ScenarioOf(
                string scenario, long median, bool passes, long allocated, int hitches) =>
                $$"""
                {"scenario":"{{scenario}}","passes":{{(passes ? "true" : "false")}},"medianNanoseconds":{{median}},"percentile99Nanoseconds":{{median * 2}},"maximumNanoseconds":{{median * 3}},"hitches":{{hitches}},"allocatedBytes":{{allocated}},"baseline":null,"failures":[],"recorded":null}
                """;

            private static string Beside(string fileName) =>
                Path.Combine(AppContext.BaseDirectory, fileName);
        }

        """";
}
