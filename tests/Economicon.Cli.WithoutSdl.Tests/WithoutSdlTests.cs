// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Benchmarks;
using Economicon.Platform;
using NUnit.Framework;

namespace Economicon.Cli.WithoutSdl.Tests;

/// <summary>
/// What econ loads: the verbs that do not render run with SDL made unloadable, so a machine with no GPU
/// driver still runs them (goal.md, <c>Zero allocation and benchmark</c>). It replaces the reference ban
/// <c>PresentationArchitectureTests</c> held econ and the benchmark program to before <c>econ bench</c> drew
/// a frame (work/m4-render-core/questions.md, A1), and is the stronger check of the two: it reads what a run
/// really loads rather than what a project file says.
/// </summary>
/// <remarks>
/// A project of its own because <see cref="NativeLibrary.SetDllImportResolver"/> can be set once for an
/// assembly and holds for the whole process: every test that draws would fail beside these.
/// </remarks>
[NonParallelizable]
public class WithoutSdlTests
{
    // Design section 9: 0 ok.
    private const int Ok = 0;

    private static readonly TimeSpan BenchmarkTickTimeout = TimeSpan.FromSeconds(30);

    [OneTimeSetUp]
    public void MakeSdlUnloadable() =>
        NativeLibrary.SetDllImportResolver(
            typeof(SDL.SDL3).Assembly,
            (library, _, _) => throw new DllNotFoundException(
                $"This test made '{library}' unloadable: nothing but a rendering verb may reach SDL."));

    // The negative control: without it every test below would pass on a process that can load SDL perfectly
    // well and prove nothing at all.
    [Test]
    public void App_WithSdlUnloadable_CannotStart() =>
        Assert.That(() => new App(), Throws.TypeOf<DllNotFoundException>());

    [TestCase("info")]
    [TestCase("info", "--json")]
    [TestCase("rules", "samples")]
    [TestCase("rules", "samples", "--json")]
    public void Verb_ThatDrawsNothing_RunsWithSdlUnloadable(params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(arguments, output, error, TimeProvider.System);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(exitCode, Is.EqualTo(Ok));
        Assert.That(output.ToString(), Is.Not.Empty);
    }

    // The benchmark program links econ's scenario code too, so it reaches whatever econ reaches: its own
    // measured tick loads no SDL either.
    [Test]
    public void DiagLoadBenchmark_WithSdlUnloadable_RunsItsTicks()
    {
        var cost = DiagLoadBenchmark.Run(warmUpTicks: 1, measuredTicks: 1);

        Assert.That(cost.Median, Is.GreaterThan(TimeSpan.Zero).And.LessThan(BenchmarkTickTimeout));
    }
}
