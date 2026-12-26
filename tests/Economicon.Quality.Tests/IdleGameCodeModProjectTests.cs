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

    /// <summary>
    /// The mod's other half, the one the simulation never ticks: the screen it adds to the game, and the
    /// pack both halves are laid into. A modder is handed the two folders side by side.
    /// </summary>
    private static string ScreensFolder =>
        Path.Combine(Worktree.Root, "samples", "IdleGameCodeMod.Screens");

    /// <summary>The mod's project file, as a path from the repository's root with forward slashes.</summary>
    private const string ProjectPath = "samples/IdleGameCodeMod/IdleGameCodeMod.csproj";

    /// <summary>The other half's project file, the same way.</summary>
    private const string ScreensProjectPath =
        "samples/IdleGameCodeMod.Screens/IdleGameCodeMod.Screens.csproj";

    /// <summary>The projects a modder is handed, which are a mod of two halves and no project of ours.</summary>
    private static readonly string[] BothHalvesOfTheMod = [ProjectPath, ScreensProjectPath];

    /// <summary>
    /// The one project reference the mod holds, which is the drawing half naming the ticked half: a mod's
    /// own sibling, by a relative path that reaches no further than the folder beside it.
    /// </summary>
    private const string TheModsOwnOtherHalf = "../IdleGameCodeMod/IdleGameCodeMod.csproj";

    /// <summary>The assemblies the build produces, at the places under the pack the mod kit lays them.</summary>
    private static readonly string[] AssembliesInThePack =
    [
        $"code/IdleGameCodeMod.dll {PackAssemblyRuns.Simulation}",
        $"code/IdleGameCodeMod.Screens.dll {PackAssemblyRuns.Presentation}",
    ];

    /// <summary>The one package a mod installs: everything a mod is built with arrives in it.</summary>
    private const string TheModKit = "Economicon.ModSdk";

    /// <summary>The prefix this repository gives every setting of its own.</summary>
    private const string SettingPrefix = "Economicon";

    /// <summary>The build files this repository's own projects are built with, each from its root.</summary>
    private static readonly string[] TheRepositorysBuildFiles =
        ["Directory.Build.props", "quality/Economicon.props", "quality/Economicon.Tests.props"];

    [TestCaseSource(nameof(BothHalvesOfTheMod))]
    public void TheModsFolders_AreOnDiskWhereTheReadsBelowLookForThem(string project)
    {
        // Without this the reads could pass by finding nothing to read: a moved or renamed mod folder would
        // leave them reading an empty project and an empty readme.
        Assert.That(File.Exists(Path.Combine(Worktree.Root, project)), Is.True, project);
    }

    // The bug this catches: the mod being added to a solution to make it build, after which it is built with
    // the repository's own settings and no longer shows a modder anything about building a mod.
    [TestCaseSource(nameof(BothHalvesOfTheMod))]
    public void ModProject_IsInNoSolution_AndInNoSolutionFilter(string project)
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProjectsOfTheSolution(), Does.Not.Contain(project));
            foreach (var filter in SolutionFilters())
            {
                Assert.That(ProjectsOfTheFilter(filter), Does.Not.Contain(project), filter);
            }
        });
    }

    // The bug this catches: the mod reaching into the checkout for a project or a file, which builds here and
    // for nobody else - and which would hide a gap in what the mod kit's package actually ships. The one
    // reference a mod of two halves does hold is the drawing half naming the ticked half, which is a path
    // inside the modder's own folder and goes no further.
    [TestCaseSource(nameof(BothHalvesOfTheMod))]
    public void ModProject_NamesNoEngineProject_AndNoPathIntoTheRepository(string project)
    {
        var loaded = XDocument.Load(Path.Combine(Worktree.Root, project));
        var references = loaded
            .Descendants("ProjectReference")
            .Select(reference => reference.Attribute("Include")!.Value.Replace('\\', '/'));

        Assert.Multiple(() =>
        {
            Assert.That(references, Is.SubsetOf(new[] { TheModsOwnOtherHalf }));
            Assert.That(loaded.Descendants("Reference"), Is.Empty);
            Assert.That(
                File.ReadAllText(Path.Combine(Worktree.Root, project))
                    .Replace(TheModsOwnOtherHalf, "", StringComparison.Ordinal),
                Does.Not.Contain(".."));
        });
    }

    // The bug this catches: the mod naming a setting only this repository defines, so the sample builds here
    // and fails in a modder's folder with a message about a property they have never heard of.
    [TestCaseSource(nameof(BothHalvesOfTheMod))]
    public void ModProject_NamesNoSettingOnlyThisRepositoryDefines(string project)
    {
        var loaded = File.ReadAllText(Path.Combine(Worktree.Root, project));
        var named = SettingsOnlyThisRepositoryDefines()
            .Where(setting => loaded.Contains(setting, StringComparison.Ordinal));

        Assert.That(named, Is.Empty);
    }

    // The bug this catches: the readme and the project naming a version of the kit the engine does not ship,
    // which leaves a modder's first restore failing on a package that is not there.
    [TestCaseSource(nameof(BothHalvesOfTheMod))]
    public void ModProject_InstallsTheModKitAlone_AtTheVersionTheEngineShips(string project)
    {
        var packages = XDocument
            .Load(Path.Combine(Worktree.Root, project))
            .Descendants("PackageReference")
            .Select(package => $"{package.Attribute("Include")?.Value} {package.Attribute("Version")?.Value}");

        Assert.That(packages, Is.EqualTo(new[] { $"{TheModKit} {ShippedPackageSettings.Version}" }));
    }

    // The bug this catches: the two halves naming the same tier, which would either leave the drawing half
    // under the determinism bans or leave the ticked half with none of them and no stamp to be read at load.
    [Test]
    public void ModProjects_NameTheTierOfEachHalf_TheSimulationTicksOneAndNeverTheOther()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TierOf(ProjectPath), Is.EqualTo("L"));
            Assert.That(TierOf(ScreensProjectPath), Is.EqualTo("P"));
        });
    }

    [Test]
    public void Manifest_OfTheMod_SaysItCarriesCode_AndNamesTheAssembliesTheBuildLaysInThePack()
    {
        var read = PackManifest.Read(
            "samples/IdleGameCodeMod.Screens/pack",
            File.ReadAllBytes(Path.Combine(ScreensFolder, "pack", PackManifest.FileName)));

        Assert.Multiple(() =>
        {
            Assert.That(read.Error, Is.Null);
            Assert.That(read.Manifest!.CarriesCode, Is.True);
            Assert.That(
                read.Manifest!.Assemblies.Select(assembly => $"{assembly.Path} {assembly.Runs}"),
                Is.EqualTo(AssembliesInThePack));
        });
    }

    private static string? TierOf(string project) =>
        XDocument
            .Load(Path.Combine(Worktree.Root, project))
            .Descendants("EconomiconSimTier")
            .SingleOrDefault()
            ?.Value;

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
    // A path in the readme is read from either half of the mod or from the repository's root: the mod is two
    // folders a modder is handed side by side, and the readme in one of them names files of the other.
    private static bool Exists(string path) =>
        ThereIs(Path.Combine(Folder, path))
        || ThereIs(Path.Combine(ScreensFolder, path))
        || ThereIs(Path.Combine(Worktree.Root, path));

    private static bool ThereIs(string path)
    {
        var full = Path.GetFullPath(path);
        return File.Exists(full) || Directory.Exists(full);
    }
}
