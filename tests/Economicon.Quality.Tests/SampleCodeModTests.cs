// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Xml.Linq;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The sample mod is a modder's project that happens to be committed here: it is in no solution, names no
/// project, path or setting of this repository, and therefore builds nowhere but from the packages the engine
/// ships (work/m6-sample-mod/goal.md, *Done when*). These read the committed files; building it is
/// SampleCodeModBuildTests.
/// </summary>
public class SampleCodeModTests
{
    private const string Folder = "samples/SampleCodeMod";
    private const string Project = Folder + "/SampleCodeMod.csproj";

    private static readonly string FolderPath = Path.Combine(Worktree.Root, Folder);

    // What a build of the sample reads as text, so a reference into this repository would have to be in one
    // of these to take effect.
    private static readonly string[] SourceText = [".cs", ".csproj", ".json", ".props", ".targets", ".config"];

    // The one property of the engine's the mod does say: the SDK package's targets read it to stamp the tier
    // and to pick the rules, so it is the mod's own to write (src/Economicon.ModSdk/build/Economicon.ModSdk.targets).
    private static readonly string[] SettingsTheSdkPackageItselfDefines = ["EconomiconSimTier"];

    // Where this repository's own build settings are written: everything a project inside the checkout gets
    // for free and a modder's project does not.
    private static readonly string[] TheRepositorysBuildFiles =
    [
        "Directory.Build.props",
        "Directory.Packages.props",
        "quality/Economicon.props",
        "quality/Packages.props",
    ];

    [Test]
    public void SampleCodeMod_IsInNoSolutionOrSolutionFilter()
    {
        // A project in the solution is built with this repository's settings and package versions, which is
        // the opposite of what the sample proves. It is not in the filters either, for the same reason.
        Assert.Multiple(() =>
        {
            Assert.That(NamingTheSample(ProjectsOfTheSolution()), Is.Empty, "Economicon.slnx");

            foreach (var filter in Directory.EnumerateFiles(Path.Combine(Worktree.Root, ".github"), "*.slnf"))
            {
                Assert.That(NamingTheSample(ProjectsOf(filter)), Is.Empty, filter);
            }
        });
    }

    [Test]
    public void SampleCodeMod_NamesNoEngineProject()
    {
        // A project reference is how every other sample in this folder reaches the engine, and it is exactly
        // what a modder cannot write: they have no checkout. The mod names the package instead.
        Assert.That(FilesNaming("ProjectReference"), Is.Empty);
    }

    [Test]
    public void SampleCodeMod_NamesNoPathOutOfItsOwnFolder()
    {
        // Every path the mod writes is inside its own folder, so the folder is the whole mod: a modder copies
        // it anywhere on their disk and nothing it names has moved.
        Assert.That(FilesNaming(".."), Is.Empty);
    }

    [Test]
    public void SampleCodeMod_NamesNoSettingOnlyThisRepositorysBuildDefines()
    {
        // Derived from the build files rather than listed here, so a setting introduced later is covered the
        // day it appears. The sample may name only what the SDK package's own targets read.
        var repositoryOnly = SettingsOfTheRepositorysBuild()
            .Except(SettingsTheSdkPackageItselfDefines, StringComparer.Ordinal)
            .ToArray();

        Assert.That(repositoryOnly, Is.Not.Empty, "the repository's build files define no setting of their own");
        Assert.Multiple(() =>
        {
            foreach (var setting in repositoryOnly)
            {
                Assert.That(FilesNaming(setting), Is.Empty, setting);
            }
        });
    }

    [Test]
    public void TheGuide_SaysPlainlyThatModCodeIsNotSandboxed()
    {
        // The one thing a modder - and the player who installs what they write - has to be told outright, and
        // the page says it in a heading of its own (goal.md, *Done when*).
        var guide = ModdingGuide.Text;

        Assert.Multiple(() =>
        {
            Assert.That(guide, Does.Contain("## Mod code is not sandboxed"));
            Assert.That(guide, Does.Contain("There is no sandbox"));
        });
    }

    [Test]
    public void SampleCodeMod_NamesTheSdkPackageVersionTheEngineShips()
    {
        // The version is written out, as a modder writes it, so nothing of this repository's reaches the
        // build - and is held here to the version this checkout packs, so the two cannot drift apart.
        var reference = XDocument
            .Load(Path.Combine(Worktree.Root, Project))
            .Descendants("PackageReference")
            .Single(package => string.Equals(
            package.Attribute("Include")?.Value, "Economicon.ModSdk", StringComparison.Ordinal));

        Assert.That(reference.Attribute("Version")?.Value, Is.EqualTo(ShippedPackageSettings.Version));
    }

    /// <summary>The sample's own files, bin and obj of an earlier build left out.</summary>
    internal static IEnumerable<string> SourceFiles() => SourceFilesOf(FolderPath);

    /// <summary>The committed files of one folder of the sample, bin and obj of an earlier build left out.</summary>
    internal static IEnumerable<string> SourceFilesOf(string folder) =>
        Directory
            .EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Where(file => !IsBuiltOutput(Path.GetRelativePath(folder, file)));

    private static bool IsBuiltOutput(string pathInTheMod) =>
        pathInTheMod
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(folder =>
                folder.Equals("bin", StringComparison.OrdinalIgnoreCase)
                || folder.Equals("obj", StringComparison.OrdinalIgnoreCase));

    private static string[] NamingTheSample(IEnumerable<string?> projects) =>
        [.. projects.Where(project => project is not null && project.Contains("SampleCodeMod", StringComparison.Ordinal))!];

    private static string[] FilesNaming(string text) =>
        [.. SourceFiles()
            .Where(file => SourceText.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
            .Where(file => File.ReadAllText(file).Contains(text, StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(Worktree.Root, file))];

    /// <summary>
    /// The settings this repository's build invents, as the names its build files declare: a mod built from
    /// the packages alone has none of them, so naming one is a mod that only builds in a checkout.
    /// </summary>
    private static string[] SettingsOfTheRepositorysBuild() =>
        [.. TheRepositorysBuildFiles
            .SelectMany(file => XDocument.Load(Path.Combine(Worktree.Root, file)).Descendants("PropertyGroup"))
            .SelectMany(group => group.Elements())
            .Select(setting => setting.Name.LocalName)
            .Where(name => name.StartsWith("Economicon", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

    private static string?[] ProjectsOfTheSolution() =>
        [.. XDocument.Load(Path.Combine(Worktree.Root, "Economicon.slnx"))
            .Descendants("Project")
            .Select(project => project.Attribute("Path")?.Value)];

    private static string?[] ProjectsOf(string file)
    {
        using var filter = JsonDocument.Parse(File.ReadAllText(file));
        return [.. filter.RootElement.GetProperty("solution").GetProperty("projects").EnumerateArray()
            .Select(project => project.GetString())];
    }
}
