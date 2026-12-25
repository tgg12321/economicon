// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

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
    /// <summary>The system the Windows build is packed for, the one this machine can also run.</summary>
    private const string Windows = "win-x64";

    /// <summary>What the step writes beside the packed program for an agent to read.</summary>
    private const string Report = "release.json";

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

    // A publish of the whole game takes about 25 s warm; five minutes means something is stuck.
    private static readonly TimeSpan PackTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(5));

    // Nothing is built, so this is MSBuild's own start-up and a few file checks.
    private static readonly TimeSpan CheckTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(1));

    private static string PackTargets =>
        Path.Combine(Worktree.Root, "quality", "Economicon.Pack.targets");

    private static string TheGameProject =>
        Path.Combine(Worktree.Root, "samples", "IdleGame.Run", "IdleGame.Run.csproj");

    [Category("Slow")]
    public class APackedWindowsBuild
    {
        private ScratchFolder _folder = null!;
        private string[] _files = null!;

        [OneTimeSetUp]
        public async Task PackTheGameAsync()
        {
            _folder = ScratchFolder.Create();
            var packed = await PackAsync(_folder.Root, Windows, PackTimeout);

            Assert.That(packed.ExitCode, Is.Zero, packed.Output);
            _files = FilesUnder(_folder.Root);
        }

        [OneTimeTearDown]
        public void RemoveThePack() => _folder.Dispose();

        [Test]
        public void ThePackedFolder_HoldsTheProgram() =>
            Assert.That(_files, Does.Contain("IdleGame.Run.exe"));

        [Test]
        public void ThePackedFolder_HoldsTheDotnetRuntime() => Assert.That(_files, Does.Contain(Runtime));

        [Test]
        public void ThePackedFolder_HoldsTheEnginesNativeLibrary() =>
            Assert.That(_files, Does.Contain(NativeLibrary));

        [Test]
        public void ThePackedFolder_HoldsTheGamesContentPacks() =>
            Assert.That(
                _files.Count(file => file.EndsWith("/pack.json", StringComparison.Ordinal)),
                Is.EqualTo(4),
                string.Join(", ", _files.Where(file => file.Contains("pack", StringComparison.Ordinal))));

        /// <summary>
        /// A build for one system resolves that system's native assets alone, so the phone and tablet builds
        /// the packages carry never reach the folder (quality/Economicon.props,
        /// EconomiconDesktopOnlyNativeAssets, for the build that names no system).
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
    }

    /// <summary>
    /// The step names every piece the folder is missing in one message, so a build that packed nothing or
    /// half of itself says so rather than failing later on a player's machine.
    /// </summary>
    [Test]
    public async Task CheckingAnEmptyFolder_NamesTheProgramTheRuntimeTheNativeLibraryAndThePacks()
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
        });
    }

    /// <summary>A folder holding everything the step asks for passes its check.</summary>
    [Test]
    public async Task CheckingAFolderHoldingEveryPiece_Passes()
    {
        using var folder = ScratchFolder.Create();
        folder.Write("Game.exe", "");
        folder.Write(Runtime, "");
        folder.Write(NativeLibrary, "");
        folder.Write("content/game/pack.json", "{}");

        var check = await CheckAsync(folder.Root, Windows, "Game.exe", CheckTimeout);

        Assert.That(check.ExitCode, Is.Zero, check.Output);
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
            ["msbuild", PackTargets, "--nologo", "-verbosity:quiet", $"-p:EconomiconPackFolder={folder.Root}",
             $"-p:EconomiconPackSystem={Windows}"]);

        Assert.That(packed.ExitCode, Is.Not.Zero, packed.Output);
        Assert.That(packed.Output, Does.Contain("EconomiconPackProject"));
    }

    // The packed folder's files, relative to it and with forward slashes, as the assertions above name them.
    private static string[] FilesUnder(string folder) =>
        [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'))];

    private static Task<CommandResult> PackAsync(
        string folder, string system, TimeSpan timeout, string? project = null) =>
        Command.RunAsync(
            Worktree.Root,
            timeout,
            "dotnet",
            ["msbuild", PackTargets, "--nologo", "-verbosity:quiet",
             $"-p:EconomiconPackProject={project ?? TheGameProject}", $"-p:EconomiconPackSystem={system}",
             $"-p:EconomiconPackFolder={folder}"]);

    private static Task<CommandResult> CheckAsync(
        string folder, string system, string program, TimeSpan timeout) =>
        Command.RunAsync(
            Worktree.Root,
            timeout,
            "dotnet",
            ["msbuild", PackTargets, "--nologo", "-verbosity:quiet", "-target:EconomiconPackCheck",
             $"-p:EconomiconPackFolder={folder}", $"-p:EconomiconPackSystem={system}",
             $"-p:EconomiconPackProgram={program}"]);
}
