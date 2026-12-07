// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Cli;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// A temporary probe for T14: CI's macOS job is the only place a base build fails, and it fails there with
/// CS0234 on Microsoft.Extensions, which neither Windows nor Linux reproduces. A hand-run build of the same
/// commit in a throwaway worktree with the same environment succeeded on macOS, so this one goes through
/// <see cref="BaseBuildCache"/> itself, three times, and carries what it said - which now includes what the
/// restore wrote. Deleted once it has answered.
/// </summary>
[Category("Slow")]
public class MacProbeTests
{
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(2);

    private string _folder = null!;

    [SetUp]
    public void MakeAFolder() =>
        _folder = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "economicon-mac-probe", Guid.NewGuid().ToString("N"))).FullName;

    [TearDown]
    public void RemoveTheFolder() => FolderRemoval.Delete(_folder);

    [Test]
    public void ThreeBaseBuildsOfHead_AllSucceed()
    {
        var said = new List<string>();
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            // A folder per attempt, so each one builds rather than reusing the last attempt's build.
            var cache = new BaseBuildCache(
                Worktree.Root, Path.Combine(_folder, $"cache{attempt}"), BuildTimeout);
            try
            {
                cache.Of("HEAD");
            }
            catch (InvalidOperationException failed)
            {
                said.Add($"PROBE attempt {attempt}: {failed.Message}");
            }
        }

        Assert.That(said, Is.Empty, string.Join(" ||| ", said));
    }
}
