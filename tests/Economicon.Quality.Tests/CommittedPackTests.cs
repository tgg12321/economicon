// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// Every pack committed in this repo, read through the engine's own manifest reader. Refusing a range no
/// version could match tightens a field every pack already writes, so the packs on disk are the evidence
/// that the tightening breaks none of them. The manifests are found by scanning rather than listed here, so
/// a pack committed later is read the day it is written.
/// </summary>
public class CommittedPackTests
{
    [Test]
    public void Manifests_AreOnDiskWhereTheReadBelowLooksForThem()
    {
        // Without this the read could pass by finding nothing to read: a moved samples or packs folder would
        // leave it reading an empty list of manifests.
        Assert.That(Manifests(), Is.Not.Empty);
    }

    [Test]
    public void Read_EveryPackCommittedInTheRepo_HasNoFault()
    {
        var faults = new List<string>();
        foreach (var manifest in Manifests())
        {
            // The folder stands in for the pack's name, so a fault points at the manifest's place in the repo
            // rather than at an ID the manifest may be the thing that got wrong.
            var read = PackManifest.Read(RepoPathOf(Path.GetDirectoryName(manifest)!), File.ReadAllBytes(manifest));
            if (read.Error is { } fault)
            {
                faults.Add(fault.ToString());
            }
        }

        Assert.That(faults, Is.Empty);
    }

    private static string[] Manifests() =>
    [
        .. Directory
            .EnumerateFiles(Worktree.Root, PackManifest.FileName, SearchOption.AllDirectories)
            .Where(static path => !IsBuildOutput(path))
            .Select(RepoPathOf)
            .Order(StringComparer.Ordinal)
            .Select(path => Path.Combine(Worktree.Root, path)),
    ];

    private static bool IsBuildOutput(string path) =>
        RepoPathOf(path).Contains("/bin/", StringComparison.Ordinal)
        || RepoPathOf(path).Contains("/obj/", StringComparison.Ordinal);

    private static string RepoPathOf(string path) =>
        Path.GetRelativePath(Worktree.Root, path).Replace(Path.DirectorySeparatorChar, '/');
}
