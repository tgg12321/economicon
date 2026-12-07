// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// A temporary probe for T14: CI's macOS job fails every BaseBuildCacheTests build of this repo in a
/// throwaway worktree with CS0234 on Microsoft.Extensions, which no other operating system does and which
/// cannot be reproduced on Windows or on Linux. This runs the same build by hand and carries the whole of
/// what dotnet printed, so the macOS log says why. Deleted once it has answered.
/// </summary>
[Category("Slow")]
public class MacProbeTests
{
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
        var worktree = Path.Combine(_folder, "wt");
        var added = await Command.RunAsync(
            Worktree.Root, TimeSpan.FromMinutes(2), "git", ["worktree", "add", "--detach", "--quiet", worktree, "HEAD"]);
        Assert.That(added.ExitCode, Is.Zero, added.Output);

        try
        {
            var project = Path.Combine(worktree, "src", "Economicon.Cli", "Economicon.Cli.csproj");
            var build = await Command.RunAsync(
                worktree,
                TimeSpan.FromMinutes(5),
                "dotnet",
                ["build", project, "--configuration", "Release", "--nologo", "--verbosity:normal"]);
            var assets = Path.Combine(worktree, "src", "Economicon.Cli", "obj", "project.assets.json");
            var assetsSays = File.Exists(assets)
                ? $"assets names the logging package: "
                    + File.ReadAllText(assets)
                        .Contains("Microsoft.Extensions.Logging.Abstractions", StringComparison.Ordinal)
                : "no assets file at all";

            Assert.That(
                build.ExitCode,
                Is.Zero,
                $"PROBE worktree '{worktree}'. PROBE {assetsSays}. PROBE temp '{Path.GetTempPath()}'. "
                    + $"PROBE output: {build.Output}");
        }
        finally
        {
            await Command.RunAsync(
                Worktree.Root, TimeSpan.FromMinutes(2), "git", ["worktree", "remove", "--force", worktree]);
        }
    }
}
