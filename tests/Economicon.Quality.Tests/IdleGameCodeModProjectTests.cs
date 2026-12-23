// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Xml.Linq;
using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The folder a modder copies to write a mod with code in it: the idle game's C# mod as it is committed. What
/// it has to be is a project of a modder's own - in none of this repository's solutions, naming no project,
/// path or setting of the repository's, installing the mod kit alone - and a pack whose manifest says it
/// carries code and names the assembly the build lays in it (work/m7-idle-mods/goal.md, "C# mod").
/// </summary>
public class IdleGameCodeModProjectTests
{
    /// <summary>The mod as it is committed, which is the folder a modder is handed.</summary>
    private static string Folder => Path.Combine(Worktree.Root, "samples", "IdleGameCodeMod");

    /// <summary>The mod's project file, as a path from the repository's root with forward slashes.</summary>
    private const string ProjectPath = "samples/IdleGameCodeMod/IdleGameCodeMod.csproj";

    /// <summary>The assembly the build produces, at the place under the pack the mod kit lays it.</summary>
    private const string AssemblyInThePack = "code/IdleGameCodeMod.dll";

    /// <summary>The one package a mod installs: everything a mod is built with arrives in it.</summary>
    private const string TheModKit = "Economicon.ModSdk";

    /// <summary>The prefix this repository gives every setting of its own.</summary>
    private const string SettingPrefix = "Economicon";

    /// <summary>The build files this repository's own projects are built with, each from its root.</summary>
    private static readonly string[] TheRepositorysBuildFiles =
        ["Directory.Build.props", "quality/Economicon.props", "quality/Economicon.Tests.props"];

    [Test]
    public void TheModsFolder_IsOnDiskWhereTheReadsBelowLookForIt()
    {
        // Without this the reads could pass by finding nothing to read: a moved or renamed mod folder would
        // leave them reading an empty project and an empty readme.
        Assert.That(File.Exists(Path.Combine(Worktree.Root, ProjectPath)), Is.True, ProjectPath);
    }

    // The bug this catches: the mod being added to a solution to make it build, after which it is built with
    // the repository's own settings and no longer shows a modder anything about building a mod.
    [Test]
    public void ModProject_IsInNoSolution_AndInNoSolutionFilter()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProjectsOfTheSolution(), Does.Not.Contain(ProjectPath));
            foreach (var filter in SolutionFilters())
            {
                Assert.That(ProjectsOfTheFilter(filter), Does.Not.Contain(ProjectPath), filter);
            }
        });
    }

    // The bug this catches: the mod reaching into the checkout for a project or a file, which builds here and
    // for nobody else - and which would hide a gap in what the mod kit's package actually ships.
    [Test]
    public void ModProject_NamesNoEngineProject_AndNoPathIntoTheRepository()
    {
        var project = File.ReadAllText(Path.Combine(Worktree.Root, ProjectPath));

        Assert.Multiple(() =>
        {
            Assert.That(project, Does.Not.Contain("ProjectReference"));
            Assert.That(project, Does.Not.Contain("<Reference"));
            Assert.That(project, Does.Not.Contain(".."));
        });
    }

    // The bug this catches: the mod naming a setting only this repository defines, so the sample builds here
    // and fails in a modder's folder with a message about a property they have never heard of.
    [Test]
    public void ModProject_NamesNoSettingOnlyThisRepositoryDefines()
    {
        var project = File.ReadAllText(Path.Combine(Worktree.Root, ProjectPath));
        var named = SettingsOnlyThisRepositoryDefines()
            .Where(setting => project.Contains(setting, StringComparison.Ordinal));

        Assert.That(named, Is.Empty);
    }

    // The bug this catches: the readme and the project naming a version of the kit the engine does not ship,
    // which leaves a modder's first restore failing on a package that is not there.
    [Test]
    public void ModProject_InstallsTheModKitAlone_AtTheVersionTheEngineShips()
    {
        var packages = XDocument
            .Load(Path.Combine(Worktree.Root, ProjectPath))
            .Descendants("PackageReference")
            .Select(package => $"{package.Attribute("Include")?.Value} {package.Attribute("Version")?.Value}");

        Assert.That(packages, Is.EqualTo(new[] { $"{TheModKit} {ShippedPackageSettings.Version}" }));
    }

    [Test]
    public void Manifest_OfTheMod_SaysItCarriesCode_AndNamesTheAssemblyTheBuildLaysInThePack()
    {
        var read = PackManifest.Read(
            "samples/IdleGameCodeMod/pack",
            File.ReadAllBytes(Path.Combine(Folder, "pack", PackManifest.FileName)));

        Assert.Multiple(() =>
        {
            Assert.That(read.Error, Is.Null);
            Assert.That(read.Manifest!.CarriesCode, Is.True);
            Assert.That(
                read.Manifest!.Assemblies.Select(assembly => $"{assembly.Path} {assembly.Runs}"),
                Is.EqualTo(new[] { $"{AssemblyInThePack} {PackAssemblyRuns.Simulation}" }));
        });
    }

    // The bug this catches: a readme that sends a modder to a file that has since been renamed or moved, which
    // nothing else would notice because nobody runs a readme.
    [Test]
    public void Readme_OfTheMod_NamesOnlyPathsThatExist()
    {
        var missing = PathsNamedInTheReadme().Where(path => !Exists(path));

        Assert.That(missing, Is.Empty);
    }

    // The bug this catches: a readme that leaves out the one thing a player cannot find out for themselves -
    // that a mod's code runs with the game's own permissions - or that never reaches a command, leaving a
    // modder with a folder they cannot build or check.
    [Test]
    public void Readme_OfTheMod_SaysTheCodeIsNotSandboxed_AndNamesTheCommandsThatBuildAndCheckIt()
    {
        var readme = File.ReadAllText(Path.Combine(Folder, "README.md"));

        Assert.Multiple(() =>
        {
            Assert.That(readme, Does.Contain("not sandboxed"));
            Assert.That(readme, Does.Contain("dotnet build"));
            Assert.That(readme, Does.Contain("econ content validate"));
            Assert.That(readme, Does.Contain("econ content code"));
            Assert.That(readme, Does.Contain("pack/pack.json"));
        });
    }

    /// <summary>
    /// Every setting this repository's own build files define that the mod kit's package knows nothing
    /// about. The kit's targets travel with the package, so a setting they name is a setting a modder's own
    /// folder understands; every other one is this checkout's alone.
    /// </summary>
    private static string[] SettingsOnlyThisRepositoryDefines()
    {
        var kit = File.ReadAllText(
            Path.Combine(Worktree.Root, "src", "Economicon.ModSdk", "build", "Economicon.ModSdk.targets"));
        return
        [
            .. TheRepositorysBuildFiles
                .SelectMany(file => SettingsNamedIn(Path.Combine(Worktree.Root, file)))
                .Where(setting => !kit.Contains(setting, StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
    }

    /// <summary>The engine's own settings a build file names, each by the name a project would write.</summary>
    private static IEnumerable<string> SettingsNamedIn(string file)
    {
        var text = File.ReadAllText(file);
        for (var at = text.IndexOf(SettingPrefix, StringComparison.Ordinal); at >= 0;
             at = text.IndexOf(SettingPrefix, at + 1, StringComparison.Ordinal))
        {
            var end = at + SettingPrefix.Length;
            while (end < text.Length && char.IsAsciiLetter(text[end]))
            {
                end++;
            }

            yield return text[at..end];
        }
    }

    private static string[] ProjectsOfTheSolution() =>
    [
        .. XDocument
            .Load(Path.Combine(Worktree.Root, "Economicon.slnx"))
            .Descendants("Project")
            .Select(project => project.Attribute("Path")!.Value.Replace('\\', '/')),
    ];

    private static string[] SolutionFilters() =>
        [.. Directory.EnumerateFiles(Path.Combine(Worktree.Root, ".github"), "*.slnf").Order(StringComparer.Ordinal)];

    private static string[] ProjectsOfTheFilter(string filter)
    {
        using var read = JsonDocument.Parse(File.ReadAllText(filter));
        return
        [
            .. read.RootElement.GetProperty("solution").GetProperty("projects").EnumerateArray()
                .Select(project => project.GetString()!.Replace('\\', '/')),
        ];
    }

    /// <summary>
    /// Every path the readme names, as it names it: a word inside a code span that carries a separator, which
    /// is what a path a modder would type or open looks like. Options and bare words are not paths and are
    /// left out, and so is anything under the build output the readme tells the modder to look in, which
    /// exists only once they have built.
    /// </summary>
    private static string[] PathsNamedInTheReadme()
    {
        var readme = File.ReadAllText(Path.Combine(Folder, "README.md"));
        return
        [
            .. readme
                .Split('`', StringSplitOptions.None)
                .Where(static (_, at) => at % 2 == 1)
                .SelectMany(static span => span.Split(
                    [' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries))
                .Where(static word => word.Contains('/', StringComparison.Ordinal))
                .Where(static word => !word.Contains("bin/", StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// Whether a path the readme names leads somewhere. The readme's paths are written from the mod's own
    /// folder, which is where a modder stands while they follow it, with the engine's own paths resolved from
    /// the checkout beside it.
    /// </summary>
    private static bool Exists(string path)
    {
        var inTheMod = Path.GetFullPath(Path.Combine(Folder, path));
        var inTheCheckout = Path.GetFullPath(Path.Combine(Worktree.Root, path));
        return File.Exists(inTheMod) || Directory.Exists(inTheMod)
            || File.Exists(inTheCheckout) || Directory.Exists(inTheCheckout);
    }
}
