// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using Mercator.Core;
using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace Mercator.Quality.Tests;

/// <summary>
/// What a modder does: a project in a folder of their own, one package reference, and a module that compiles
/// against the engine's public API under the rules the engine itself is held to (work/m6-mod-sdk/goal.md,
/// *Done when*). The folder is outside the checkout and nothing in it names a path into the checkout, so no
/// setting, package version or project reference of the repository's reaches this build.
/// </summary>
[Category("Slow")]
public class ModOutsideTheRepositoryTests
{
    private const string ModProject = "harvest/Harvest.csproj";
    private const string PrivateLibraryProject = "tally/Tally.csproj";
    private const string WallClockProject = "wall-clock/WallClock.csproj";
    private const string DriftProject = "drift/Drift.csproj";
    private const string TierAProject = "tier-a/TierA.csproj";
    private const string HouseStyleProject = "own-style/OwnStyle.csproj";
    private const string PresentationProject = "screen/Screen.csproj";
    private const string NoTierProject = "no-tier/NoTier.csproj";
    private const string OddTierProject = "odd-tier/OddTier.csproj";
    private const string NoGeneratedInfoProject = "no-generated-info/NoGeneratedInfo.csproj";
    private const string PresentationNoGeneratedInfoProject = "screen-no-generated-info/ScreenNoGeneratedInfo.csproj";
    private const string ForcedCollectionProject = "collect/Collect.csproj";
    private const string RenamedContentProject = "renamed/Renamed.csproj";
    private const string PackWithNoManifestProject = "no-manifest/NoManifest.csproj";

    // Restoring and compiling one small project against a local feed takes seconds; three minutes is the
    // allowance for a PC the owner is gaming on.
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(3));

    private static readonly string[] OnlyTheBannedSymbolError = ["RS0030"];

    // What a mod that brings screens of its own compiles against beyond the simulation: the loader, which
    // carries the contract for a pack's screens, and the interface library its types come from.
    private static readonly string[] TheInterfaceLibraryAndTheLoader = ["Mercator.Mods", "Mercator.UI"];

    // The engine's presentation assemblies, which a mod the sim ticks may not name however the kit ships
    // them: the simulation reaches no window (design section 3).
    private static readonly string[] ThePresentationAssembliesOfTheEngine =
        ["Mercator.Audio", "Mercator.Platform", "Mercator.Render", "Mercator.UI"];

    // Two calls off the list every assembly is held to, each reported under the same rule.
    private static readonly string[] TheBannedSymbolErrorTwice = ["RS0030", "RS0030"];

    // What a mod's build output holds: the mod itself and the modder's own library, and no engine assembly.
    private static readonly string[] TheModAndItsPrivateLibrary = ["Harvest.dll", "Tally.dll"];

    // A mod that does not say which tier it is built to, whatever else is wrong with it.
    private static readonly string[] OnlyTheMissingTierError = ["ECON0002"];

    // A mod that has a pack folder but no manifest in it, which is a folder no game can load as a pack.
    private static readonly string[] OnlyTheMissingManifestError = ["ECON0003"];

    // A mod the sim ticks whose build writes no generated assembly info, which is where the tier stamp goes.
    private static readonly string[] OnlyTheUnwritableStampError = ["ECON0004"];

    // What the mod's pack folder holds once the build has laid it out, in path order: the modder's own
    // manifest and content file, and under code/ the mod and the modder's library, as the output holds them.
    private static readonly string[] TheManifestTheContentAndTheAssemblies =
    [
        Path.Combine("code", "Harvest.dll"),
        Path.Combine("code", "Tally.dll"),
        Path.Combine("data", "harvest.json"),
        "pack.json",
    ];

    // The econ built beside these tests, which is the content check a player's game would run on the pack.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    // The modder has to be told what to write and what it may say, in the message itself: a mod's build is
    // the one place a modder meets the tiers at all.
    private static readonly IResolveConstraint NamesThePropertyAndItsValues = Does
        .Contain("MercatorSimTier").And
        .Contain("L (").And
        .Contain("A (").And
        .Contain("P (");

    // The modder turned one property off and lost another property's effect, so the message has to name
    // both: the one to put back and the one whose stamp it carries.
    private static readonly IResolveConstraint NamesBothProperties = Does
        .Contain("GenerateAssemblyInfo").And
        .Contain("MercatorSimTier");

    // The determinism rules goal.md asks a mod's build to be held to, in the order a build reports them:
    // floating point in tier L state, enumerating a Dictionary, mutable static state, and async sim code.
    private static readonly string[] TheDeterminismRules = ["ECON0100", "ECON0101", "ECON0102", "ECON0103"];

    // What a build of this folder reads or writes as text: the project, the restore settings, the sources,
    // and the props, targets and asset files the restore generates from them.
    private static readonly string[] BuildText =
        [".cs", ".csproj", ".config", ".props", ".targets", ".json", ".cache", ".editorconfig"];

    private ScratchFolder _folder = null!;
    private string[] _engineAssemblies = null!;
    private BuildResult _mod = null!;
    private BuildResult _wallClock = null!;
    private BuildResult _drift = null!;
    private BuildResult _tierA = null!;
    private BuildResult _ownStyle = null!;
    private BuildResult _presentation = null!;
    private BuildResult _noTier = null!;
    private BuildResult _oddTier = null!;
    private BuildResult _noGeneratedInfo = null!;
    private BuildResult _presentationNoGeneratedInfo = null!;
    private BuildResult _forcedCollection = null!;
    private BuildResult _packWithNoManifest = null!;

    /// <summary>
    /// Writes the modder's folder and builds both projects in it once: every case below reads one of the two
    /// builds, so the gate pays for the feed and the restores a single time.
    /// </summary>
    [OneTimeSetUp]
    public async Task BuildAModFromThePackagesAsync()
    {
        var feed = await PackedFeed.OfThisCheckoutAsync();

        // The engine assemblies, as the packages this checkout actually produces rather than a list written
        // here: whatever the engine ships for a mod to compile against is what a mod's output may not hold.
        _engineAssemblies =
        [
            .. feed.Packages.Keys
                .Where(id => !string.Equals(id, "Mercator.ModSdk", StringComparison.Ordinal))
                .Select(id => id + ".dll")
                .Order(StringComparer.Ordinal),
        ];

        _folder = ScratchFolder.CreateOutsideTheRepository();
        _folder.Write(ModRestoreSettings.FileName, ModRestoreSettings.OnlyFrom(feed));
        _folder.Write(ModProject, ModProjectFile("L", "../" + PrivateLibraryProject));
        _folder.Write("harvest/HarvestModule.cs", HarvestModuleSource);
        _folder.Write("harvest/pack/pack.json", ManifestOf("harvest", "Harvest.dll"));
        _folder.Write("harvest/pack/data/harvest.json", ContentFile);
        _folder.Write(PrivateLibraryProject, ModProjectFile("L"));
        _folder.Write("tally/Tally.cs", TallySource);
        _folder.Write(WallClockProject, ModProjectFile("L"));
        _folder.Write("wall-clock/WallClock.cs", WallClockSource);
        _folder.Write(DriftProject, ModProjectFile("L"));
        _folder.Write("drift/Drift.cs", DriftSource);
        _folder.Write("drift/Share.cs", FloatingPointSource);
        _folder.Write(TierAProject, ModProjectFile("A"));
        _folder.Write("tier-a/Share.cs", FloatingPointSource);
        _folder.Write(HouseStyleProject, ModProjectFile("L"));
        _folder.Write("own-style/Tally.cs", OwnStyleSource);
        _folder.Write(PresentationProject, ModProjectFile("P"));
        _folder.Write("screen/Share.cs", FloatingPointSource);
        _folder.Write("screen/Screens.cs", PackScreensSource);
        _folder.Write("screen/LitScene.cs", LitSceneSource);
        _folder.Write(NoTierProject, ModProjectFile(null));
        _folder.Write("no-tier/Share.cs", FloatingPointSource);
        _folder.Write(OddTierProject, ModProjectFile("l"));
        _folder.Write("odd-tier/Share.cs", FloatingPointSource);
        _folder.Write(NoGeneratedInfoProject, ModProjectFile("L", writesItsOwnAssemblyInfo: true));
        _folder.Write("no-generated-info/Share.cs", FloatingPointSource);
        _folder.Write(
            PresentationNoGeneratedInfoProject, ModProjectFile("P", writesItsOwnAssemblyInfo: true));
        _folder.Write("screen-no-generated-info/Share.cs", FloatingPointSource);
        _folder.Write(ForcedCollectionProject, ModProjectFile("P"));
        _folder.Write("collect/Collect.cs", ForcedCollectionSource);
        _folder.Write(PackWithNoManifestProject, ModProjectFile("L"));
        _folder.Write("no-manifest/Tally.cs", TallySource);
        _folder.Write("no-manifest/pack/data/harvest.json", ContentFile);

        _mod = await DotnetBuild.RunAsync(_folder.PathOf(ModProject), BuildTimeout);
        _wallClock = await DotnetBuild.RunAsync(_folder.PathOf(WallClockProject), BuildTimeout);
        _drift = await DotnetBuild.RunAsync(_folder.PathOf(DriftProject), BuildTimeout);
        _tierA = await DotnetBuild.RunAsync(_folder.PathOf(TierAProject), BuildTimeout);
        _ownStyle = await DotnetBuild.RunAsync(_folder.PathOf(HouseStyleProject), BuildTimeout);
        _presentation = await DotnetBuild.RunAsync(_folder.PathOf(PresentationProject), BuildTimeout);
        _noTier = await DotnetBuild.RunAsync(_folder.PathOf(NoTierProject), BuildTimeout);
        _oddTier = await DotnetBuild.RunAsync(_folder.PathOf(OddTierProject), BuildTimeout);
        _noGeneratedInfo = await DotnetBuild.RunAsync(_folder.PathOf(NoGeneratedInfoProject), BuildTimeout);
        _presentationNoGeneratedInfo = await DotnetBuild.RunAsync(
            _folder.PathOf(PresentationNoGeneratedInfoProject), BuildTimeout);
        _forcedCollection = await DotnetBuild.RunAsync(_folder.PathOf(ForcedCollectionProject), BuildTimeout);
        _packWithNoManifest = await DotnetBuild.RunAsync(
            _folder.PathOf(PackWithNoManifestProject), BuildTimeout);
    }

    [OneTimeTearDown]
    public void RemoveTheFolder() => _folder.Dispose();

    [Test]
    public void ModFolder_NamesNoPathIntoTheCheckout()
    {
        // The modder's own files and everything the restore wrote beside them: if none of it reaches into
        // the checkout, nothing of the repository's settings or references can have taken part in the build.
        var naming = Directory
            .EnumerateFiles(_folder.Root, "*", SearchOption.AllDirectories)
            .Where(file => BuildText.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
            .Where(file => File.ReadAllText(file).Contains(Worktree.Root, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        Assert.That(
            naming,
            Is.Empty,
            $"The mod's folder reaches into the checkout, in {string.Join(", ", naming)}.");
    }

    [Test]
    public void ModWithAStoreAndASystem_BuildsFromTheOnePackageReference()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_mod.Errors, Is.Empty, _mod.Output);
            Assert.That(_mod.ExitCode, Is.Zero, _mod.Output);
        });
    }

    [Test]
    public void ModReadingTheWallClock_FailsWithTheRuleTheEngineIsHeldTo()
    {
        // The project names no analyzer package of its own: the rule arrives with the SDK package alone, and
        // under the same diagnostic ID the engine's own tier L assemblies fail on (SimBannedCallTests).
        Assert.Multiple(() =>
        {
            Assert.That(_wallClock.ExitCode, Is.Not.Zero, _wallClock.Output);
            Assert.That(
                _wallClock.Errors.Select(error => error.Code),
                Is.EqualTo(OnlyTheBannedSymbolError),
                _wallClock.Output);
            Assert.That(
                _wallClock.Errors.Select(error => error.Message),
                Has.All.Contains("'DateTime.Now'"),
                _wallClock.Output);
        });
    }

    [Test]
    public void ModForcingACollectionOrSleeping_FailsWhateverTierItNames()
    {
        // The wall-clock case above covers the list a simulation tier adds; this is the list every assembly
        // built on the engine is held to, and the only part of it that reaches a mod that only draws. The
        // project is tier P for exactly that reason: the ban has to arrive with the SDK package itself and
        // not with the tier.
        Assert.Multiple(() =>
        {
            Assert.That(_forcedCollection.ExitCode, Is.Not.Zero, _forcedCollection.Output);
            Assert.That(
                _forcedCollection.Errors.Select(error => error.Code),
                Is.EqualTo(TheBannedSymbolErrorTwice),
                _forcedCollection.Output);
            Assert.That(
                _forcedCollection.Errors.Select(error => error.Message),
                Has.One.Contains("GC.Collect").And.One.Contains("Thread.Sleep"),
                _forcedCollection.Output);
        });
    }

    [Test]
    public void ModBreakingTheDeterminismRules_FailsWithTheRuleIdsTheEngineIsHeldTo()
    {
        // One build per rule would cost a restore each; the four rules are independent of one another, so
        // one project breaking all four proves each of them travelled.
        Assert.Multiple(() =>
        {
            Assert.That(_drift.ExitCode, Is.Not.Zero, _drift.Output);
            Assert.That(
                _drift.Errors.Select(error => error.Code).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal),
                Is.EqualTo(TheDeterminismRules),
                _drift.Output);
        });
    }

    [Test]
    public void FloatingPointInATierAMod_BuildsWithNoError()
    {
        // The same file as the tier L mod holds, in a project that asks for tier A: the one rule scoped to
        // tier L is off, and a mod that simulates in floating point is a mod the engine allows.
        Assert.Multiple(() =>
        {
            Assert.That(_tierA.Errors, Is.Empty, _tierA.Output);
            Assert.That(_tierA.ExitCode, Is.Zero, _tierA.Output);
        });
    }

    [Test]
    public void ModInTheModdersOwnStyle_BuildsWithNoError()
    {
        // Naming the engine would refuse, no documentation comment on anything public, and a field the
        // compiler warns is never used: how a mod is written is the modder's business, and only the rules
        // about reaching the same result on every machine are errors (work/m6-mod-sdk/goal.md, *Done when*).
        Assert.Multiple(() =>
        {
            Assert.That(_ownStyle.Errors, Is.Empty, _ownStyle.Output);
            Assert.That(_ownStyle.ExitCode, Is.Zero, _ownStyle.Output);

            // The modder is still told: the build is clean because the compiler's own warning stays a
            // warning, not because anything in the SDK stopped it from looking.
            Assert.That(_ownStyle.Output, Does.Contain("warning CS0169"), _ownStyle.Output);
        });
    }

    [Test]
    public void ModsOutput_HoldsItsOwnAssemblyAndItsPrivateLibrary_AndNoEngineAssembly()
    {
        // A mod is loaded into a game that already has the engine. A copy of Mercator.Core beside the mod
        // is a second Mercator.Core the loader can bind to, and a type from it is not the type the running
        // engine knows: the mod's own store would not be the engine's store. The modder's own library is
        // copied, so this is a build that copies what belongs to the mod and nothing of the engine's.
        Assert.That(
            AssembliesBuiltBeside(ModProject),
            Is.EqualTo(TheModAndItsPrivateLibrary),
            _mod.Output);
    }

    [Test]
    public void ModsDependencyFile_NamesNoEngineAssemblyToLoad()
    {
        // The output folder being clean is not enough: the dependency file is what a loader reads to find
        // the files a mod needs, and an engine assembly named there is one it would go looking for - and
        // find, if the game's folder holds a different version of it.
        var named = EngineAssembliesNamedToLoadBy(ModProject);

        Assert.That(
            named,
            Is.Empty,
            $"The mod's dependency file names {string.Join(", ", named)} as a file to load.\n{_mod.Output}");
    }

    [TestCase(ModProject, SimTier.L)]
    [TestCase(TierAProject, SimTier.A)]
    [TestCase(PresentationProject, null)]
    [TestCase(PresentationNoGeneratedInfoProject, null)]
    public void ModsAssembly_CarriesTheTierItsProjectNames(string project, SimTier? tier)
    {
        // Read off the built file, which is what the engine reads at run time to see what a world a mod
        // registers systems into is fit for (World.GetSystemTier). A presentation mod carries no stamp: it
        // takes no part in a simulation, so there is no tier to hold it to (design section 5).
        Assert.That(TierStamp.Of(AssemblyBuiltFrom(project)), Is.EqualTo(tier));
    }

    [Test]
    public void ModOfThePresentationTier_BuildsWithNoError()
    {
        // The same floating-point state the tier L mod is refused for: a mod that only draws is held to the
        // bans every assembly is held to and to none of the determinism rules.
        Assert.Multiple(() =>
        {
            Assert.That(_presentation.Errors, Is.Empty, _presentation.Output);
            Assert.That(_presentation.ExitCode, Is.Zero, _presentation.Output);
        });
    }

    /// <summary>
    /// And that the one package brings the presentation half with it: the mod above implements the engine's
    /// own interface for the screens a pack carries, which is in Mercator.Mods and names types of
    /// Mercator.UI and Mercator.Sim. A kit that shipped the simulation half alone would fail to compile
    /// it, so a mod could add a system but never a screen of its own (goal.md, "C# mod").
    /// </summary>
    [Test]
    public void ModOfThePresentationTier_CompilesAgainstTheInterfaceForAPacksScreens()
    {
        Assert.That(
            EngineAssembliesReferencedBy(PresentationProject),
            Is.SupersetOf(TheInterfaceLibraryAndTheLoader),
            _presentation.Output);
    }

    /// <summary>
    /// And that the one package brings the engine's public render API with it: the mod above draws a lit
    /// surface whose colours, heights and glows come out of a record per cell, through the very calls the
    /// engine's own code draws one with (work/lit-planets/goal.md, *Moddability*). A kit that shipped the
    /// camera, the light or the records only to the engine would fail to compile it.
    /// </summary>
    [Test]
    public void ModOfThePresentationTier_CompilesAgainstTheLitSceneApi()
    {
        Assert.That(
            EngineAssembliesReferencedBy(PresentationProject),
            Does.Contain("Mercator.Render"),
            _presentation.Output);
    }

    /// <summary>
    /// And that shipping both halves in one package leaves a mod the sim ticks reaching neither: the kit
    /// hands every mod the same reference list, so what keeps a simulation assembly out of presentation is
    /// what its own code names. The architecture rule reads project references
    /// (<see cref="PresentationArchitectureTests"/>) and a mod has none, so a tier L mod is held to it here,
    /// on the metadata of the file its build produced.
    /// </summary>
    [Test]
    public void ModTheSimTicks_NamesNoPresentationAssemblyOfTheEngine()
    {
        Assert.That(
            EngineAssembliesReferencedBy(ModProject),
            Has.None.AnyOf(ThePresentationAssembliesOfTheEngine),
            _mod.Output);
    }

    [Test]
    public void ModNamingNoTier_FailsWithTheMessageNamingThePropertyAndItsValues()
    {
        // Silence would otherwise build a mod the sim ticks with none of the determinism rules on it and no
        // stamp for the engine to read, which is a mod that desyncs a session rather than failing to build.
        Assert.Multiple(() =>
        {
            Assert.That(_noTier.ExitCode, Is.Not.Zero, _noTier.Output);
            Assert.That(_noTier.Errors.Select(error => error.Code), Is.EqualTo(OnlyTheMissingTierError), _noTier.Output);
            Assert.That(_noTier.Errors.Select(error => error.Message).Single(), NamesThePropertyAndItsValues, _noTier.Output);
        });
    }

    [Test]
    public void ModNamingATierTheEngineDoesNotKnow_FailsWithTheSameMessage()
    {
        // The tier is 'l', which is no member of SimTier. MSBuild compares strings case-insensitively, so
        // this is the value that would otherwise pass for tier L and reach the compiler as a stamp of an
        // enum member that does not exist - an error about generated code, naming neither the property the
        // modder wrote nor the values it takes.
        Assert.Multiple(() =>
        {
            Assert.That(_oddTier.ExitCode, Is.Not.Zero, _oddTier.Output);
            Assert.That(_oddTier.Errors.Select(error => error.Code), Is.EqualTo(OnlyTheMissingTierError), _oddTier.Output);
            Assert.That(_oddTier.Errors.Select(error => error.Message).Single(), NamesThePropertyAndItsValues, _oddTier.Output);
        });
    }

    [Test]
    public void SimulationModWritingItsOwnAssemblyInfo_FailsWithTheMessageNamingBothProperties()
    {
        // The stamp rides on the generated assembly info, and turning that off takes it away without
        // touching the tier the project still names: the build would carry no stamp for the engine to read
        // at load and every determinism rule would judge the mod as if it were presentation code. That is a
        // mod that desyncs a session, so the combination is refused rather than worked around.
        Assert.Multiple(() =>
        {
            Assert.That(_noGeneratedInfo.ExitCode, Is.Not.Zero, _noGeneratedInfo.Output);
            Assert.That(
                _noGeneratedInfo.Errors.Select(error => error.Code),
                Is.EqualTo(OnlyTheUnwritableStampError),
                _noGeneratedInfo.Output);
            Assert.That(
                _noGeneratedInfo.Errors.Select(error => error.Message).Single(),
                NamesBothProperties,
                _noGeneratedInfo.Output);
        });
    }

    [Test]
    public void PresentationModWritingItsOwnAssemblyInfo_BuildsWithNoError()
    {
        // A mod that only draws carries no stamp whatever its build writes, so there is nothing for the
        // generated assembly info to lose and no reason to stand in the modder's way.
        Assert.Multiple(() =>
        {
            Assert.That(_presentationNoGeneratedInfo.Errors, Is.Empty, _presentationNoGeneratedInfo.Output);
            Assert.That(_presentationNoGeneratedInfo.ExitCode, Is.Zero, _presentationNoGeneratedInfo.Output);
        });
    }

    [Test]
    public void ModsPackFolder_HoldsTheManifestUnchanged_TheContentFile_AndTheAssemblies()
    {
        // The pack is what a player installs: the manifest the modder wrote, their content files at the
        // paths they wrote them at, and the code beside them. The manifest is compared byte for byte,
        // because the fields in it belong to the mod loader and nothing here may write or rewrite one
        // (work/m6-mod-sdk/questions.md, A1).
        Assert.Multiple(() =>
        {
            Assert.That(
                FilesInThePackLaidOutBy(ModProject),
                Is.EqualTo(TheManifestTheContentAndTheAssemblies),
                _mod.Output);
            Assert.That(
                File.ReadAllBytes(Path.Combine(PackLaidOutBy(ModProject), "pack.json")),
                Is.EqualTo(File.ReadAllBytes(_folder.PathOf("harvest/pack/pack.json"))));
        });
    }

    [Test]
    public async Task PackTheBuildLaidOut_IsAcceptedByTheContentCheck()
    {
        // The whole point of the layout: what the build produced loads as a pack, with its defs checked and
        // its fingerprint taken, in the same program a game runs (work/m6-mod-sdk/goal.md, *Done when*).
        var validate = await Command.RunAsync(
            Worktree.Root,
            BuildTimeout,
            "dotnet",
            [Econ, "content", "validate", PackLaidOutBy(ModProject), "--json"]);

        Assert.Multiple(() =>
        {
            Assert.That(validate.ExitCode, Is.Zero, validate.Output);
            Assert.That(validate.StandardOutput, Does.Contain("\"ok\":true"), validate.Output);
            Assert.That(validate.StandardOutput, Does.Contain("\"defsChecked\":true"), validate.Output);
            Assert.That(validate.StandardOutput, Does.Contain("\"id\":\"harvest\""), validate.Output);
        });
    }

    [Test]
    public async Task PackFolder_AfterAContentFileIsRenamed_HoldsNoCopyUnderTheOldName()
    {
        // A pack is read as the files it holds, so a copy of a renamed file left behind is a def or a text
        // the modder deleted still loading, and in a pack that overrides by ID it can beat the file that
        // replaced it. Its own project, because the second build has to follow the first over the same
        // output folder and no other case may depend on which build ran when.
        _folder.Write(RenamedContentProject, ModProjectFile("L"));
        _folder.Write("renamed/Tally.cs", TallySource);
        _folder.Write("renamed/pack/pack.json", ManifestOf("renamed", "Renamed.dll"));
        _folder.Write("renamed/pack/data/early.json", ContentFile);
        var first = await DotnetBuild.RunAsync(_folder.PathOf(RenamedContentProject), BuildTimeout);
        Assert.That(first.ExitCode, Is.Zero, first.Output);

        File.Delete(_folder.PathOf("renamed/pack/data/early.json"));
        _folder.Write("renamed/pack/data/late.json", ContentFile);
        var again = await DotnetBuild.RunAsync(_folder.PathOf(RenamedContentProject), BuildTimeout);

        Assert.Multiple(() =>
        {
            Assert.That(again.ExitCode, Is.Zero, again.Output);
            Assert.That(
                FilesInThePackLaidOutBy(RenamedContentProject),
                Is.EqualTo(new[] { Path.Combine("code", "Renamed.dll"), Path.Combine("data", "late.json"), "pack.json" }),
                again.Output);
        });
    }

    [Test]
    public void ModWithAPackFolderAndNoManifest_FailsWithTheMessageNamingTheFileToWrite()
    {
        // A folder with no manifest is no pack: nothing in it says which pack it is, so a game refuses it at
        // load. The modder is told at the build instead, where the folder they forgot the file in is.
        Assert.Multiple(() =>
        {
            Assert.That(_packWithNoManifest.ExitCode, Is.Not.Zero, _packWithNoManifest.Output);
            Assert.That(
                _packWithNoManifest.Errors.Select(error => error.Code),
                Is.EqualTo(OnlyTheMissingManifestError),
                _packWithNoManifest.Output);
            Assert.That(
                _packWithNoManifest.Errors.Select(error => error.Message).Single(),
                Does.Contain("pack.json"),
                _packWithNoManifest.Output);
        });
    }

    /// <summary>The pack folder a project of this folder laid out beside its build output.</summary>
    private string PackLaidOutBy(string project) =>
        Path.Combine(Path.GetDirectoryName(AssemblyBuiltFrom(project))!, "pack");

    /// <summary>What that pack folder holds, as paths within it, in path order.</summary>
    private IReadOnlyList<string> FilesInThePackLaidOutBy(string project)
    {
        var pack = PackLaidOutBy(project);
        return [.. Directory
            .EnumerateFiles(pack, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(pack, file))
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// What the mod's build wrote: the assembly a project of this folder produces, under the configuration
    /// a plain <c>dotnet build</c> uses.
    /// </summary>
    // The engine assemblies a built mod's own metadata names, which the compiler writes only for the ones its
    // code really uses. Read rather than loaded, for the reason TierStamp says.
    private string[] EngineAssembliesReferencedBy(string project)
    {
        using var assembly = new PEReader(File.OpenRead(AssemblyBuiltFrom(project)));
        var metadata = assembly.GetMetadataReader();
        return metadata.AssemblyReferences
            .Select(reference => metadata.GetString(metadata.GetAssemblyReference(reference).Name))
            .Where(name => name.StartsWith("Mercator.", StringComparison.Ordinal))
            .ToArray();
    }

    private string AssemblyBuiltFrom(string project) =>
        Path.Combine(
            Path.GetDirectoryName(_folder.PathOf(project))!,
            "bin", "Debug", "net10.0",
            Path.GetFileNameWithoutExtension(project) + ".dll");

    /// <summary>The assemblies a project of this folder leaves in its output, in path order.</summary>
    private IReadOnlyList<string> AssembliesBuiltBeside(string project) =>
        [.. Directory
            .EnumerateFiles(Path.GetDirectoryName(AssemblyBuiltFrom(project))!, "*.dll")
            .Select(file => Path.GetFileName(file))
            .Order(StringComparer.Ordinal)];

    /// <summary>
    /// The engine assemblies a project's dependency file names as files to load: every runtime and native
    /// asset of every library it lists, read as the file name a loader would resolve.
    /// </summary>
    private IReadOnlyList<string> EngineAssembliesNamedToLoadBy(string project)
    {
        using var deps = JsonDocument.Parse(
            File.ReadAllText(Path.ChangeExtension(AssemblyBuiltFrom(project), ".deps.json")));

        return [.. deps
            .RootElement.GetProperty("targets")
            .EnumerateObject()
            .SelectMany(target => target.Value.EnumerateObject())
            .SelectMany(library => library.Value.EnumerateObject())
            .Where(assets => assets.Name is "runtime" or "native" or "runtimeTargets")
            .SelectMany(assets => assets.Value.EnumerateObject())
            .Select(asset => Path.GetFileName(asset.Name.Replace('/', Path.DirectorySeparatorChar)))
            .Where(file => _engineAssemblies.Contains(file, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// A mod's whole project file: the tier it simulates in and the one package it installs. Nothing about
    /// the engine's own build is repeated here.
    /// </summary>
    private static string ModProjectFile(
        string? tier, string? privateLibrary = null, bool writesItsOwnAssemblyInfo = false) =>
        $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>{TierLine(tier)}{GeneratedAssemblyInfoLine(writesItsOwnAssemblyInfo)}
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Mercator.ModSdk" Version="{ShippedPackageSettings.Version}" />{PrivateLibraryLine(privateLibrary)}
          </ItemGroup>
        </Project>
        """;

    // The tier line of a mod's project file, left out altogether for a mod that writes none.
    private static string TierLine(string? tier) =>
        tier is null ? "" : $"{Environment.NewLine}    <MercatorSimTier>{tier}</MercatorSimTier>";

    // How a modder who hand-writes their assembly attributes turns the generated file off, which is the
    // file the tier stamp would have been written into.
    private static string GeneratedAssemblyInfoLine(bool writesItsOwnAssemblyInfo) =>
        writesItsOwnAssemblyInfo
            ? $"{Environment.NewLine}    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>"
            : "";

    // A library of the modder's own, split out of the mod the way a mod of any size is split.
    private static string PrivateLibraryLine(string? privateLibrary) =>
        privateLibrary is null
            ? ""
            : $"{Environment.NewLine}    <ProjectReference Include=\"{privateLibrary}\" />";

    /// <summary>
    /// A module of a mod's own pack with a store and a system, written against the public API and nothing
    /// else. The usings are spelled out: a project outside the repository has no implicit ones.
    /// </summary>
    private static string HarvestModuleSource =>
        """
        using System;
        using System.Collections.Generic;
        using Mercator.Core;
        using Mercator.Sim;
        using Tally;

        namespace Harvest;

        public sealed class HarvestModule : IModule
        {
            public NamespacedId Id { get; } = new("harvest:harvest");

            public ModuleVersion Version => new(1, 0, 0);

            public IReadOnlyList<NamespacedId> DependsOn => [];

            public static NamespacedId HarvestedId => new("harvest:harvested");

            public void Register(ModuleBuilder builder)
            {
                ArgumentNullException.ThrowIfNull(builder);
                var harvested = builder.AddTableStore(HarvestedId, 1, typeof(long));
                builder.AddSystem(
                    new SystemDeclaration(new("harvest:gather"), SystemPhase.Update, new GatherSystem(harvested))
                    {
                        Writes = [HarvestedId],
                    });
            }
        }

        public sealed class GatherSystem(TableStore harvested) : ISystem
        {
            public void Run(in SystemContext context) =>
                harvested.Write<long>(0)[0] = Yield.AddedTo(harvested.Write<long>(0)[0]);
        }
        """;

    /// <summary>
    /// A library of the modder's own, in a second project of their folder: it is their code, so a mod's
    /// output carries it beside the mod, which is what tells a missing engine assembly apart from a build
    /// that copies nothing at all.
    /// </summary>
    private static string TallySource =>
        """
        namespace Tally;

        public static class Yield
        {
            public static long AddedTo(long harvested) => harvested + 1;
        }
        """;

    /// <summary>
    /// A mod breaking three of the determinism rules at once: it enumerates a <c>Dictionary</c> to produce
    /// state, keeps that state in a static field it reassigns, and waits on a task.
    /// </summary>
    private static string DriftSource =>
        """
        using System.Collections.Generic;
        using System.Threading.Tasks;

        namespace Harvest;

        public sealed class Drift
        {
            private static long _counted;

            public static long Count(Dictionary<string, long> holdings)
            {
                long total = 0;
                foreach (var holding in holdings)
                {
                    total += holding.Value;
                }

                _counted = total;
                return total;
            }

            public static async Task SettleAsync() => await Task.Yield();
        }
        """;

    /// <summary>
    /// State a mod holds in floating point: refused in tier L, where every machine must reach the same
    /// number, and allowed in tier A, which simulates in floating point by design.
    /// </summary>
    /// <summary>
    /// The screens a mod of the presentation tier brings, written against the engine's own interface for
    /// them: the view model its layout files bind to, where that view model's numbers come from, and the
    /// bindings its screen is built with. Only the compile matters here, so every member is the shortest
    /// thing that satisfies it.
    /// </summary>
    private static string PackScreensSource =>
        """
        using Mercator.Core;
        using Mercator.Mods;
        using Mercator.Sim;
        using Mercator.UI;

        namespace Screen;

        public sealed class TheModsScreens : IPackScreens
        {
            private readonly ScreenReadings _readings = new();

            public NamespacedId Id => new("screen:screens");

            public void Register(ViewModelTypes views) =>
                views.Register(this.Id, ViewModelType.Of<ScreenReadings>(new NamespacedId("screen:view")));

            public void Subscribe(World world)
            {
            }

            public void TakeTheNewest()
            {
            }

            public ScreenBindings Bindings(TextLibrary texts) =>
                ScreenBindings.Of(
                    ViewModelType.Of<ScreenReadings>(new NamespacedId("screen:view")),
                    new BoundValues<ScreenReadings>(_readings),
                    whole: _readings.Whole,
                    texts: texts);
        }

        [ViewModel]
        public sealed partial class ScreenReadings
        {
            [Bound]
            public partial long Harvested { get; set; }
        }
        """;

    /// <summary>
    /// A lit surface a mod of the presentation tier draws: a perspective camera, a sun and an ambient
    /// light, a mesh whose vertices carry a cell number, two sets of per-cell records to blend between, and
    /// a replacement of the records that sends no mesh again. Only the compile matters here, so the surface
    /// itself is the shortest mesh that takes cell numbers at all.
    /// </summary>
    private static string LitSceneSource =>
        """
        using System;
        using System.Numerics;
        using Mercator.Render;

        namespace Screen;

        public sealed class TheModsLitWorld : IDisposable
        {
            private static readonly Rgba White = new Rgba(255, 255, 255, 255);

            private readonly Mesh _surface;
            private readonly CellRecords _now;
            private readonly CellRecords _next;

            public TheModsLitWorld(IRenderer renderer)
            {
                _surface = renderer.CreateMesh(4, 6, maxCells: 2);
                _ = _surface.UpdateAsync(
                    new Vector3[4],
                    new Vector3[4],
                    new Vector2[4],
                    new uint[] { 0, 1, 2, 0, 2, 3 },
                    new uint[] { 0, 1, 1, 0 });
                _now = renderer.CreateCellRecords(new[] { new CellRecord(White, 0f, 0f), new CellRecord(White, 0f, 0f) });
                _next = renderer.CreateCellRecords(new[] { new CellRecord(White, 1f, 1f), new CellRecord(White, 1f, 1f) });
            }

            public bool IsReplacing => _now.IsReplacing;

            public void Draw(IRenderer renderer, float blend)
            {
                renderer.UseCamera(
                    RenderPass.Scene,
                    new PerspectiveCamera(new Vector3(0, 0, -4), Vector3.Zero, Vector3.UnitY, 1.5707964f, 0.2f, 100f));
                renderer.UseLight(
                    RenderPass.Scene, new SceneLight(new Vector3(0, 0, -1), White, new Rgba(64, 64, 64, 255)));
                renderer.DrawMesh(
                    _surface,
                    MeshMaterial.Lit(White, 1f),
                    Matrix4x4.Identity,
                    White,
                    sortKey: 0,
                    cells: _now,
                    blendedWith: _next,
                    blend: blend);
            }

            public void Replace(CellRecord[] records) => _now.Replace(records);

            public void Dispose()
            {
                _next.Dispose();
                _now.Dispose();
                _surface.Dispose();
            }
        }
        """;

    private static string FloatingPointSource =>
        """
        namespace Harvest;

        public sealed class Share
        {
            public float Of { get; set; }
        }
        """;

    /// <summary>
    /// A mod written the modder's own way: snake case where the engine wants Pascal, a private field with no
    /// underscore, no documentation comment on a public type or member, and a field nothing reads, which the
    /// C# compiler warns about (CS0169). Every one of these is a build error in the engine's own projects.
    /// </summary>
    private static string OwnStyleSource =>
        """
        namespace own_style;

        public sealed class harvest_tally
        {
            private long running_total;
            private readonly long spare;

            public long add(long amount)
            {
                running_total += amount;
                return running_total;
            }
        }
        """;

    /// <summary>
    /// A pack's manifest, written by the modder and copied into the pack as it stands: the fields are the
    /// mod loader's (work/m6-mod-sdk/questions.md, A1), and this says only what makes a folder a pack: who it is,
    /// and the assembly its code starts from, at the place under code/ the build lays it (docs/formats/pack-code.md).
    /// </summary>
    private static string ManifestOf(string pack, string assembly) =>
        $$"""
        {
          "id": "{{pack}}",
          "version": "1.0.0",
          "gameVersions": "(,)",
          "carriesCode": true,
          "assemblies": [{ "path": "code/{{assembly}}", "runs": "simulation" }]
        }
        """;

    /// <summary>A content file of the modder's own, at a path of their choosing within the pack.</summary>
    private static string ContentFile =>
        """
        {
          "harvestedBy": "harvest"
        }
        """;

    /// <summary>
    /// A mod forcing a garbage collection and sleeping on the thread, which nothing built on this engine may
    /// do: a collection is a frame's worth of hitch and a sleep is a wait on the clock instead of on the
    /// thing being waited for.
    /// </summary>
    private static string ForcedCollectionSource =>
        """
        using System;
        using System.Threading;

        namespace Harvest;

        public static class Collect
        {
            public static void Now()
            {
                GC.Collect();
                Thread.Sleep(5);
            }
        }
        """;

    /// <summary>A mod reaching for the wall clock, which a tier the sim ticks in may not read.</summary>
    private static string WallClockSource =>
        """
        using System;

        namespace Harvest;

        public static class WallClock
        {
            public static DateTime Read() => DateTime.Now;
        }
        """;
}
