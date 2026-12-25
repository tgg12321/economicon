// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The idle game's C# mod built the way its readme tells a modder to build it: the committed folder copied
/// outside the checkout, one package restored from the feed the engine's own packages make, and nothing else.
/// What comes out has to be a pack a player can install - the manifest, the mod's own content files and its
/// assembly under code/ - and the game's own tools have to accept it beside the game's pack
/// (work/m7-idle-mods/goal.md, "C# mod"). What a world of that pack does is in the file beside this one.
/// </summary>
/// <remarks>
/// Not parallelizable: the allocation case beside this one counts the bytes a tick allocates, which NUnit
/// gives exactly only to a fixture it does not run beside others (<see cref="Economicon.Testing.Allocation"/>).
/// </remarks>
[Category("Slow")]
[NonParallelizable]
public partial class IdleGameCodeModBuildTests
{
    /// <summary>The mod's folder name, which it keeps in the modder's folder it is copied into.</summary>
    private const string ModFolder = IdleGameCodeModLayout.ModFolder;

    /// <summary>
    /// The folder of the mod's other half, the one the simulation never ticks: the screen it adds to the
    /// game, and the pack both halves are laid into.
    /// </summary>
    private const string ScreensFolder = IdleGameCodeModLayout.ScreensFolder;

    /// <summary>
    /// The project a modder builds, which is the half that holds the pack: building it builds the other half
    /// too, so one build lays out a pack carrying both assemblies.
    /// </summary>
    private const string ModProject = IdleGameCodeModLayout.ModProject;

    /// <summary>
    /// The configuration these cases build the mod in. The CI job that builds it the same way builds Release;
    /// what either reads out of the build is the same path under the configuration's own folder.
    /// </summary>
    private const string BuildConfiguration = "Debug";

    /// <summary>The pack the mod is for, which a player already has when they install the mod.</summary>
    private static string TheGamesPack => Path.Combine(Worktree.Root, "samples", "IdleGame", "pack");

    /// <summary>
    /// The pack the game's own screens are declared in, which a player has too: the mod writes a button of
    /// its own under one of those screens, so a check that read the mod without it would be checking the mod
    /// against half a game.
    /// </summary>
    private static string TheGamesScreens => Path.Combine(Worktree.Root, "samples", "IdleGameScreens");

    /// <summary>The econ built beside these tests, which is the content check a player's game would run.</summary>
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    // Restoring and compiling one small project against a local feed takes seconds; three minutes is the
    // allowance for a PC the owner is gaming on.
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(3));

    // What the pack holds once the build has laid it out, in path order: the modder's manifest and content
    // file as they are committed, and under code/ both assemblies the build produced.
    private static readonly string[] TheManifestTheContentAndTheAssembly =
    [
        Path.Combine("code", $"{ScreensFolder}.dll"),
        Path.Combine("code", $"{ModFolder}.dll"),
        Path.Combine("defs", "goods.json"),
        "pack.json",
    ];

    // The packs the content check reads, in the load order it puts them in: each mod pack follows the pack it
    // depends on, and two packs that depend on the same one are ordered by ID. The mod's screen is a pack of
    // its own because a load that runs the simulation alone registers no screen def type, so the layout of a
    // mod cannot sit in the pack the simulation reads.
    private static readonly string[] TheGameThenTheMod =
        ["idle", "idle.code", "idle.screens", "idle.code.screens"];

    // What a build of the mod's folder reads or writes as text: the project, the restore settings, the
    // sources, and the props, targets and asset files the restore generates from them.
    private static readonly string[] BuildText =
        [".cs", ".csproj", ".config", ".props", ".targets", ".json", ".cache", ".editorconfig"];

    private ScratchFolder _folder = null!;
    private ScratchFolder? _rebuild;
    private BuildResult _build = null!;

    /// <summary>
    /// Copies the committed mod into a folder of a modder's own and builds it once: every case below reads
    /// that one build, so the gate pays for the feed and the restore a single time.
    /// </summary>
    [OneTimeSetUp]
    public async Task BuildTheCommittedModOutsideTheRepositoryAsync()
    {
        var feed = await PackedFeed.OfThisCheckoutAsync();

        _folder = ScratchFolder.CreateOutsideTheRepository();
        _folder.Write(ModRestoreSettings.FileName, ModRestoreSettings.OnlyFrom(feed));
        CopyTheCommittedMod();

        _build = await DotnetBuild.RunAsync(_folder.PathOf(ModProject), BuildTimeout);
    }

    [OneTimeTearDown]
    public void RemoveTheFolder()
    {
        _folder.Dispose();
        _rebuild?.Dispose();
    }

    /// <summary>
    /// The same committed sources built a second time, in a second modder's folder: what a modder has after
    /// rebuilding their copy of the mod, and what another player who built the same sources themselves has.
    /// Built on the first case that asks for one, and once.
    /// </summary>
    private async Task<string> TheSecondBuildOfTheModAsync()
    {
        if (_rebuild is null)
        {
            var feed = await PackedFeed.OfThisCheckoutAsync();
            var folder = ScratchFolder.CreateOutsideTheRepository();
            folder.Write(ModRestoreSettings.FileName, ModRestoreSettings.OnlyFrom(feed));
            CopyTheCommittedModInto(folder);
            var build = await DotnetBuild.RunAsync(folder.PathOf(ModProject), BuildTimeout);
            Assert.That(build.ExitCode, Is.Zero, build.Output);
            _rebuild = folder;
        }

        return ThePackBuiltIn(_rebuild);
    }

    // The bug this catches: the mod gaining something it can only be built with here - a project reference,
    // a repository setting, a package the engine does not ship - so the folder a modder is handed does not
    // build in their hands at all.
    [Test]
    public void Build_OfTheCommittedMod_FromTheKitsFeedAlone_Compiles()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_build.Errors, Is.Empty, _build.Output);
            Assert.That(_build.ExitCode, Is.Zero, _build.Output);
        });
    }

    // The bug this catches: the mod's folder reaching into the checkout, which builds here and for nobody
    // else - and which would hide a gap in what the kit's package actually ships.
    [Test]
    public void ModdersFolder_AfterTheRestore_NamesNoPathIntoTheCheckout()
    {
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

    // The bug this catches: a pack that is missing the assembly it names, or that carries something of the
    // build beside it, which is a mod a player installs and a game then refuses.
    [Test]
    public void ModsPack_HoldsItsManifestUnchanged_ItsContentFile_AndItsAssemblyUnderCode()
    {
        Assert.Multiple(() =>
        {
            Assert.That(FilesInTheBuiltPack(), Is.EqualTo(TheManifestTheContentAndTheAssembly), _build.Output);
            Assert.That(
                File.ReadAllBytes(Path.Combine(TheBuiltPack(), "pack.json")),
                Is.EqualTo(File.ReadAllBytes(
                    Path.Combine(Worktree.Root, "samples", ScreensFolder, "pack", "pack.json"))));
        });
    }

    // The bug this catches: a mod whose pack loads alone but not beside the game it is for - a dependency it
    // got wrong, a def of a type the game does not declare, a field the game's def type has not got.
    [Test]
    public async Task ContentCheck_OfTheBuiltPackBesideTheGamesPack_AcceptsBoth()
    {
        var validate = await EconAsync("validate");

        using var report = JsonDocument.Parse(validate.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(validate.ExitCode, Is.Zero, validate.Output);
            Assert.That(report.RootElement.GetProperty("ok").GetBoolean(), Is.True, validate.Output);
            Assert.That(report.RootElement.GetProperty("defsChecked").GetBoolean(), Is.True, validate.Output);
            Assert.That(PackIdsIn(report), Is.EqualTo(TheGameThenTheMod), validate.Output);

            // The mod's own screen among the game's five, read out of the mod's layout file with no game and
            // no window: a screen a pack brings is checked by the same tool as the game's own.
            Assert.That(ScreensIn(report), Contains.Item("idle.code:salvage"), validate.Output);
        });
    }

    // The bug this catches: a pack whose assembly the loader will not take - no tier stamp on it, no declared
    // module in it, a path the manifest got wrong - which nothing short of loading the code would find.
    [Test]
    public async Task ContentCode_OfTheBuiltPack_NamesTheModsAssemblyLoaded_WithAHashOfItsBytes()
    {
        var code = await EconAsync("code");

        using var report = JsonDocument.Parse(code.StandardOutput);
        var pack = report.RootElement.GetProperty("code").GetProperty("shown").EnumerateArray().Single();
        var assemblies = pack.GetProperty("assemblies").GetProperty("shown").EnumerateArray().ToArray();
        var ticked = assemblies[0];
        var drawn = assemblies[1];
        Assert.Multiple(() =>
        {
            Assert.That(code.ExitCode, Is.Zero, code.Output);
            Assert.That(pack.GetProperty("id").GetString(), Is.EqualTo("idle.code"), code.Output);
            Assert.That(ticked.GetProperty("path").GetString(), Is.EqualTo($"code/{ModFolder}.dll"));
            Assert.That(ticked.GetProperty("runs").GetString(), Is.EqualTo("simulation"));
            Assert.That(ticked.GetProperty("tier").GetString(), Is.EqualTo("L"));
            Assert.That(ticked.GetProperty("loaded").GetBoolean(), Is.True, code.Output);

            // The other half is the mod's screen, which a headless run never opens: this verb says so and
            // leaves it out of the hashed files, so a save made at a window and a save made here agree.
            Assert.That(drawn.GetProperty("path").GetString(), Is.EqualTo($"code/{ScreensFolder}.dll"));
            Assert.That(drawn.GetProperty("runs").GetString(), Is.EqualTo("presentation"));
            Assert.That(drawn.GetProperty("loaded").GetBoolean(), Is.False, code.Output);
            Assert.That(HashesIn(pack), Is.EqualTo(new[] { $"code/{ModFolder}.dll" }), code.Output);
            Assert.That(HashOf(pack, $"code/{ModFolder}.dll"), Does.StartWith("0x"), code.Output);
        });
    }

    /// <summary>Runs one <c>econ content</c> verb over the game's pack and the built one, as JSON.</summary>
    private Task<CommandResult> EconAsync(string verb) => Command.RunAsync(
        Worktree.Root,
        BuildTimeout,
        "dotnet",
        [Econ, "content", verb, TheGamesPack, TheGamesScreens, TheBuiltPack(), TheModsScreens(), "--json"]);

    private static string[] PackIdsIn(JsonDocument report) =>
    [
        .. report.RootElement.GetProperty("packs").GetProperty("shown").EnumerateArray()
            .Select(pack => pack.GetProperty("id").GetString()!),
    ];

    private static string[] ScreensIn(JsonDocument report) =>
    [
        .. report.RootElement.GetProperty("presentation").GetProperty("screens").GetProperty("shown")
            .EnumerateArray().Select(screen => screen.GetProperty("id").GetString()!),
    ];

    private static string[] HashesIn(JsonElement pack) =>
    [
        .. pack.GetProperty("hashed").GetProperty("shown").EnumerateArray()
            .Select(file => file.GetProperty("path").GetString()!),
    ];

    private static string HashOf(JsonElement pack, string path) =>
        pack.GetProperty("hashed").GetProperty("shown").EnumerateArray()
            .Single(file => string.Equals(file.GetProperty("path").GetString(), path, StringComparison.Ordinal))
            .GetProperty("hash").GetString()!;

    /// <summary>The pack folder the build laid out beside the mod's build output.</summary>
    private string TheBuiltPack() => ThePackBuiltIn(_folder);

    /// <summary>
    /// The mod's second pack, as the modder's folder holds it: the screen it adds, its wording and the
    /// button it puts on the game's own screen. Files alone, so no build lays it out and a player installs it
    /// beside the built one.
    /// </summary>
    private string TheModsScreens() => _folder.PathOf(Path.Combine(ScreensFolder, "screens"));

    private static string ThePackBuiltIn(ScratchFolder folder) =>
        folder.PathOf(IdleGameCodeModLayout.PackBuiltIn(BuildConfiguration));

    /// <summary>What that pack holds, as paths within it, in path order.</summary>
    private string[] FilesInTheBuiltPack() =>
    [
        .. Directory
            .EnumerateFiles(TheBuiltPack(), "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(TheBuiltPack(), file))
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>
    /// The mod as it is committed, copied into the modder's folder. Build output is left behind: a modder
    /// receives the sources, and a copy of this checkout's own build would be the thing under test.
    /// </summary>
    private void CopyTheCommittedMod() => CopyTheCommittedModInto(_folder);

    // Both halves, side by side as they are committed: the half the simulation ticks and the half that
    // draws, whose project reference reaches the first one by the same relative path there as here.
    private static void CopyTheCommittedModInto(ScratchFolder folder)
    {
        CopyTheCommittedFolderInto(folder, ModFolder);
        CopyTheCommittedFolderInto(folder, ScreensFolder);
    }

    private static void CopyTheCommittedFolderInto(ScratchFolder folder, string name)
    {
        var committed = Path.Combine(Worktree.Root, "samples", name);
        foreach (var file in Directory.EnumerateFiles(committed, "*", SearchOption.AllDirectories))
        {
            var within = Path.GetRelativePath(committed, file);
            if (within.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            {
                continue;
            }

            var copy = folder.PathOf(Path.Combine(name, within));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }
}
