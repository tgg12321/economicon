// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Xml.Linq;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Session;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The rules that keep presentation apart (design section 3): nothing headless and no simulation assembly
/// reaches it, it is never a simulation assembly itself, the library it adopts stays behind engine types, and
/// it keeps no statics. They hold for the stand-in mod's two halves as they do for the engine's: a later
/// presentation project is added to <see cref="PresentationProjects"/> and is held to the same rules.
/// </summary>
/// <remarks>
/// <c>Economicon.Cli</c> is not one of the headless projects below: <c>econ bench</c> runs the presentation
/// suite, whose scenarios open a window and pump input, and the engine suite's sprites-load scene, so econ
/// holds the renderer (work/m4-render-core/questions.md, A1), and the benchmark program links econ's scenario
/// code, so it reaches whatever econ reaches. What replaces the reference ban for both is stronger, since it
/// checks what a run really loads rather than what a project file says: <c>Economicon.Cli.WithoutSdl.Tests</c>
/// runs their work with SDL made unloadable.
/// </remarks>
public class PresentationArchitectureTests
{
    // Each presentation project by its folder from the repo's root, which is where its declared public API
    // files sit and also the name of the assembly it builds. testmods/TestMod.Presentation is the stand-in
    // mod's own presentation side (work/m4-publication/progress.md, T6), held to the engine's own rules: a mod
    // ships the same way. The sample's two presentation projects (work/m4-sample/progress.md, T2) and the idle
    // game's (work/m7-idle-game/progress.md, T1) are held to them too: the reader's side a game writes and the
    // program that composes it are the shape a real game ships in, so what the engine forbids itself is
    // forbidden there as well.
    // testmods/TestMod.BadScreens and testmods/TestMod.ScreensThrow are deliberately not here. They are
    // presentation assemblies, but they exist only to be refused by the loader, and the rules below read an
    // assembly the test project loaded by name: referencing them would put them in the default context,
    // which is the very thing Economicon.Mods.Tests keeps every stand-in mod out of.
    private static readonly string[] PresentationProjects =
    [
        "src/Economicon.Platform",
        "src/Economicon.Render",
        "testmods/TestMod.Presentation",
        "src/Economicon.Host",
        "src/Economicon.UI",
        "src/Economicon.DevTools",
        "src/Economicon.Moments",
        "src/Economicon.Audio",
        "samples/SampleScene.Presentation",
        "samples/SampleScene.Run",
        "samples/IdleGame.Presentation",
        "samples/IdleGame.Run",
        "samples/SampleScreen.Presentation",
        "samples/SampleScreen.Run",
    ];

    // The presentation assemblies that read a def type of their own out of a pack and so carry a reader a
    // source generator wrote: the samples' small programs, which read the look settings of what they
    // draw, and the stand-in mod, which declares the def type carrying the properties of the widget kind it
    // registers (work/m5-layout-files/progress.md, T7) - a def type a mod declares can be read only with
    // metadata the mod's own assembly carries, or the engine would have to name it. And this assembly, read
    // by the test that proves what that exemption is.
    private static readonly string[] AssembliesThatReadADefTypeOfTheirOwn =
        ["SampleScene.Run", "IdleGame.Run", "SampleScreen.Run", "TestMod.Presentation"];

    private const string ThisAssembly = "Economicon.Quality.Tests";

    // The projects that carry the renderer and the window system behind it, which the sample screen's own
    // interface code reaches neither of. One name a line: the guard scan reads a bracket followed by the
    // word Platform as a test marked for one operating system, which on one line this would be.
    private static readonly string[] TheRendererProjects =
    [
        "Economicon.Render",
        "Economicon.Platform",
    ];

    // What a project file writes to stop a reference arriving through another project, read back as the one
    // setting it is: a list, because a project file may write a property more than once.
    private static readonly string[] TrueAlone = ["true"];

    // The in-game development tools, named here because the rule below is about what may reach them.
    private const string TheDevelopmentTools = "Economicon.DevTools";

    // The surface a game collects a moment report through, named here for the same reason.
    private const string TheReportSurface = "Economicon.Moments";

    // What this repo calls its own games, samples and stand-in mods, which no engine assembly may name:
    // a report has to work for any game, so the engine's side of it knows none of them
    // (work/report-hotkey/goal.md, "One ordinary bound action starts a report in a hosted game").
    private static readonly string[] NamesOfThisReposGamesAndMods =
        ["SampleScene", "SampleBasePack", "SamplePack", "IdleGame", "TestMod", "testpack", "sample:", "idle:"];

    // The headless projects, which carry no tier stamp and must still stay free of presentation.
    private static readonly string[] HeadlessProjects =
    [
        "Economicon.Core", "Economicon.HotReload", "Economicon.Sim", "Economicon.Testing",
        // A crash report is read without a window (work/crash-reports/goal.md, *Done when*), so neither the
        // reports themselves nor the program that leaves one on purpose may reach presentation.
        "Economicon.Reports", "Economicon.CrashSmoke",
    ];

    // The folders the repo's layout keeps projects in (CLAUDE.md, *Layout*).
    private static readonly string[] ProjectFolders =
        ["src", "tests", "benchmarks", "samples", "testmods"];

    private static readonly string[] PresentationAssemblies =
        [.. PresentationProjects.Select(project => project.Split('/')[^1])];

    // The engine's own presentation projects. The stand-in mod's presentation side is left out of the rule on
    // sim state alone: it reads the publications its own simulation side registers, so it references
    // Economicon.Sim by design (testmods/TestMod.Presentation/TestMod.Presentation.csproj).
    private static readonly string[] EnginePresentationAssemblies =
        [.. PresentationProjects.Where(project => project.StartsWith("src/", StringComparison.Ordinal))
            .Select(project => project.Split('/')[^1])];

    // The projects that hold a world's state, decide the order its commands apply in or carry them: input
    // reaches the sim only as a command through a session (principle 5, design section 4.7), so presentation
    // reaches none of them and nothing on its side of that seam can name the world or its stores.
    private static readonly string[] AssembliesThatWriteOrOrderSimState =
        ["Economicon.Sim", "Economicon.Session", "Economicon.Net", "Economicon.Persistence"];

    [TestCaseSource(nameof(ProjectsHeldApartFromPresentation))]
    public void HeadlessOrSimulationProject_ReferencesNoPresentationProject_DirectlyOrThroughAnother(string project)
    {
        var reached = ProjectReferences.ReachedFrom(Path.Combine(Worktree.Root, project));

        Assert.That(reached.Intersect(PresentationAssemblies, StringComparer.Ordinal), Is.Empty);
    }

    /// <summary>
    /// The player settings live in a presentation assembly, which is what makes the rule above a rule about
    /// them: no simulation assembly reaches presentation, so none can reach the registry, and a world a sim
    /// ticks cannot depend on a player's choices (work/window-settings/goal.md, *Never in the simulation*).
    /// Without this, moving the registry into a headless assembly would leave the test above green while the
    /// sim gained a way to read a setting.
    /// </summary>
    [Test]
    public void ThePlayerSettingsRegistry_LivesInAPresentationAssembly()
    {
        var registry = typeof(PlayerSettings).Assembly.GetName().Name;

        Assert.That(registry, Is.AnyOf(PresentationAssemblies));
    }

    [TestCaseSource(nameof(EnginePresentationAssemblies))]
    public void PresentationMod_HasOnlyPublicAccessToEnginePresentation(string assembly)
    {
        var friends = Assembly.Load(new AssemblyName(assembly))
            .GetCustomAttributes<System.Runtime.CompilerServices.InternalsVisibleToAttribute>()
            .Select(friend => new AssemblyName(friend.AssemblyName).Name);
        Assert.That(friends, Does.Not.Contain("TestMod.Presentation").IgnoreCase);
    }

    // Without this, the test above would pass on a search of the repo that found no project at all, and a
    // simulation assembly added later would quietly go unchecked.
    [Test]
    public void ProjectsHeldApartFromPresentation_AreEveryHeadlessProjectAndEverySimulationAssembly()
    {
        Assert.That(
            ProjectsHeldApartFromPresentation().Select(project => Path.GetFileNameWithoutExtension(project)),
            Is.EquivalentTo(
            [
                "Economicon.Authority", "Economicon.Content", "Economicon.Core", "Economicon.CrashSmoke",
                "Economicon.FloatMath", "Economicon.HotReload", "Economicon.Persistence",
                "Economicon.Reports", "Economicon.Session", "Economicon.Sim", "Economicon.Testing",
                "IdleGame", "IdleGameCodeMod", "SampleBasePack", "SampleCodeMod",
                "SampleScreenPack",
                "TestMod", "TestMod.Authority", "TestMod.BadDeclaration", "TestMod.LateLibrary",
                "TestMod.NeedsLibrary", "TestMod.NeedsWithdrawn", "TestMod.NoDeclaration",
                "TestMod.Rebuilt.One", "TestMod.Rebuilt.Two", "TestMod.Shelf", "TestMod.Throws",
                "TestMod.WideShelf",
            ]));
    }

    /// <summary>
    /// The control server both econ and a game host serve a world out of is a type of one of the projects
    /// held apart from presentation above, so moving it into a project that reaches a window would fail that
    /// rule rather than pass unseen (work/m4-control-screenshots/goal.md, outcome 1).
    /// </summary>
    [Test]
    public void TheControlServer_LivesInAProjectHeldApartFromPresentation()
    {
        var holdingTheServer = typeof(ControlServer).Assembly.GetName().Name;

        Assert.That(
            ProjectsHeldApartFromPresentation().Select(Path.GetFileNameWithoutExtension),
            Contains.Item(holdingTheServer));
    }

    /// <summary>
    /// The in-game development tools are their own assembly, which the game's own program adds to the host
    /// it built: the game host never reaches them, so a release program that leaves that line out loads
    /// neither the tools nor the key that opens them (work/m5-devtools-console/questions.md, A1). Nothing
    /// headless and no simulation assembly reaches them either, which the rule above holds every presentation
    /// project to; this names the tools, so the goal's own layering is one test and not a list entry.
    /// </summary>
    [Test]
    public void TheDevelopmentTools_AreReachedByNoHeadlessOrSimulationProject_AndNotByTheGameHost()
    {
        string[] mustNotReachTheTools =
        [
            .. ProjectsHeldApartFromPresentation(),
            "src/Economicon.Host/Economicon.Host.csproj",
        ];

        Assert.That(
            mustNotReachTheTools.Select(
                project => ProjectReferences.ReachedFrom(Path.Combine(Worktree.Root, project))),
            Has.All.Not.Contains(TheDevelopmentTools));
    }

    /// <summary>
    /// The report surface is the game's program's to compose, exactly as the tools are: the host it collects
    /// a moment from never references it, so a game that reports no moments does not carry it and no pack of
    /// the engine's that a host loads binds the report's key by itself.
    /// </summary>
    [Test]
    public void TheReportSurface_IsReachedByNoHeadlessOrSimulationProject_AndNotByTheGameHost()
    {
        string[] mustNotReachIt =
        [
            .. ProjectsHeldApartFromPresentation(),
            "src/Economicon.Host/Economicon.Host.csproj",
        ];

        Assert.That(
            mustNotReachIt.Select(
                project => ProjectReferences.ReachedFrom(Path.Combine(Worktree.Root, project))),
            Has.All.Not.Contains(TheReportSurface));
    }

    /// <summary>
    /// None of the engine assemblies a moment report is collected and written by names one of this repo's
    /// own games, samples or stand-in mods. A report has to work for any game through the public surface
    /// alone, so the engine's side of it cannot know which game is reporting (work/report-hotkey/goal.md,
    /// "One ordinary bound action starts a report in a hosted game"). Econ is left out on purpose: it carries
    /// the presentation bench suite, which runs the sample (<see cref="Econ_ReachesPresentation_ForThePresentationBenchSuiteItRuns"/>).
    /// </summary>
    [TestCase("src/Economicon.Moments")]
    [TestCase("src/Economicon.Reports")]
    [TestCase("src/Economicon.Host")]
    public void EngineProjectAMomentReportIsMadeBy_NamesNoGameSampleOrStandInModOfThisRepo(string project)
    {
        var named = Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, project), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(file => File.ReadAllLines(file).Select(line => $"{file}: {line}"))
            .Where(line => Array.Exists(NamesOfThisReposGamesAndMods,
                name => line.Contains(name, StringComparison.Ordinal)));

        Assert.That(named, Is.Empty);
    }

    /// <summary>
    /// A game host serves the control API out of that headless library and reaches no part of econ: econ
    /// holds the renderer for its presentation bench suite and carries every verb, scenario and format of
    /// the command-line tool, none of which belongs in a game's build.
    /// </summary>
    [Test]
    public void TheGameHost_ReachesNoPartOfEcon()
    {
        var reached = ProjectReferences.ReachedFrom(
            Path.Combine(Worktree.Root, "src/Economicon.Host/Economicon.Host.csproj"));

        Assert.That(reached, Does.Not.Contain("Economicon.Cli"));
    }

    // Without this, a project in a folder the search does not reach would be held to no rule at all.
    [Test]
    public void ProjectFoldersSearched_HoldEveryProjectOfTheSolution()
    {
        var solution = XDocument.Load(Path.Combine(Worktree.Root, "Economicon.slnx"))
            .Descendants("Project")
            .Select(project => project.Attribute("Path")!.Value.Split('/')[0]);

        Assert.That(solution.Distinct(StringComparer.Ordinal), Is.SubsetOf(ProjectFolders));
    }

    /// <summary>
    /// The sample screen's own interface code draws through the engine's and never through a renderer of its
    /// own (work/m5-sample-screen/goal.md, <i>Only engine UI</i>): it names no renderer project and takes
    /// none through another either, which is what the property below settles. A game's own screens are
    /// written this way, so a renderer call there does not compile
    /// (<see cref="SampleScreenRendererBuildTests"/>).
    /// </summary>
    [Test]
    public void TheSampleScreensInterfaceCode_NamesNoRendererProject_AndTakesNoneThroughAnother()
    {
        var project = Path.Combine(
            Worktree.Root, "samples/SampleScreen.Presentation/SampleScreen.Presentation.csproj");

        Assert.Multiple(() =>
        {
            Assert.That(
                ProjectReferences.DirectlyFrom(project),
                Has.None.AnyOf(TheRendererProjects),
                "the sample screen's interface code names a renderer project of its own");
            Assert.That(
                XDocument.Load(project).Descendants("DisableTransitiveProjectReferences").Select(set => set.Value),
                Is.EqualTo(TrueAlone),
                "a renderer reached through Economicon.UI would compile there");
        });
    }

    /// <summary>
    /// And the program that composes the host keeps its renderer reference: the draw list the screen writes
    /// is given to the renderer there, so the split above is a split and not a screen nothing draws.
    /// </summary>
    [Test]
    public void TheSampleScreensProgram_KeepsItsRendererReference()
    {
        var reached = ProjectReferences.DirectlyFrom(
            Path.Combine(Worktree.Root, "samples/SampleScreen.Run/SampleScreen.Run.csproj"));

        Assert.That(reached, Contains.Item("Economicon.Render"));
    }

    /// <summary>
    /// econ is the one program that reaches presentation: it runs the presentation bench suite, whose
    /// scenarios open a window and pump input (<c>PresentationSuite</c>). It still starts no SDL in a verb
    /// that does not render, which <c>SdlStaysUnloadedTests</c> shows by reading the loaded native modules.
    /// </summary>
    [Test]
    public void Econ_ReachesPresentation_ForThePresentationBenchSuiteItRuns()
    {
        var reached = ProjectReferences.ReachedFrom(
            Path.Combine(Worktree.Root, "src/Economicon.Cli/Economicon.Cli.csproj"));

        Assert.That(reached, Contains.Item("Economicon.Platform"));
    }

    /// <summary>
    /// The benchmark program reaches presentation only the way econ does, through econ: it runs the engine's
    /// own loads against BenchmarkDotNet and names no window, input or drawing itself.
    /// </summary>
    [Test]
    public void TheBenchmarkProgram_ReachesPresentationOnlyThroughEcon()
    {
        var project = Path.Combine(
            Worktree.Root, "benchmarks/Economicon.Benchmarks/Economicon.Benchmarks.csproj");

        Assert.That(
            ProjectReferences.DirectlyFrom(project).Intersect(PresentationAssemblies, StringComparer.Ordinal),
            Is.Empty);
    }

    [Test]
    public void ProjectReferences_ReachedFromATestProject_IncludeWhatItsProjectReferencesInTurn()
    {
        var reached = ProjectReferences.ReachedFrom(
            Path.Combine(Worktree.Root, "tests/Economicon.Render.Tests/Economicon.Render.Tests.csproj"));

        // Economicon.Platform is reached only through Economicon.Render, which draws on its GPU device, and
        // Economicon.Content only through Economicon.Platform, which loads its input bindings through it;
        // Economicon.Audio through Economicon.Platform too, which answers the audio assembly's sound device
        // seam with SDL's own device (work/engine-audio/progress.md, T7); Economicon.Core, whose structured
        // log they all write to, through any of them; the allocation helper directly. The stand-in
        // presentation mod is reached from its own test project and from nothing else.
        Assert.That(reached, Is.EquivalentTo(
        [
            "Economicon.Render",
            "Economicon.Platform",
            "Economicon.Audio",
            "Economicon.Core",
            "Economicon.Content",
            "Economicon.Testing",
        ]));
    }

    /// <summary>
    /// A presentation project reaches no project that writes or orders sim state, so a type of it cannot
    /// name the world or one of its stores however the code is written. What a bound action gives the sim is
    /// a command, and it crosses a seam the host wires (<see cref="CommandSubmission"/>).
    /// </summary>
    [TestCaseSource(nameof(EnginePresentationAssemblies))]
    public void PresentationProject_ReachesNoProjectThatWritesOrOrdersSimState(string assembly)
    {
        var reached = ProjectReferences.ReachedFrom(
            Path.Combine(Worktree.Root, $"src/{assembly}/{assembly}.csproj"));

        Assert.That(reached.Intersect(AssembliesThatWriteOrOrderSimState, StringComparer.Ordinal), Is.Empty);
    }

    /// <summary>
    /// What the submission presentation hands a command to takes is what the session's own submit takes
    /// after the player slot the host owns: a command type and the payload bytes. The glue can give the
    /// session a command and nothing else.
    /// </summary>
    [Test]
    public void TheSubmissionABoundActionsCommandCrosses_TakesWhatTheSessionsOwnSubmitTakes()
    {
        var crossed = typeof(CommandSubmission).GetMethod(nameof(CommandSubmission.Invoke))!.GetParameters();
        var submit = typeof(PlaySession).GetMethod(nameof(PlaySession.Submit))!.GetParameters();

        Assert.That(
            crossed.Select(parameter => parameter.ParameterType),
            Is.EqualTo(submit.Skip(1).Select(parameter => parameter.ParameterType)).AsCollection);
    }

    [TestCaseSource(nameof(PresentationAssemblies))]
    public void PresentationAssembly_CarriesNoSimTierStamp(string assembly)
    {
        var presentation = Assembly.Load(new AssemblyName(assembly));

        Assert.That(presentation.GetCustomAttribute<SimAssemblyAttribute>(), Is.Null);
    }

    [TestCaseSource(nameof(PresentationProjects))]
    public void PresentationAssembly_NamesNoAdoptedLibraryTypeInItsDeclaredPublicApi(string project)
    {
        var declared = PresentationAssembly.DeclaredPublicApi(project);

        Assert.That(declared, Has.None.Match(PresentationAssembly.AdoptedLibraryTypeName));
    }

    [TestCaseSource(nameof(PresentationAssemblies))]
    public void PresentationAssembly_HasNoStaticFieldOfItsOwn(string assembly)
    {
        // A def type can only be read with a reader a source generator writes, which keeps its options and
        // the field names it reads in statics of its own (work/m4-sample/questions.md, A1). Those are the
        // generator's and hold nothing the assembly decides; every other static field there is still the
        // assembly's own and still fails here.
        var generated = AssembliesThatReadADefTypeOfTheirOwn.Contains(assembly, StringComparer.Ordinal)
            ? PresentationAssembly.StaticFieldsOfAGeneratedJsonReader(assembly)
            : [];

        Assert.That(PresentationAssembly.StaticFields(assembly).Except(generated, StringComparer.Ordinal), Is.Empty);
    }

    /// <summary>
    /// That the one exemption above reaches what a source generator writes and nothing else, read off this
    /// test assembly, which holds both a generated reader and static fields of its own.
    /// </summary>
    [Test]
    public void StaticFieldsOfAGeneratedJsonReader_OfAnAssemblyThatAlsoHoldsStaticsOfItsOwn_AreTheReadersAlone()
    {
        var generated = PresentationAssembly.StaticFieldsOfAGeneratedJsonReader(ThisAssembly);

        Assert.That(generated, Is.Not.Empty, "a generated reader keeps what it reads with in statics");
        Assert.That(generated, Has.All.StartsWith(nameof(ANumberJson)));
        Assert.That(
            PresentationAssembly.StaticFields(ThisAssembly),
            Has.Some.StartsWith(nameof(PresentationArchitectureTests)),
            "a static field the assembly's own code declares is still one of its own");
    }

    // Every project file the repo keeps whose tier stamp makes it a simulation assembly, and the headless
    // projects beside them, each by its path from the repo's root. Only the folders the layout puts projects
    // in are searched: build output is not source, and the slow tests write scratch projects of their own
    // under the git-ignored tmp/ while this runs.
    private static IEnumerable<string> ProjectsHeldApartFromPresentation()
    {
        var simulation = ProjectFolders
            .SelectMany(folder => Directory.EnumerateFiles(
                Path.Combine(Worktree.Root, folder), "*.csproj", SearchOption.AllDirectories))
            .Select(project => Path.GetRelativePath(Worktree.Root, project).Replace('\\', '/'))
            .Where(project => !project.Split('/').Any(folder => folder is "bin" or "obj"))
            // Tier P is the mod kit's word for presentation: a mod says which of the three tiers it is, and
            // the sim never ticks that one, so a project naming it is held to the presentation rules above
            // and not to these. The engine's own presentation projects name no tier at all
            // (quality/Economicon.props), so this excludes nothing of ours.
            .Where(project => XDocument.Load(Path.Combine(Worktree.Root, project))
                .Descendants("EconomiconSimTier")
                .Any(tier => !string.Equals(tier.Value, "P", StringComparison.Ordinal)));

        return simulation
            .Concat(HeadlessProjects.Select(project => $"src/{project}/{project}.csproj"))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
    }
}
