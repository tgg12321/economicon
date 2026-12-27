// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// How econ starts another econ of the same build. Nothing here starts a process: what is tested is which
/// program a child would be started as and what comes before the verb on its command line.
/// </summary>
public class EconLaunchTests
{
    // econ.dll is beside these tests because the project references Economicon.Cli, so this is a folder a
    // launch can really be made for, as the build econ runs out of is.
    private static readonly string BesideTheBuild = AppContext.BaseDirectory;

    private static readonly string TheAssembly = Path.Combine(BesideTheBuild, "econ.dll");

    [Test]
    public void Of_AnEconStartedByItsOwnLauncher_StartsAChildWithThatLauncherAndNothingBeforeTheVerb()
    {
        var launcher = Path.Combine(BesideTheBuild, OperatingSystem.IsWindows() ? "econ.exe" : "econ");

        var launch = EconLaunch.Of(launcher, "econ", BesideTheBuild);

        Assert.That(
            launch?.Starting(["bench", "engine", "--json"]).CommandLine,
            Is.EqualTo($"{launcher} bench engine --json"));
    }

    [Test]
    public void Of_AnEconStartedThroughDotnet_StartsAChildWithThatDotnetAndItsOwnAssembly()
    {
        var dotnet = Path.Combine("usr", "share", "dotnet", "dotnet");

        var launch = EconLaunch.Of(dotnet, "econ", BesideTheBuild);

        Assert.That(
            launch?.Starting(["bench", "engine", "--json"]).CommandLine,
            Is.EqualTo($"{dotnet} {TheAssembly} bench engine --json"));
    }

    // A single-file or ahead-of-time published econ has no assembly beside it to point a dotnet at, and this
    // is what tells such a build apart before anything is measured: a run of it measures its scenarios in the
    // process it was started in (goal.md, *Done when*, item 2).
    [Test]
    public void Of_ABuildWithNoAssemblyBesideIt_IsNone() =>
        Assert.That(
            EconLaunch.Of(
                Path.Combine(BesideTheBuild, "no-such-econ-6f2a1c"), "no-such-econ-6f2a1c", BesideTheBuild),
            Is.Null);

    [Test]
    [TestCase(null, "econ")]
    [TestCase("econ", null)]
    public void Of_AProcessThatNamesNoProgramOrNoAssembly_IsNone(string? processPath, string? assemblyName) =>
        Assert.That(EconLaunch.Of(processPath, assemblyName, BesideTheBuild), Is.Null);

    /// <summary>
    /// A process whose parent asked it to measure the whole suite where it was started answers no launch at
    /// all, so it starts no child however many scenarios the suite holds. That is how a comparison measures
    /// both of its builds the same way, whichever commit the base build is of
    /// (<see cref="BenchInOneProcess"/>, questions.md, A2).
    /// </summary>
    // The variable is this process's, so the test restores whatever it found and runs beside nothing else.
    [Test]
    [NonParallelizable]
    public void OfThisBuild_AProcessAskedToMeasureInOneProcess_IsNone()
    {
        var before = Environment.GetEnvironmentVariable(BenchInOneProcess.Variable);
        try
        {
            Environment.SetEnvironmentVariable(BenchInOneProcess.Variable, null);
            Assert.That(
                EconLaunch.OfThisBuild(),
                Is.Not.Null,
                "econ.dll is beside these tests, so a launch of this build is there to be found");

            Environment.SetEnvironmentVariable(BenchInOneProcess.Variable, "1");

            Assert.That(EconLaunch.OfThisBuild(), Is.Null);
        }
        finally
        {
            Environment.SetEnvironmentVariable(BenchInOneProcess.Variable, before);
        }
    }
}
