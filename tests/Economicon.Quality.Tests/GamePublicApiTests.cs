// SPDX-License-Identifier: AGPL-3.0-only

using System.Xml.Linq;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a game in its own repository may reach. A game references the engine's assemblies, not its projects,
/// and an assembly reference carries only the public API: the engine names no game in its
/// <c>InternalsVisibleTo</c> list, so a game that compiles this way is a game that reached nothing else. The
/// sample game is built here exactly that way, source file by source file, away from the solution that gives
/// its own project the engine as a project reference.
/// </summary>
[Category("Slow")]
public class GamePublicApiTests
{
    // An internal class of the assembly whose module API the game is written against. The probe below reaches
    // for it to show this test has teeth: were the engine to let a game see its internals, the build it asks
    // for would succeed.
    private const string AnEngineInternal = "Economicon.Sim.ArchetypeTable";

    // What the compiler says about a name it can see in metadata but may not use.
    private const string Inaccessible = "CS0122";

    // The tiers the simulation ticks, as a project file spells them. Tier P is presentation: the mod kit asks
    // every mod to name its tier, so a mod's drawing half names one too (Economicon.ModSdk.targets, ECON0002),
    // and it is no more a game's simulation side than a project with no tier at all.
    private static readonly string[] TheTickedTiers = ["L", "A"];

    /// <summary>
    /// Every simulation project committed beside the engine under samples, by the folder its sources sit in: the
    /// ones the sim ticks, which are the ones that name tier L or A. A sample's drawing side names tier P or no
    /// tier at all and is built from the simulation it draws as well as from the engine, so it is no game on its
    /// own; no engine project names it among those that see internals, which
    /// <see cref="TheEngine_LetsNoSampleSeeItsInternals"/> holds.
    /// </summary>
    private static string[] TheGamesSourceFolders() =>
    [
        .. Directory.EnumerateFiles(Path.Combine(Worktree.Root, "samples"), "*.csproj", SearchOption.AllDirectories)
            .Where(project => TheTickedTiers.Any(tier =>
                File.ReadAllText(project).Contains(
                    $"<EconomiconSimTier>{tier}</EconomiconSimTier>", StringComparison.Ordinal)))
            .Select(project => Path.GetDirectoryName(project)!)
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>
    /// The idle game's drawing side and the program that runs it, by the folder their sources sit in. They name
    /// no tier, so the source above does not reach them, and they are built from the game's own simulation side
    /// as well as from the engine: these cases compile them against the game's assemblies and the engine's,
    /// which is what a game in its own repository would reference (work/m7-idle-game/progress.md, T1).
    /// </summary>
    private static string[] TheIdleGamesDrawingFolders() =>
    [
        .. Directory.EnumerateFiles(Path.Combine(Worktree.Root, "samples"), "IdleGame.*.csproj", SearchOption.AllDirectories)
            .Select(project => Path.GetDirectoryName(project)!)
            .Order(StringComparer.Ordinal),
    ];

    [Test]
    public void TheEngine_LetsNoSampleSeeItsInternals()
    {
        var samples = Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, "samples"), "*.csproj", SearchOption.AllDirectories)
            .Select(project => $"<InternalsVisibleTo Include=\"{Path.GetFileNameWithoutExtension(project)}\"")
            .ToList();
        var granted = Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, "src"), "*.csproj", SearchOption.AllDirectories)
            .SelectMany(project => samples
                .Where(sample => File.ReadAllText(project).Contains(sample, StringComparison.Ordinal))
                .Select(sample => $"{Path.GetFileName(project)}: {sample}"));

        Assert.Multiple(() =>
        {
            Assert.That(samples, Is.Not.Empty);
            Assert.That(granted, Is.Empty);
        });
    }

    [Test]
    [TestCaseSource(nameof(TheGamesSourceFolders))]
    public async Task Build_OfAGameOutsideTheSolution_AgainstTheEnginesAssemblies_Compiles(string sources)
    {
        using var folder = ScratchFolder.Create();
        var project = WriteTheGame(folder, sources, probe: null);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout, []);

        Assert.That(build.Errors, Is.Empty, build.Output);
        Assert.That(build.ExitCode, Is.Zero, build.Output);
    }

    [Test]
    [TestCaseSource(nameof(TheGamesSourceFolders))]
    public async Task Build_OfAGameOutsideTheSolution_ReachingPastThePublicApi_Fails(string sources)
    {
        using var folder = ScratchFolder.Create();
        var project = WriteTheGame(folder, sources, probe: $"internal static class Probe {{ private static readonly object Reached = new {AnEngineInternal}(); }}");

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout, []);

        Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
        Assert.That(build.Output, Does.Contain(Inaccessible));
    }

    [Test]
    [TestCaseSource(nameof(TheIdleGamesDrawingFolders))]
    public async Task Build_OfAGamesDrawingSideOutsideTheSolution_AgainstTheEnginesAssemblies_Compiles(string sources)
    {
        using var folder = ScratchFolder.Create();
        var project = WriteTheGame(folder, sources, probe: null, simTier: null);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout, []);

        Assert.That(build.Errors, Is.Empty, build.Output);
        Assert.That(build.ExitCode, Is.Zero, build.Output);
    }

    [Test]
    [TestCaseSource(nameof(TheIdleGamesDrawingFolders))]
    public async Task Build_OfAGamesDrawingSideOutsideTheSolution_ReachingPastThePublicApi_Fails(string sources)
    {
        using var folder = ScratchFolder.Create();
        var project = WriteTheGame(
            folder,
            sources,
            probe: $"internal static class Probe {{ private static readonly object Reached = new {AnEngineInternal}(); }}",
            simTier: null);

        var build = await DotnetBuild.RunAsync(project, FixtureProject.BuildTimeout, []);

        Assert.That(build.ExitCode, Is.Not.Zero, build.Output);
        Assert.That(build.Output, Does.Contain(Inaccessible));
    }

    /// <summary>
    /// The sources a project compiles from outside its own folder, read from the project file: the control
    /// wiring a program serving a game host links file by file rather than referencing as an assembly
    /// (src/DrivenHost/DrivenTicks.cs says why). They are read from the project rather than listed here, so a
    /// program that links one more shared file is compiled here too without this test being changed.
    /// </summary>
    private static IEnumerable<string> TheSourcesLinkedFromOutsideTheFolder(string sources)
    {
        var project = Directory.EnumerateFiles(sources, "*.csproj").Single();
        var ownFolder = sources + Path.DirectorySeparatorChar;
        return XDocument.Load(project).Descendants("Compile")
            .Select(linked => Path.GetFullPath(Path.Combine(sources, linked.Attribute("Include")!.Value)))
            .Where(file => !file.StartsWith(ownFolder, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);
    }

    // The game as its own project: its committed sources compiled against the engine assemblies the gate built
    // beside these tests, under an assembly name the engine grants no internals to, and beside them whatever
    // the project links from outside its own folder, exactly as that project compiles it. A fixture build
    // never builds into src/, which is why the engine arrives as built files rather than project references
    // (FixtureProject). A drawing side names no tier and is given the wider set of assemblies a frame is
    // drawn through, less the one its own sources build, which it would otherwise hold twice.
    private static string WriteTheGame(ScratchFolder folder, string sources, string? probe, string? simTier = "L")
    {
        if (probe is not null)
        {
            folder.Write("Probe.cs", probe);
        }

        var assemblies = simTier is null
            ? TheAssembliesAGamesDrawingSideCompilesAgainst.Where(assembly =>
                !string.Equals(assembly, Path.GetFileName(sources), StringComparison.Ordinal))
            : TheEngineAssembliesAGameCompilesAgainst;
        var references = string.Join(
            Environment.NewLine,
            assemblies.Select(assembly =>
                $"""    <Reference Include="{assembly}" HintPath="{Path.Combine(AppContext.BaseDirectory, assembly + ".dll")}" />"""));
        var tier = simTier is null ? "" : $"<EconomiconSimTier>{simTier}</EconomiconSimTier>";
        var linked = string.Join(
            Environment.NewLine,
            TheSourcesLinkedFromOutsideTheFolder(sources).Select(file =>
                $"""    <Compile Include="{file.Replace('\\', '/')}" Link="{Path.GetFileName(file)}" />"""));

        return folder.Write("GameOutsideTheSolution.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                {tier}
                <EconomiconAnalyzersAssembly>{FixtureProject.RulesAssembly}</EconomiconAnalyzersAssembly>
              </PropertyGroup>
              <ItemGroup>
                <Compile Include="{sources.Replace('\\', '/')}/*.cs" />
            {linked}
            {references}
              </ItemGroup>
            </Project>
            """);
    }

    // The engine's public API uses the logging package's types, so a game compiling against the engine needs
    // that assembly as well, exactly as the engine's own projects do.
    private static readonly string[] TheEngineAssembliesAGameCompilesAgainst =
    [
        "Economicon.Core", "Economicon.Content", "Economicon.Sim", "Microsoft.Extensions.Logging.Abstractions",
    ];

    // What a game's drawing side and its program compile against on top of those: the host that owns the
    // window and the frame, the renderer and the window system under it, the session and the network the sim
    // is advanced through, the store a game is saved to and loaded from, the reports a run leaves behind
    // (the host's own signatures name its crash guard), the interface library, and the game's own two
    // assemblies.
    private static readonly string[] TheAssembliesAGamesDrawingSideCompilesAgainst =
    [
        .. TheEngineAssembliesAGameCompilesAgainst,
        "Economicon.Host", "Economicon.Render", "Economicon.Platform", "Economicon.Session", "Economicon.Net",
        "Economicon.Persistence", "Economicon.Reports", "Economicon.UI", "Economicon.Mods", "IdleGame",
        "IdleGame.Presentation",
    ];
}
