// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// `econ bench` on a baseline path it cannot use: a folder that is not there, a path that is a folder and a
/// file something else holds open are engine errors naming the path, not stack traces, and a path nothing is
/// at yet is still simply a machine without a baseline (work/m1-measurement/progress.md, T22). Measured on
/// <see cref="TestBench"/>, so every number is the same on every machine (questions.md, A4).
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class BenchBaselinePathTests
{
    // Design section 9: 1 a scenario failed, 3 an engine error.
    private const int ScenarioFailed = 1;
    private const int EngineError = 3;

    private const string FileName = "baselines.jsonl";

    private const string RunsFileName = "baselines.recording.jsonl";

    private static readonly Func<FakeClock, BenchmarkScenario[]> OneScenario =
        static clock => [TestBench.FiftyMicrosecondTicks(clock, "test:one")];

    [Test]
    public void Bench_ABaselineFileInAFolderThatDoesNotExist_ExitsThree()
    {
        using var folder = BaselinesFolder.Create();
        var path = Path.Combine(folder.Path, "no-such-folder", FileName);

        var run = TestBench.Run(["bench", "test", "--record", "--baselines", path], OneScenario);

        Assert.That(run.ExitCode, Is.EqualTo(EngineError));
        Assert.That(run.Error, Does.Contain(path));
        Assert.That(run.Output, Is.Empty);
        Assert.That(Path.Exists(Path.GetDirectoryName(path)), Is.False);
    }

    [Test]
    public void Bench_ABaselineFileThatIsAFolder_ExitsThree_NamingIt_AndMeasuresNothing([Values] bool recording)
    {
        using var folder = BaselinesFolder.Create();
        string[] arguments = recording
            ? ["bench", "test", "--record", "--baselines", folder.Path]
            : ["bench", "test", "--baselines", folder.Path];

        var run = TestBench.Run(arguments, OneScenario);

        Assert.That(run.ExitCode, Is.EqualTo(EngineError));
        Assert.That(run.Error, Does.Contain(folder.Path).And.Contain("a folder, not a file"));
        Assert.That(run.Output, Is.Empty);
        Assert.That(Directory.GetFileSystemEntries(folder.Path), Is.Empty);
    }

    [Test]
    public void Bench_ABaselineFileHeldOpenBySomethingElse_ExitsThree_NamingIt_AndMeasuresNothing()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        using var held = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);

        var run = TestBench.Run(["bench", "test", "--baselines", path], OneScenario);

        Assert.That(run.ExitCode, Is.EqualTo(EngineError));
        Assert.That(run.Error, Does.Contain(path));
        Assert.That(run.Output, Is.Empty);
        Assert.That(held.Length, Is.Zero);
    }

    [Test]
    public void Bench_RecordingBesideAFileOfRunsHeldOpenBySomethingElse_ExitsThree_AndMeasuresNothing()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var runsPath = folder.FilePath(RunsFileName);
        using var held = new FileStream(runsPath, FileMode.Create, FileAccess.Write, FileShare.None);

        var run = TestBench.Run(["bench", "test", "--record", "--baselines", path], OneScenario);

        Assert.That(run.ExitCode, Is.EqualTo(EngineError));
        Assert.That(run.Error, Does.Contain(runsPath));
        Assert.That(run.Output, Is.Empty);
        Assert.That(path, Does.Not.Exist);
    }

    // The one write that cannot be judged before the measurement: the file of runs was writable when the verb
    // checked it and is held open by the time the run it measured is stored in it.
    [Test]
    public void Bench_AFileOfRunsHeldOpenAfterItWasChecked_PrintsWhatItMeasured_ThenExitsThree()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var runsPath = folder.FilePath(RunsFileName);
        FileStream? held = null;
        try
        {
            var run = TestBench.Run(
                ["bench", "test", "--record", "--baselines", path],
                clock =>
                [
                    new BenchmarkScenario(
                        "test:one", TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget, _ => tick =>
                        {
                            // On the first warm-up tick, so nothing it allocates is on the measured ticks' count.
                            if (tick == 0)
                            {
                                held ??= new FileStream(runsPath, FileMode.Create, FileAccess.Write, FileShare.None);
                            }

                            clock.Advance(49);
                        }),
                ]);

            Assert.That(run.ExitCode, Is.EqualTo(EngineError));
            Assert.That(run.Output, Does.Contain(
                "test:one: median 50000 ns, 99th percentile 50000 ns, maximum 50000 ns, hitches 0, bytes 0"));
            Assert.That(run.Error, Does.Contain(runsPath));
            Assert.That(path, Does.Not.Exist);
        }
        finally
        {
            held?.Dispose();
        }
    }

    [Test]
    public void Bench_ABaselinePathThatIsNoPath_ExitsThree_AndMeasuresNothing()
    {
        var run = TestBench.Run(["bench", "test", "--baselines", ""], OneScenario);

        Assert.That(run.ExitCode, Is.EqualTo(EngineError));
        Assert.That(run.Error, Does.Contain("as a baseline file"));
        Assert.That(run.Output, Is.Empty);
    }

    // The default is read under the folder econ was run in, so the report says which file that was, as a full
    // path, and that the path it came from is relative (progress.md, T22: *Decision*).
    [Test]
    public void Bench_WithNoBaselineFileNamed_ReadsTheDefaultUnderTheFolderItWasRunIn_AndSaysWhichFileThatWas()
    {
        var run = TestBench.Run(["bench", "test"], OneScenario);

        Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(run.Output, Does.Contain(
            $"baselines: {Path.GetFullPath(Path.Combine("benchmarks", "baselines.jsonl"))} (the default, "
            + $"'{Path.Combine("benchmarks", "baselines.jsonl")}' under the folder econ was run in)"));
    }
}
