// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// A temporary probe for T14: CI's macOS job fails BaseBuildCacheTests' build of this repo in a throwaway
/// worktree with CS0234 on Microsoft.Extensions, which no other operating system does and which cannot be
/// reproduced on Windows or on Linux. This runs the same build the same way, three times, and on the first
/// failure carries the whole of what dotnet printed and what the restore wrote, so the macOS log says why.
/// Deleted once it has answered.
/// </summary>
[Category("Slow")]
public class MacProbeTests
{
    private const string Package = "Microsoft.Extensions.Logging.Abstractions";

    private string _folder = null!;

    [SetUp]
    public void MakeAFolder() =>
        _folder = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "economicon-mac-probe", Guid.NewGuid().ToString("N"))).FullName;

    [TearDown]
    public void RemoveTheFolder() => FolderRemoval.Delete(_folder);

    [Test]
    public async Task TheBuildOfHeadInAThrowawayWorktree_Succeeds()
    {
        // What BaseBuildCache sets on the build it runs, so this probe differs from it in nothing but the
        // verbosity it asks for.
        Environment.SetEnvironmentVariable("MSBUILDDISABLENODEREUSE", "1");

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await BuildOnce(attempt);
        }
    }

    private async Task BuildOnce(int attempt)
    {
        var worktree = Path.Combine(_folder, $"wt{attempt}");
        var added = await Command.RunAsync(
            Worktree.Root,
            TimeSpan.FromMinutes(2),
            "git",
            ["worktree", "add", "--detach", "--quiet", worktree, "HEAD"]);
        Assert.That(added.ExitCode, Is.Zero, added.Output);

        try
        {
            var project = Path.Combine(worktree, "src", "Economicon.Cli", "Economicon.Cli.csproj");
            var build = await Command.RunAsync(
                worktree,
                TimeSpan.FromMinutes(5),
                "dotnet",
                ["build", project, "--configuration", "Release", "--nologo", "--verbosity:normal"]);
            if (build.ExitCode == 0)
            {
                return;
            }

            Assert.Fail(
                $"PROBE attempt {attempt}. PROBE worktree '{worktree}'. PROBE temp '{Path.GetTempPath()}'. "
                    + $"PROBE cli assets: {AssetsOf(worktree, "Economicon.Cli")}. "
                    + $"PROBE core assets: {AssetsOf(worktree, "Economicon.Core")}. "
                    + $"PROBE global packages: {GlobalPackages()}. "
                    + $"PROBE output: {build.Output}");
        }
        finally
        {
            await Command.RunAsync(
                Worktree.Root, TimeSpan.FromMinutes(2), "git", ["worktree", "remove", "--force", worktree]);
        }
    }

    // Whether the project's restore named the package at all, and what it recorded for the project reference.
    private static string AssetsOf(string worktree, string project)
    {
        var assets = Path.Combine(worktree, "src", project, "obj", "project.assets.json");
        if (!File.Exists(assets))
        {
            return "no assets file";
        }

        var written = File.ReadAllText(assets);
        var core = written.IndexOf("Economicon.Core/1.0.0", StringComparison.Ordinal);
        return $"names the package: {written.Contains(Package, StringComparison.Ordinal)}, "
            + $"bytes {written.Length}, around the core entry: "
            + (core < 0 ? "none" : written.Substring(core, Math.Min(400, written.Length - core)));
    }

    // Where a restore installs a package, and what is in this package's folder there.
    private static string GlobalPackages()
    {
        var folder = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        var package = Path.Combine(folder, Package.ToLowerInvariant());
        if (!Directory.Exists(package))
        {
            return $"'{package}' is not there";
        }

        var versions = Directory.GetDirectories(package);
        var files = versions.Length == 1
            ? string.Join(", ", Directory.GetFiles(versions[0]).Select(Path.GetFileName))
            : "more than one version";
        return $"'{package}' holds {string.Join(", ", versions.Select(Path.GetFileName))}; files: {files}";
    }
}
