// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the engine ships is declared in one file and nowhere else. The engine is renamed once the whole of it
/// is named Mercator (work/m6-mod-sdk/goal.md), and a package id that is its project's name, with the version
/// in a single place, makes that rename a rename of folders and nothing more.
/// </summary>
public partial class ShippedPackageSettingsTests
{
    private const int MatchTimeoutMilliseconds = 1000;

    // What a project would declare to take its package's name or version out of the settings file's hands.
    private static readonly string[] PerProjectPackageIdentity = ["<PackageId>", "<PackageVersion>", "<Version>"];

    // What the repo's own build files are named.
    private static readonly string[] BuildFilePatterns = ["*.csproj", "*.props", "*.targets"];

    // Folders no build file of the repo's own lives in: the build's output and the tests' scratch space.
    private static readonly string[] NotTheRepos = ["bin", "obj", "artifacts", "tmp", ".git"];

    [Test]
    public void TheSettingsFile_DeclaresAVersionNuGetAccepts()
    {
        var version = ShippedPackageSettings.Version;

        Assert.That(
            NuGetVersion().IsMatch(version),
            Is.True,
            $"{ShippedPackageSettings.FileName} declares the version {version}, which is not "
                + "Major.Minor.Patch with an optional pre-release suffix.");
    }

    [Test]
    public void NoOtherBuildFile_DeclaresTheVersionThePackagesShipAt()
    {
        var declaring = BuildFilesHolding($"<{ShippedPackageSettings.VersionProperty}>");

        Assert.That(
            declaring,
            Is.EqualTo(new[] { ShippedPackageSettings.FileName }),
            $"The version every package ships at belongs in {ShippedPackageSettings.FileName} alone, and is "
                + $"declared in {string.Join(", ", declaring)}.");
    }

    [Test]
    public void NoProject_DeclaresAPackageIdOrAVersionOfItsOwn()
    {
        var declaring = BuildFilesHolding(PerProjectPackageIdentity).Where(IsAProject);

        Assert.That(
            declaring,
            Is.Empty,
            $"A package's name is its project's and its version comes from {ShippedPackageSettings.FileName}, "
                + $"but {string.Join(", ", declaring)} names one itself.");
    }

    // NuGet takes Major.Minor.Patch with an optional pre-release suffix, and rejects anything else on upload
    // (https://learn.microsoft.com/en-us/nuget/concepts/package-versioning).
    [GeneratedRegex(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$", RegexOptions.ExplicitCapture, MatchTimeoutMilliseconds)]
    private static partial Regex NuGetVersion();

    private static bool IsAProject(string repoPath) =>
        repoPath.EndsWith(".csproj", StringComparison.Ordinal);

    /// <summary>
    /// The repo's own build files holding any of <paramref name="declarations"/>, as paths from the checkout
    /// with forward slashes, in path order.
    /// </summary>
    private static IReadOnlyList<string> BuildFilesHolding(params string[] declarations) =>
        [.. BuildFiles()
            .Where(file => declarations.Any(declaration =>
                File.ReadAllText(Path.Combine(Worktree.Root, file)).Contains(declaration, StringComparison.Ordinal)))
            .Order(StringComparer.Ordinal)];

    private static IEnumerable<string> BuildFiles() =>
        BuildFilePatterns
            .SelectMany(pattern => Directory.EnumerateFiles(Worktree.Root, pattern, SearchOption.AllDirectories))
            .Select(path => Path.GetRelativePath(Worktree.Root, path).Replace(Path.DirectorySeparatorChar, '/'))
            .Where(path => !path.Split('/').Any(part => NotTheRepos.Contains(part, StringComparer.OrdinalIgnoreCase)));
}
