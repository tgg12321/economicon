// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Mercator.Quality.Tests;

/// <summary>
/// econ ships SDL's native build for the three desktop systems and for nothing else. The package carries one
/// per system it supports, phones included, and the SDK copies every one of them beside the output of any
/// project that reaches <c>Mercator.Platform</c>: 80 MB of the 84 MB econ's Release build came to, and a
/// 128-character path through the iOS framework (work/m4-platform-input/progress.md, T10). The engine is
/// PC-only, so the phone builds are waste - and on Windows, where a path is capped at 260 characters, that
/// one is long enough to put a checkout of this repo under a deep folder over the cap, which is how it took
/// the base-build cache's throwaway worktrees down.
/// </summary>
/// <remarks>
/// The build goes to a scratch folder rather than to <see cref="WhereTheBuildNormallyLands"/>, because what
/// is asserted is what this build copies and an incremental build into src/ would still be carrying whatever
/// an earlier build left there. Every path is measured as the one it would have had in that normal folder,
/// which is the longest the repo's own build reaches. Its intermediate files go there too: every reference has
/// another path in this build, so it compiles everything, and in src/ the next real build would have to again.
/// It runs no analyzers, because it is read for the files it copies and the gate's own build ran them.
/// </remarks>
[Category("Slow")]
public class DesktopOnlySdlRuntimesTests
{
    /// <summary>
    /// What a path of the build may be, counted from the repo root. Windows caps a path at 260 characters
    /// (MAX_PATH), and the repo root itself and the cache folders a test builds in take the rest; 120 leaves
    /// room for both. The desktop runtimes' own longest path is far under it, so the cap is the phone
    /// runtimes' and nothing else.
    /// </summary>
    private const int LongestPath = 120;

    /// <summary>Where a plain <c>dotnet build -c Release</c> of econ puts its output.</summary>
    private static readonly string WhereTheBuildNormallyLands =
        $"src/Mercator.Cli/bin/Release/{FixtureProject.TargetFramework}";

    // The systems the engine runs on (goal.md of work/m4-platform-input, *Decisions already made*), by the
    // runtime identifier the package names the 64-bit native build of each one with.
    private static readonly string[] Desktop = ["win-x64", "linux-x64", "osx-x64"];

    // What a desktop runtime identifier starts with, before the processor. Every other beginning the package
    // ships (android, ios) is a phone or a tablet.
    private static readonly string[] DesktopSystems = ["win", "linux", "osx"];

    // A build takes about 15 s warm; two minutes means something is stuck.
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    private ScratchFolder _scratch = null!;
    private string[] _files = null!;

    [OneTimeSetUp]
    public async Task BuildEconAsync()
    {
        _scratch = ScratchFolder.Create();
        var build = await DotnetBuild.RunAsync(
            Path.Combine(Worktree.Root, "src", "Mercator.Cli", "Mercator.Cli.csproj"),
            BuildTimeout,
            "--configuration", "Release",
            $"-p:ArtifactsPath={_scratch.Root}",
            $"-p:MercatorAnalyzersAssembly={FixtureProject.RulesAssembly}",
            "-p:RunAnalyzers=false");

        Assert.That(build.ExitCode, Is.Zero, build.Output);
        var output = _scratch.PathOf(Path.Combine("bin", "Mercator.Cli", "release"));
        _files = [.. Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(output, file).Replace('\\', '/'))];
    }

    [OneTimeTearDown]
    public void RemoveTheBuild() => _scratch.Dispose();

    [Test]
    public void EconsReleaseBuild_CarriesNoNativeBuildForAPhoneOrATablet()
    {
        var shipped = ShippedRuntimes();

        Assert.That(
            shipped.Where(runtime => !DesktopSystems.Contains(runtime.Split('-')[0], StringComparer.Ordinal)),
            Is.Empty,
            $"econ ships a native build for a system the engine does not run on, of {string.Join(", ", shipped)}");
    }

    [Test]
    public void EconsReleaseBuild_CarriesTheNativeBuildOfEveryDesktopSystem()
    {
        Assert.That(ShippedRuntimes(), Is.SupersetOf(Desktop));
    }

    [Test]
    public void EconsReleaseBuild_HasNoPathThatWouldCrowdTheWindowsLimit()
    {
        var longest = _files.MaxBy(file => file.Length) ?? "";
        var path = $"{WhereTheBuildNormallyLands}/{longest}";

        Assert.That(path.Length, Is.LessThan(LongestPath), path);
    }

    // The systems the build carries a native library for, by the folder name each one's files sit under.
    private IReadOnlyList<string> ShippedRuntimes() =>
        [.. _files
            .Where(file => file.StartsWith("runtimes/", StringComparison.Ordinal))
            .Select(file => file.Split('/')[1])
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
}
