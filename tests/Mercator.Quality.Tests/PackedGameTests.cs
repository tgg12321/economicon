// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Mercator.Quality.Tests;

/// <summary>
/// The packing step, which turns a game project into a folder a player can unpack anywhere and run: the
/// program, the .NET runtime it needs, the engine's native library and the game's content packs, with a
/// report beside them an agent can read. The step is MSBuild targets under <c>quality/</c> so a game repo
/// that imports the engine's shared settings can call it too (work/m7-release-build/questions.md, A1).
/// </summary>
/// <remarks>
/// A whole self-contained publish of the idle game takes about 25 s here, so the tests that pack it are
/// slow and share one pack between them. What the step refuses - a system the engine does not run on, a
/// folder a piece is missing from - is checked without publishing anything, which is fast.
/// </remarks>
public class PackedGameTests
{
    /// <summary>
    /// The system the Windows build is packed for. Every machine can pack it, whatever it runs, and nothing
    /// here starts it: what this build is read for is the files it holds and the names inside them. The build
    /// a test starts is packed for the machine the test is on (<see cref="ThisMachine.PackedSystem"/>).
    /// </summary>
    private const string Windows = "win-x64";

    /// <summary>What the step writes beside the packed program for an agent to read.</summary>
    private const string Report = "release.json";

    /// <summary>What the step writes among the symbols, saying which build they belong to.</summary>
    private const string SymbolsReport = "symbols.json";

    /// <summary>What the step writes for the player to read before starting anything.</summary>
    private const string Readme = "README.txt";

    /// <summary>The file every self-contained .NET build carries, and no framework-dependent one does.</summary>
    private const string Runtime = "System.Private.CoreLib.dll";

    /// <summary>The engine's own native library, under the name the Windows build of it carries.</summary>
    private const string NativeLibrary = "SDL3.dll";

    /// <summary>A program that is not a game: it publishes, and a player can do nothing with it.</summary>
    private const string AProgram = """
        // SPDX-License-Identifier: AGPL-3.0-only

        namespace NotAGame;

        /// <summary>A program, so the publish leaves something a player could in principle start.</summary>
        public static class Fixture
        {
            public static int Main() => 0;
        }

        """;

    /// <summary>
    /// The packs the idle game opens beside the program, in the load order it opens them in
    /// (samples/IdleGame.Run/IdleGameRun.cs, OpenThePacks), under the content folder the program looks in
    /// (IdleGameRun.BesideTheProgram), named as the packed folder's own file list names them. A pack the
    /// game gains belongs here beside the five, and the build has to carry it before the game can open it.
    /// </summary>
    private static readonly string[] ThePacksTheGameOpens =
    [
        "samples/mercator.ui/pack.json",
        "samples/IdleGame/pack/pack.json",
        "samples/IdleGameLook/pack.json",
        "samples/IdleGameScreens/pack.json",
        "samples/IdleGameKeys/pack.json",
    ];

    // A publish of the whole game takes about 25 s warm; five minutes means something is stuck.
    private static readonly TimeSpan PackTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(5));

    // Nothing is built, so this is MSBuild's own start-up and a few file checks.
    private static readonly TimeSpan CheckTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(1));

    /// <summary>The engine's shared build settings, which a game repo imports and the step lives among.</summary>
    private static string TheSharedSettings => Path.Combine(Worktree.Root, "quality");

    private static string PackTargets => Path.Combine(TheSharedSettings, "Mercator.Pack.targets");

    private static string TheGameProject =>
        Path.Combine(Worktree.Root, "samples", "IdleGame.Run", "IdleGame.Run.csproj");

    // Packing publishes the engine into this worktree's own obj folder, and so does the second game's pack
    // below: run at the same time, the two compilers fight over the same files and one of them fails with
    // the file in use. The fixtures that publish stand out of the parallel shift for that reason. On Windows
    // both pack for win-x64, so they share the folder outright.
    [Category("Slow")]
    [NonParallelizable]
    public class APackedWindowsBuild
    {
        private ScratchFolder _folder = null!;
        private ScratchFolder _symbols = null!;
        private string[] _files = null!;

        [OneTimeSetUp]
        public async Task PackTheGameAsync()
        {
            _folder = ScratchFolder.Create();
            _symbols = ScratchFolder.Create();
            var packed = await PackAsync(_folder.Root, Windows, PackTimeout, symbols: _symbols.Root);

            Assert.That(packed.ExitCode, Is.Zero, packed.Output);
            _files = FilesUnder(_folder.Root);
        }

        [OneTimeTearDown]
        public void RemoveThePack()
        {
            _folder.Dispose();
            _symbols.Dispose();
        }

        [Test]
        public void ThePackedFolder_HoldsTheProgram() =>
            Assert.That(_files, Does.Contain("IdleGame.Run.exe"));

        [Test]
        public void ThePackedFolder_HoldsTheDotnetRuntime() => Assert.That(_files, Does.Contain(Runtime));

        [Test]
        public void ThePackedFolder_HoldsTheEnginesNativeLibrary() =>
            Assert.That(_files, Does.Contain(NativeLibrary));

        /// <summary>
        /// Every pack the game's load order opens beside the program is in the folder. Named rather than
        /// counted, so a folder missing one says which pack, and a pack the game gains later leaves the
        /// build it is not in the only thing that fails (samples/IdleGame.Run/IdleGameRun.cs, OpenThePacks).
        /// </summary>
        [Test]
        public void ThePackedFolder_HoldsEveryPackTheGameOpens()
        {
            var missing = PacksMissingFrom(_files);

            Assert.That(missing, Is.Empty, string.Join(", ", missing));
        }

        /// <summary>
        /// The same real build with one of those packs taken out of it: the check still fails, and says
        /// which pack is gone rather than that a count is one short.
        /// </summary>
        [Test]
        public void APackedFolderWithOneOfThosePacksDropped_NamesTheOneThatIsGone()
        {
            var dropped = ThePacksTheGameOpens[0];

            var missing = PacksMissingFrom(
                [.. _files.Where(file => !string.Equals(file, dropped, StringComparison.Ordinal))]);

            Assert.That(missing, Is.EqualTo(new[] { dropped }));
        }

        /// <summary>
        /// A build for one system resolves that system's native assets alone, so the phone and tablet builds
        /// the packages carry never reach the folder (quality/Mercator.props,
        /// MercatorDesktopOnlyNativeAssets, for the build that names no system).
        /// </summary>
        [Test]
        public void ThePackedFolder_CarriesNoNativeAssetForASystemTheEngineDoesNotRunOn() =>
            Assert.That(
                _files.Where(file => file.StartsWith("runtimes/", StringComparison.Ordinal)),
                Is.Empty);

        [Test]
        public void TheReport_SaysTheSystemTheVersionTheFileCountAndTheSize()
        {
            using var report = JsonDocument.Parse(File.ReadAllText(Path.Combine(_folder.Root, Report)));
            var root = report.RootElement;

            Assert.Multiple(() =>
            {
                Assert.That(root.GetProperty("system").GetString(), Is.EqualTo(Windows));
                Assert.That(root.GetProperty("version").GetString(), Is.Not.Empty);
                Assert.That(root.GetProperty("files").GetInt32(), Is.EqualTo(_files.Length - 1));
                Assert.That(root.GetProperty("bytes").GetInt64(), Is.GreaterThan(10 * 1024 * 1024));
            });
        }

        /// <summary>
        /// A download tells nobody where it was built: not the folder it came out of, not who was logged in
        /// there, not what the machine is called. Every file the publish wrote is read, because the paths the
        /// compiler stores sit inside the assemblies and not in any file a list of names would single out.
        /// </summary>
        [Test]
        public void ThePackedFolder_NamesNothingOfTheMachineItWasPackedOn()
        {
            var named = BuildMachineNames.NamedUnder(_folder.Root);

            Assert.That(named, Is.Empty, string.Join(Environment.NewLine, named));
        }

        /// <summary>
        /// The same build read as if the account that packed it were the one a hosted Linux or macOS runner
        /// is logged in as, which is what the Quality job and the nightly macOS check pack under. A scan
        /// that read the account name as a bare word found it twice in files the publish only copied.
        /// </summary>
        [Test]
        public void ThePackedFolder_NamesNothingOfAHostedRunnerAsTheAccountThatPackedIt()
        {
            var named = BuildMachineNames.NamedUnder(_folder.Root, "runner");

            Assert.That(named, Is.Empty, string.Join(Environment.NewLine, named));
        }

        /// <summary>
        /// What that scan reads: the assemblies this machine compiled and the program the step wrote, which
        /// are where a path of this machine could be, and not the copies of a package, which the publish
        /// takes byte for byte out of the package cache. A scan that read nothing at all would pass too.
        /// </summary>
        [Test]
        public void TheScan_ReadsWhatThisMachineCompiled_AndNotTheCopiesOfAPackage()
        {
            var read = BuildMachineNames.WhatThePublishWrote(_folder.Root)
                .Select(Path.GetFileName)
                .ToArray();

            Assert.Multiple(() =>
            {
                Assert.That(read, Does.Contain("Mercator.Core.dll"));
                Assert.That(read, Does.Contain("IdleGame.Run.exe"));
                Assert.That(read, Does.Not.Contain(Runtime));
                Assert.That(read, Does.Not.Contain(NativeLibrary));
            });
        }

        /// <summary>
        /// Debug symbols are a developer's file, not a player's: they are the one part of the build that
        /// carries the sources it was compiled from, and they are half the folder's file count.
        /// </summary>
        [Test]
        public void ThePackedFolder_HoldsNoDebugSymbols() =>
            Assert.That(
                _files.Where(file => file.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)),
                Is.Empty);

        /// <summary>
        /// The engine and the game are the build's own code, and the licence they are under travels with
        /// every copy a player keeps. Read against the repository's own file, so a build cannot ship an
        /// older copy of it.
        /// </summary>
        [Test]
        public void ThePackedFolder_HoldsTheLicenceOfTheGameAndTheEngine() =>
            Assert.That(
                File.ReadAllText(
                    Path.Combine(_folder.Root, ShippedLicences.Folder, ShippedLicences.OwnLicence)),
                Is.EqualTo(File.ReadAllText(Path.Combine(Worktree.Root, "LICENSE"))));

        /// <summary>
        /// Every library in the folder carries terms saying the licence must travel with the copy, so a
        /// build that ships one without its licence is a build nobody may legally hand on. Each file is
        /// traced back through the build's own dependency file to the package that brought it.
        /// </summary>
        [Test]
        public void EveryAssemblyAndNativeLibrary_HasItsLicenceTextInTheBuild()
        {
            var uncovered = ShippedLicences.UncoveredUnder(_folder.Root);

            Assert.That(uncovered, Is.Empty, string.Join(Environment.NewLine, uncovered));
        }

        /// <summary>
        /// The one file a player reads before starting anything: what to run, and why Windows will warn
        /// about a build nobody paid to sign.
        /// </summary>
        [Test]
        public void TheReadme_SaysHowToStartTheGameAndThatWindowsWarnsAboutAnUnsignedBuild()
        {
            var readme = File.ReadAllText(Path.Combine(_folder.Root, Readme));

            Assert.Multiple(() =>
            {
                Assert.That(readme, Does.Contain("IdleGame.Run.exe"));
                Assert.That(readme, Does.Contain("not signed"));
                Assert.That(readme, Does.Contain("SmartScreen"));
                Assert.That(readme, Does.Contain(ShippedLicences.Folder));
            });
        }

        /// <summary>
        /// The symbols of that same build, kept so a crash report from a player can still be read, in a
        /// folder of their own saying which build they belong to.
        /// </summary>
        [Test]
        public void TheSymbols_ArePackedOnTheirOwn_SayingWhichBuildTheyBelongTo()
        {
            var symbols = FilesUnder(_symbols.Root);
            using var build = JsonDocument.Parse(File.ReadAllText(Path.Combine(_folder.Root, Report)));
            using var theirs = JsonDocument.Parse(
                File.ReadAllText(Path.Combine(_symbols.Root, SymbolsReport)));

            Assert.Multiple(() =>
            {
                Assert.That(symbols, Does.Contain("IdleGame.Run.pdb"));
                Assert.That(symbols, Does.Contain("Mercator.Sim.pdb"));
                Assert.That(
                    theirs.RootElement.GetProperty("system").GetString(),
                    Is.EqualTo(build.RootElement.GetProperty("system").GetString()));
                Assert.That(
                    theirs.RootElement.GetProperty("version").GetString(),
                    Is.EqualTo(build.RootElement.GetProperty("version").GetString()));
            });
        }
    }

    /// <summary>
    /// The download as a player who installed both of the game's mods has it: the build packed for this
    /// machine, both sample mods laid into the <c>mods</c> folder beside the program by the script the
    /// release job uses, and the build then started there with no .NET SDK on the path - and the run has to
    /// report having loaded every pack the two mods bring (goal.md, <i>Mods work in it</i>). Nothing of the
    /// build itself changes when a mod arrives: the mods go beside the program, never into it.
    /// </summary>
    /// <remarks>
    /// Packed for the system this machine runs, because the build is started: a build for another system is
    /// a file the operating system refuses to execute. The game draws a window, so this needs a machine that
    /// can draw, as the driven runs of the game beside it do (<see cref="IdleControlTests"/>).
    /// </remarks>
    [Category("Slow")]
    [NonParallelizable]
    public class APackedBuildWithBothModsInstalled
    {
        /// <summary>
        /// The packs the two sample mods bring, each of which the run must report having loaded: read off
        /// disk, because a test may not name the mod that is files alone
        /// (<see cref="InstalledSampleMods"/>).
        /// </summary>
        private static string[] ThePacksBothModsBring => InstalledSampleMods.PacksOfBothMods;

        /// <summary>The mods folder beside the program, under the one name every game on this engine reads.</summary>
        private const string ModsFolder = "mods";

        /// <summary>The configuration the C# mod is built in, as the build fixtures beside this one build it.</summary>
        private const string ModConfiguration = "Debug";

        /// <summary>Starting the build and playing a tick of it on a machine that draws takes seconds.</summary>
        private static readonly TimeSpan StartTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(10));

        private ScratchFolder _build = null!;
        private ScratchFolder _symbols = null!;
        private ScratchFolder _run = null!;
        private ScratchFolder _work = null!;
        private CommandResult _started = null!;

        [OneTimeSetUp]
        public async Task PackTheGameInstallBothModsAndStartItAsync()
        {
            _build = ScratchFolder.Create();
            _symbols = ScratchFolder.Create();
            _run = ScratchFolder.Create();

            // Outside the repository: the C# mod is built there from the kit alone, and MSBuild and NuGet
            // walk every ancestor of a project for their settings files.
            _work = ScratchFolder.CreateOutsideTheRepository();

            var packed = await PackAsync(_build.Root, ThisMachine.PackedSystem, PackTimeout, symbols: _symbols.Root);
            Assert.That(packed.ExitCode, Is.Zero, packed.Output);

            var installed = await InstallBothModsAsync();
            Assert.That(installed.ExitCode, Is.Zero, installed.Output);

            _started = await StartTheBuildAsync();
        }

        [OneTimeTearDown]
        public void RemoveThePackAndTheModBuild()
        {
            _build.Dispose();
            _symbols.Dispose();
            _run.Dispose();
            _work.Dispose();
        }

        /// <summary>
        /// What the whole thing is for: the download started where a player would start it, with both mods
        /// installed beside the program, playing the game and reporting every pack the mods bring. The bug
        /// this catches is a packed build that reads no mods folder at all, which a player would see as two
        /// mods that do nothing, and one that reads it and then refuses to start.
        /// </summary>
        [Test]
        public void ThePackedBuild_StartedWithBothModsInstalledBesideIt_PlaysAndReportsEveryPackTheyBring()
        {
            using var report = JsonDocument.Parse(File.ReadAllText(TheRunsReport()));
            var packs = report.RootElement.GetProperty("packs")
                .EnumerateArray()
                .Select(pack => pack.GetString())
                .ToArray();

            Assert.Multiple(() =>
            {
                Assert.That(_started.ExitCode, Is.Zero, _started.Output);
                Assert.That(report.RootElement.GetProperty("played").GetBoolean(), Is.True, _started.Output);
                foreach (var pack in ThePacksBothModsBring)
                {
                    Assert.That(packs, Does.Contain(pack));
                }
            });
        }

        /// <summary>
        /// Nothing was left out: a mod the run could not load is named in the report, so a build that played
        /// the game having quietly dropped half of what the player installed cannot read as a pass.
        /// </summary>
        [Test]
        public void ThePackedBuild_WithBothModsInstalled_RefusesNoneOfThem()
        {
            using var report = JsonDocument.Parse(File.ReadAllText(TheRunsReport()));

            Assert.That(
                report.RootElement.GetProperty("refusedMods").EnumerateArray().Select(mod => mod.GetString()),
                Is.Empty);
        }

        /// <summary>
        /// The mods sit beside the program and nowhere else: a build is the same bytes whether a player has
        /// installed a mod or not, so the packing step's own check still passes over the folder and the
        /// report it wrote still counts what was packed.
        /// </summary>
        [Test]
        public void TheModsFolder_IsBesideTheProgram_AndNothingOfTheBuildItselfHoldsAMod()
        {
            var inTheBuild = FilesUnder(_build.Root)
                .Where(file => !file.StartsWith($"{ModsFolder}/", StringComparison.Ordinal))
                .ToArray();

            Assert.Multiple(() =>
            {
                Assert.That(
                    FilesUnder(Path.Combine(_build.Root, ModsFolder)),
                    Does.Contain("IdleGameCodeMod/pack/pack.json"));
                Assert.That(
                    inTheBuild.Where(file => file.Contains(
                        InstalledSampleMods.DataModFolder, StringComparison.Ordinal)),
                    Is.Empty,
                    "the download carries no mod of its own");
            });
        }

        private string TheRunsReport() =>
            _run.PathOf(Path.Combine("into", $"release-{ThisMachine.PackedSystem}-startup.json"));

        private async Task<CommandResult> InstallBothModsAsync()
        {
            var feed = await PackedFeed.OfThisCheckoutAsync();
            using var turn = await BuildTurns.ForABuild.TakeAsync();

            // The feed folders and nothing else, so the mod's one package comes off no network and out of no
            // cache of this machine's (ModRestoreSettings).
            return await Command.RunAsync(
                Worktree.Root,
                PackTimeout,
                "pwsh",
                ["-NoProfile", "-File", Path.Combine(Worktree.Root, ".github", "release-mods.ps1"),
                 "-Build", _build.Root, "-Work", _work.Root, "-Configuration", ModConfiguration,
                 // Commas, because a script run with -File reads a second path as a positional argument.
                 "-Feed", string.Join(',', feed.Folder, feed.DependencyFolder)]);
        }

        // Started through the release job's own script, with the packs the mods bring named: the script is
        // what refuses a run that started beside an SDK, and what reads the report back.
        private async Task<CommandResult> StartTheBuildAsync()
        {
            using var running = RunningCommand.Start(
                Worktree.Root,
                WithoutAnSdk.Shell,
                ["-NoProfile", "-File", Path.Combine(Worktree.Root, ".github", "release-start.ps1"),
                 "-Build", _build.Root,
                 "-Program", ThisMachine.ProgramNamed("IdleGame.Run"),
                 "-Into", _run.PathOf("into"),
                 "-Saves", _run.PathOf("saves"),
                 "-PlayerFolder", _run.PathOf("player"),
                 "-Mods", string.Join(',', ThePacksBothModsBring)],
                WithoutAnSdk.OnThePath());
            return await running.WaitAsync(StartTimeout);
        }
    }

    /// <summary>
    /// The step is the engine's and not the idle game's: a second game, smaller than the idle game and
    /// outside this solution altogether, packs through the same step and runs out of the folder it left.
    /// The game is written as a game repo is - its own settings importing the engine's shared ones, its own
    /// content pack, no solution the step reads - so this is also what says the shared settings this goal
    /// added leave a game repo's own build packable (goal.md, *Reusable*).
    /// </summary>
    /// <remarks>
    /// Packed for the system the test is running on, because the build is then started: a Windows program
    /// handed to a Linux or macOS runner is a file it refuses to execute, so a fixture that always packed
    /// for Windows would leave the start below proving nothing anywhere but Windows.
    /// </remarks>
    [Category("Slow")]
    [NonParallelizable]
    public class ASecondGameFromItsOwnRepo
    {
        /// <summary>The program a player of this game starts, under the name this system's builds carry.</summary>
        private static readonly string TheProgram = ThisMachine.ProgramNamed("Game");

        private ScratchFolder _game = null!;
        private ScratchFolder _folder = null!;
        private ScratchFolder _symbols = null!;

        [OneTimeSetUp]
        public async Task PackTheGameAsync()
        {
            _game = ScratchFolder.Create();
            _folder = ScratchFolder.Create();
            _symbols = ScratchFolder.Create();
            FixtureGame.WriteOneToPack(_game, Worktree.Root);
            using var turn = await BuildTurns.ForALongRun.TakeAsync();

            // From the game's own folder, naming its project as a line in that repo would: the step is
            // reached by the path of the engine beside it and nothing of this repository is the working
            // directory (docs/formats/release-build.md).
            using var running = RunningCommand.Start(
                _game.Root,
                "dotnet",
                ["msbuild", PackTargets, "--nologo", "-verbosity:quiet",
                 "-p:MercatorPackProject=Game.csproj",
                 $"-p:MercatorPackSystem={ThisMachine.PackedSystem}",
                 $"-p:MercatorPackFolder={_folder.Root}",
                 $"-p:MercatorPackSymbolsFolder={_symbols.Root}",
                 RulesBuiltInto(_game.PathOf("rules"))]);
            var packed = await running.WaitAsync(PackTimeout);

            Assert.That(packed.ExitCode, Is.Zero, packed.Output);
        }

        [OneTimeTearDown]
        public void RemoveThePack()
        {
            _folder.Dispose();
            _symbols.Dispose();
            _game.Dispose();
        }

        /// <summary>
        /// The folder holds this game's program and this game's content, and nothing the step carried over
        /// from the game it was first written for.
        /// </summary>
        [Test]
        public void ThePackedFolder_HoldsThisGamesProgramAndItsOwnContent()
        {
            var files = FilesUnder(_folder.Root);

            Assert.Multiple(() =>
            {
                Assert.That(files, Does.Contain(TheProgram));
                Assert.That(files, Does.Contain("pack/pack.json"));
                Assert.That(
                    File.ReadAllText(Path.Combine(_folder.Root, "pack", "pack.json")),
                    Does.Contain(FixtureGame.ItsPackId));
                Assert.That(
                    files.Where(file => file.Contains("Idle", StringComparison.OrdinalIgnoreCase)),
                    Is.Empty);
            });
        }

        /// <summary>
        /// What a download is for: the folder started where a player would start it, on a path with no .NET
        /// SDK on it and no DOTNET_ROOT, and the program found the engine and the pack beside itself. Beside
        /// an SDK, a build missing its runtime would start just as well and say nothing.
        /// </summary>
        [Test]
        public async Task ThePackedFolder_StartsAndRunsWhereNoSdkIsOnThePath()
        {
            using var running = RunningCommand.Start(
                _folder.Root,
                Path.Combine(_folder.Root, TheProgram),
                [],
                WithoutAnSdk.OnThePath());

            var run = await running.WaitAsync(FixtureGame.RunTimeout);

            Assert.That(run.ExitCode, Is.Zero, run.Output);
            Assert.That(run.StandardOutput, Does.Contain(FixtureGame.PackedGameLine));
        }
    }

    /// <summary>
    /// The settings a game repo imports are the engine's, and the packing step among them belongs to no one
    /// game: a name of the idle game anywhere in them is the step quietly only working for that game
    /// (goal.md, *Reusable*). The idle game's own parts are read from the repository, so one added later is
    /// covered without this test being changed.
    /// </summary>
    [Test]
    public void TheSharedSettings_NameNothingOfTheIdleGame()
    {
        var names = TheIdleGamesNames();
        var naming = TheSharedSettingsFiles()
            .Where(file => names.Any(
                name => File.ReadAllText(file).Contains(name, StringComparison.OrdinalIgnoreCase)))
            .Select(file => Path.GetRelativePath(Worktree.Root, file));

        Assert.That(names, Is.Not.Empty, "the idle game's own parts, which this test reads to know its names");
        Assert.That(naming, Is.Empty, string.Join(Environment.NewLine, naming));
    }

    /// <summary>
    /// Nothing a game repo's ordinary build does reaches the packing step: it is run by name and never
    /// imported, so a game repo that only wants the engine's quality settings pays nothing for it and cannot
    /// be broken by it (work/m7-release-build/progress.md, T8).
    /// </summary>
    [TestCase("Mercator.props")]
    [TestCase("Packages.props")]
    public void TheSettingsAGameRepoImports_DoNotImportThePackingStep(string settings)
    {
        var text = File.ReadAllText(Path.Combine(TheSharedSettings, settings));

        Assert.That(text, Does.Not.Contain("Mercator.Pack"));
    }

    // Which of the packs the game opens a packed folder's file list does not hold. A pack the game gains
    // that this list does not is no failure: what the build must hold is what the game opens.
    private static string[] PacksMissingFrom(string[] files) =>
        [.. ThePacksTheGameOpens.Where(pack => !files.Contains(pack, StringComparer.Ordinal))];

    /// <summary>The names of the idle game's own parts, as the folders they live in are named.</summary>
    private static string[] TheIdleGamesNames() =>
        [.. Directory.EnumerateDirectories(Path.Combine(Worktree.Root, "samples"), "Idle*")
            .Select(folder => Path.GetFileName(folder.AsSpan()).ToString())];

    // Everything under quality/ except the licence record, which is text the libraries wrote and nobody here
    // edits.
    private static IEnumerable<string> TheSharedSettingsFiles() =>
        Directory.EnumerateFiles(TheSharedSettings, "*", SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(TheSharedSettings, file)
                .StartsWith("licences", StringComparison.Ordinal));

    /// <summary>
    /// The step names every piece the folder is missing in one message, so a build that packed nothing or
    /// half of itself says so rather than failing later on a player's machine.
    /// </summary>
    [Test]
    public async Task CheckingAnEmptyFolder_NamesEveryPieceThePlayerWouldBeMissing()
    {
        using var folder = ScratchFolder.Create();

        var check = await CheckAsync(folder.Root, Windows, "Game.exe", CheckTimeout);

        Assert.That(check.ExitCode, Is.Not.Zero, check.Output);
        Assert.Multiple(() =>
        {
            Assert.That(check.Output, Does.Contain("Game.exe"));
            Assert.That(check.Output, Does.Contain(Runtime));
            Assert.That(check.Output, Does.Contain(NativeLibrary));
            Assert.That(check.Output, Does.Contain("pack.json"));
            Assert.That(check.Output, Does.Contain(ShippedLicences.Folder));
            Assert.That(check.Output, Does.Contain(Readme));
        });
    }

    /// <summary>A folder holding everything the step asks for passes its check.</summary>
    [Test]
    public async Task CheckingAFolderHoldingEveryPiece_Passes()
    {
        using var folder = ScratchFolder.Create();
        WriteEveryPiece(folder);

        var check = await CheckAsync(folder.Root, Windows, "Game.exe", CheckTimeout);

        Assert.That(check.ExitCode, Is.Zero, check.Output);
    }

    /// <summary>
    /// A folder is only a build a player may download once the symbols are out of it: they carry the paths
    /// and the sources it was compiled from, so the step refuses the folder rather than let an upload hand
    /// them out.
    /// </summary>
    [Test]
    public async Task CheckingAFolderWithDebugSymbolsStillInIt_IsRefusedByName()
    {
        using var folder = ScratchFolder.Create();
        WriteEveryPiece(folder);
        folder.Write("Game.pdb", "");

        var check = await CheckAsync(folder.Root, Windows, "Game.exe", CheckTimeout);

        Assert.That(check.ExitCode, Is.Not.Zero, check.Output);
        Assert.That(check.Output, Does.Contain("Game.pdb"));
    }

    /// <summary>
    /// A build may not ship a library whose licence nobody recorded: the step stops at the dependency,
    /// naming it, rather than leaving a player with a copy they are not licensed to keep.
    /// </summary>
    [Test]
    public async Task PackingADependencyWithNoLicenceOnRecord_IsRefusedByName()
    {
        using var folder = ScratchFolder.Create();
        using var record = ScratchFolder.Create();
        record.Write("NVorbis/LICENSE.txt", "MIT");

        var collected = await CollectLicencesAsync(
            folder.Root, Windows, ["NVorbis", "ppy.SDL3-CS"], record.Root, CheckTimeout);

        Assert.That(collected.ExitCode, Is.Not.Zero, collected.Output);
        Assert.Multiple(() =>
        {
            Assert.That(collected.Output, Does.Contain("ppy.SDL3-CS"));
            Assert.That(collected.Output, Does.Not.Contain("NVorbis"));
        });
    }

    /// <summary>
    /// The readme is written for the system the build is for: nobody signs these builds, and Windows and
    /// macOS both stop an unsigned one with a warning the player has to click past.
    /// </summary>
    [TestCase(Windows, "Game.exe", "SmartScreen")]
    [TestCase("osx-arm64", "Game", "Privacy & Security")]
    [TestCase("linux-x64", "Game", "./Game")]
    public async Task TheReadme_SaysHowToStartTheBuildAndWhatTheSystemWarns(
        string system, string program, string warning)
    {
        using var folder = ScratchFolder.Create();

        var written = await WriteReadmeAsync(folder.Root, system, program, CheckTimeout);

        Assert.That(written.ExitCode, Is.Zero, written.Output);
        var readme = File.ReadAllText(Path.Combine(folder.Root, Readme));
        Assert.Multiple(() =>
        {
            Assert.That(readme, Does.Contain(program));
            Assert.That(readme, Does.Contain(warning));
            Assert.That(readme, Does.Contain(ShippedLicences.Folder));
        });
    }

    /// <summary>
    /// A build the step would accept: the pieces its check names, so a test about one of them is not also
    /// a test about the rest.
    /// </summary>
    private static void WriteEveryPiece(ScratchFolder folder)
    {
        folder.Write("Game.exe", "");
        folder.Write(Runtime, "");
        folder.Write(NativeLibrary, "");
        folder.Write("content/game/pack.json", "{}");
        folder.Write($"{ShippedLicences.Folder}/{ShippedLicences.OwnLicence}", "The licence.");
        folder.Write(Readme, "How to start it.");
    }

    /// <summary>
    /// The engine runs on Windows, Linux and macOS and nothing else, so a system it has no native library
    /// for is refused by name instead of packing a folder that cannot start.
    /// </summary>
    [Test]
    public async Task PackingForASystemTheEngineDoesNotRunOn_IsRefusedByName()
    {
        using var folder = ScratchFolder.Create();

        var packed = await CheckAsync(folder.Root, "android-arm64", "Game", CheckTimeout);

        Assert.That(packed.ExitCode, Is.Not.Zero, packed.Output);
        Assert.That(packed.Output, Does.Contain("android-arm64"));
    }

    /// <summary>
    /// Packing is the check as well as the publish: a project that is not a game - no engine beneath it and
    /// no content of its own - publishes perfectly well and leaves a folder no player could play, so the step
    /// itself has to say what is missing.
    /// </summary>
    [Test]
    [Category("Slow")]
    public async Task PackingAProjectWithNoEngineAndNoContent_NamesWhatThePlayerWouldBeMissing()
    {
        using var project = ScratchFolder.Create();
        using var folder = ScratchFolder.Create();
        var file = FixtureProject.Write(
            project, simTier: null, AProgram, referencesCore: false, executable: true);

        var packed = await PackAsync(folder.Root, Windows, PackTimeout, file);

        Assert.That(packed.ExitCode, Is.Not.Zero, packed.Output);
        Assert.Multiple(() =>
        {
            Assert.That(packed.Output, Does.Contain(NativeLibrary));
            Assert.That(packed.Output, Does.Contain("pack.json"));
        });
    }

    /// <summary>A step given no game project says so, rather than publishing nothing and reporting success.</summary>
    [Test]
    public async Task PackingWithNoGameProject_IsRefused()
    {
        using var folder = ScratchFolder.Create();

        var packed = await Command.RunAsync(
            Worktree.Root,
            CheckTimeout,
            "dotnet",
            ["msbuild", PackTargets, "--nologo", "-verbosity:quiet", $"-p:MercatorPackFolder={folder.Root}",
             $"-p:MercatorPackSystem={Windows}"]);

        Assert.That(packed.ExitCode, Is.Not.Zero, packed.Output);
        Assert.That(packed.Output, Does.Contain("MercatorPackProject"));
    }

    // The packed folder's files, relative to it and with forward slashes, as the assertions above name them.
    private static string[] FilesUnder(string folder) =>
        [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'))];

    // Packing builds the rules' assembly with settings of its own, so with other bytes. Left in the checkout's
    // one place for it, that replaces the file the fixture builds beside this one are naming, and a compiler
    // server that has read the first refuses the second and shuts down under all of them.
    private static string RulesBuiltInto(string folder) => $"-p:MercatorAnalyzersDir={folder}/";

    private static async Task<CommandResult> PackAsync(
        string folder, string system, TimeSpan timeout, string? project = null, string? symbols = null)
    {
        string[] whereTheSymbolsGo = symbols is null ? [] : [$"-p:MercatorPackSymbolsFolder={symbols}"];
        using var rules = ScratchFolder.Create();
        using var turn = await BuildTurns.ForALongRun.TakeAsync();
        return await Command.RunAsync(
            Worktree.Root,
            timeout,
            "dotnet",
            ["msbuild", PackTargets, "--nologo", "-verbosity:quiet",
             $"-p:MercatorPackProject={project ?? TheGameProject}", $"-p:MercatorPackSystem={system}",
             $"-p:MercatorPackFolder={folder}", RulesBuiltInto(rules.Root), .. whereTheSymbolsGo]);
    }

    private static Task<CommandResult> CheckAsync(
        string folder, string system, string program, TimeSpan timeout) =>
        Command.RunAsync(
            Worktree.Root,
            timeout,
            "dotnet",
            ["msbuild", PackTargets, "--nologo", "-verbosity:quiet", "-target:MercatorPackCheck",
             $"-p:MercatorPackFolder={folder}", $"-p:MercatorPackSystem={system}",
             $"-p:MercatorPackProgram={program}"]);

    private static Task<CommandResult> CollectLicencesAsync(
        string folder, string system, string[] dependencies, string record, TimeSpan timeout) =>
        Command.RunAsync(
            Worktree.Root,
            timeout,
            "dotnet",
            ["msbuild", PackTargets, "--nologo", "-verbosity:quiet", "-target:MercatorPackLicences",
             $"-p:MercatorPackFolder={folder}", $"-p:MercatorPackSystem={system}",
             // MSBuild reads a semicolon on its command line as the end of one property, so the list of
             // dependencies travels as the escape for one.
             $"-p:MercatorPackDependencies={string.Join("%3B", dependencies)}",
             $"-p:MercatorPackLicencesFolder={record}"]);

    private static Task<CommandResult> WriteReadmeAsync(
        string folder, string system, string program, TimeSpan timeout) =>
        Command.RunAsync(
            Worktree.Root,
            timeout,
            "dotnet",
            ["msbuild", PackTargets, "--nologo", "-verbosity:quiet", "-target:MercatorPackReadme",
             $"-p:MercatorPackFolder={folder}", $"-p:MercatorPackSystem={system}",
             $"-p:MercatorPackProgram={program}"]);
}
