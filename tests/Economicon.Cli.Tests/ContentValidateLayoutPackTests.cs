// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The engine's own tool over the layout packs this repo commits: every one of them is read by
/// <c>econ content validate</c>, and what the run says about each is written down here, so a pack committed
/// later that the tool cannot read fails rather than passing unnoticed (goal.md of work/m5-layout-files,
/// <i>How the owner will check it</i>). The packs are found on disk, not listed: the list below says what the
/// tool makes of each, and a layout pack with no entry is a failure of the first test. The sample games' own
/// packs are swept beside the test packs, because a game's screens are read by this tool exactly as a mod's
/// are (work/m7-idle-game/progress.md, T6).
/// </summary>
public partial class ContentValidateLayoutPackTests
{
    // Design section 9: 0 no faults, 1 content faults.
    private const int Ok = 0;

    private const int ContentFaults = 1;

    /// <summary>
    /// Every layout pack this repo commits but a sample game's own mods, the packs its run is read with, and
    /// what the tool makes of it. A mod names the pack it patches in its manifest, so it is read with that
    /// pack and not alone. A sample data mod is named by its own tests and by nothing else
    /// (the rule Economicon.Quality.Tests holds every sample pack to), so its entries are in the file of this
    /// class named after it.
    /// </summary>
    private static readonly LayoutPack[] TheLayoutPacksOfNoSamplesOwnMod =
    [
        // The pack standing in for a game's own screens, which says in data what its screens read.
        new(
            "testpacks/testpack-layout-base",
            ["testpacks/testpack-layout-base"],
            Ok,
            ["testpack.floor:ledger"],
            Fault: null),

        // The data mod that moves, patches and removes over those screens and adds one of its own.
        new(
            "testpacks/testpack-layout-mod",
            ["testpacks/testpack-layout-base", "testpacks/testpack-layout-mod"],
            Ok,
            ["testpack.floor-mod:summary", "testpack.floor:ledger"],
            Fault: null),

        // A second mod patching the same widget, which is no fault: the later one wins.
        new(
            "testpacks/testpack-layout-later-mod",
            [
                "testpacks/testpack-layout-base", "testpacks/testpack-layout-mod",
                "testpacks/testpack-layout-later-mod",
            ],
            Ok,
            ["testpack.floor-mod:summary", "testpack.floor:ledger"],
            Fault: null),

        // The mod whose operation clashes with the one before it: patching a widget that mod removed.
        new(
            "testpacks/testpack-layout-clashing-mod",
            [
                "testpacks/testpack-layout-base", "testpacks/testpack-layout-mod",
                "testpacks/testpack-layout-clashing-mod",
            ],
            ContentFaults,
            [],
            "operation-on-missing-def"),

        // The mod that moves a widget under a holder nothing declares.
        new(
            "testpacks/testpack-layout-broken-mod",
            ["testpacks/testpack-layout-base", "testpacks/testpack-layout-broken-mod"],
            ContentFaults,
            [],
            "widget-not-on-the-screen"),

        // The idle game's own screens, read with the game's pack: its layout names bindings of the view
        // model the game registers, which the tool checks against the shape the pack declares in data.
        new(
            "samplepacks/IdleGameScreens",
            ["samplepacks/IdleGame/pack", "samplepacks/IdleGameScreens"],
            Ok,
            [
                "idle.screens:market", "idle.screens:settings", "idle.screens:upgrades",
                "idle.screens:workshops", "idle.screens:yard",
            ],
            Fault: null),

        // The sample screen's own base pack: the screen this goal's program shows, with its layout, theme
        // and text, read on its own as a game's pack is.
        new(
            "samplepacks/SampleScreenPack/pack",
            ["samplepacks/SampleScreenPack/pack"],
            Ok,
            ["samplescreen:main"],
            Fault: null),

        // The screen the sample C# mod brings, read with the screen it adds its way in to and with the pack
        // carrying the half it is bound to. Both of those packs name assemblies that the build lays in and
        // the checkout does not commit, so the run ends in their fault and publishes no screen. What the tool
        // makes of the mod once both halves are built is in SampleCodeModScreenTests.
        new(
            "samplepacks/SampleCodeMod.Screens/pack",
            [
                "samplepacks/SampleScreenPack/pack", "samplepacks/SampleCodeMod/pack",
                "samplepacks/SampleCodeMod.Screens/pack",
            ],
            ContentFaults,
            [],
            "file-not-in-pack"),

        // The example settings screen, a pack of its own that a game ships as it stands or copies from.
        new(
            "samplepacks/SettingsScreenPack",
            ["samplepacks/SettingsScreenPack"],
            Ok,
            ["sample.settings:options"],
            Fault: null),

        // The C# mod's own pack: its widget's properties are written under a def type its own assembly
        // declares, and a verb that reads content runs no game, so the tool stops at that def type and never
        // reaches the layout. A pack whose kinds come from its own code is read by the game that loads it.
        new(
            "testpacks/testpack-mod-screens",
            ["testpacks/testpack-mod-screens"],
            ContentFaults,
            [],
            "unknown-def-type"),

        // The data mod that restyles the engine's own in-game tools: it patches one widget of their console,
        // so it is a layout pack too, and it is read with the pack the tools arrive in.
        new(
            "testpacks/testpack-devtools-restyle-mod",
            ["packs/economicon.devtools", "testpacks/testpack-devtools-restyle-mod"],
            Ok,
            ["economicon.devtools:tools"],
            Fault: null),

        // The sample's own data mod over those same tools, which a modder edits while the sample draws: it
        // patches the text of one widget of their console, so it is a layout pack of the same shape as the
        // restyle above and is read with the pack the tools arrive in. What the tool makes of a broken edit
        // of it, pack, file and line, is held to by ContentValidateSampleToolsModTests.
        new(
            "samplepacks/SampleToolsModPack",
            ["packs/economicon.devtools", "samplepacks/SampleToolsModPack"],
            Ok,
            ["economicon.devtools:tools"],
            Fault: null),

        // The C# mod's own panel in the tools' screen: its warmth bar is written under the def type that
        // mod's assembly declares, so the tool stops at that def type exactly as it does for the mod's own
        // screen above, and the game that loads the mod is what reads the panel.
        new(
            "testpacks/testpack-devtools-mod-panel",
            ["packs/economicon.devtools", "testpacks/testpack-devtools-mod-panel"],
            ContentFaults,
            [],
            "unknown-def-type"),

        // The restyle that adds a widget to the tools' screen under a kind nothing registers. The restyle
        // that patches a style value the engine has not is no layout pack and is read by
        // ContentValidateRestyledToolsPackTests, which is where the file and line of both are held to.
        new(
            "testpacks/testpack-devtools-unknown-kind-mod",
            ["packs/economicon.devtools", "testpacks/testpack-devtools-unknown-kind-mod"],
            ContentFaults,
            [],
            "unknown-widget-kind"),
    ];

    /// <summary>
    /// Every layout pack the table holds, the sample data mods' entries among them.
    /// </summary>
    private static LayoutPack[] WhatTheToolMakesOfEachLayoutPack() =>
        [.. TheLayoutPacksOfNoSamplesOwnMod, .. TheLayoutPacksOfASamplesOwnMods()];

    [Test]
    public void LayoutPacks_OnDisk_AreTheOnesThisTestSaysWhatTheToolMakesOf()
    {
        Assert.That(
            LayoutPackFolders(),
            Is.EqualTo(WhatTheToolMakesOfEachLayoutPack().Select(pack => pack.Folder).Order(StringComparer.Ordinal)));
    }

    [TestCaseSource(nameof(WhatTheToolMakesOfEachLayoutPack))]
    public void ContentValidate_ALayoutPackThisRepoCommits_EndsAndListsItsScreensTheWayItSaysHere(
        LayoutPack pack)
    {
        var (exitCode, written, error) = Validate(pack.ReadWith);

        Assert.That(exitCode, Is.EqualTo(pack.ExitCode), error);
        var report = JsonDocument.Parse(written).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(
                ScreensListed(report),
                Is.EquivalentTo(pack.Screens),
                "every screen of the set, each with its pack, file and line");
            Assert.That(FaultKinds(report), Is.EqualTo(pack.Fault is null ? [] : new[] { pack.Fault }));
        });
    }

    /// <summary>
    /// One committed layout pack: the folder it sits in beside these tests, the folders its run reads, how
    /// that run ends, the screens it lists, and the one fault kind it reports, or null for a pack the tool
    /// reads clean.
    /// </summary>
    public sealed record LayoutPack(
        string Folder, string[] ReadWith, int ExitCode, string[] Screens, string? Fault)
    {
        /// <summary>The folder, so a failing case says which pack it was about.</summary>
        public override string ToString() => Folder;
    }

    // Where the committed packs are copied beside these tests: the test packs and the sample games' own.
    private static readonly string[] PackRoots = ["testpacks", "samplepacks"];

    // The folder a sample pack of files alone keeps its manifest in, inside the folder it was committed as.
    private const string ThePackFolder = "pack";

    // A pack is a layout pack when one of its files declares a screen or a widget, read off disk rather than
    // listed, so a layout pack committed later is run through the tool the day it is written. A pack is a
    // folder holding a manifest, which is what the tool is handed, and is named by its path from here.
    // The sample packs that are files alone are left out: such a pack is a modder's pack, which no test file
    // but its own may name (Economicon.Quality.Tests/SamplePackNamesTests), so each is held to this verb in a
    // test file of its own beside this one.
    private static IEnumerable<string> LayoutPackFolders() =>
        PackRoots
            .Select(root => Path.Combine(AppContext.BaseDirectory, root))
            .Where(Directory.Exists)
            .SelectMany(root => Directory.EnumerateFiles(root, "pack.json", SearchOption.AllDirectories))
            .Select(manifest => Path.GetDirectoryName(manifest)!)
            .Where(folder => Directory
                .EnumerateFiles(folder, "*.json", SearchOption.AllDirectories)
                .Any(file => File.ReadAllText(file).Contains("\"engine:screen\"", StringComparison.Ordinal)
                    || File.ReadAllText(file).Contains("\"engine:widget\"", StringComparison.Ordinal)))
            .Select(folder => Path.GetRelativePath(AppContext.BaseDirectory, folder).Replace('\\', '/'))
            .Where(folder => !IsASamplePackOfFilesAlone(folder))
            .Order(StringComparer.Ordinal);

    // A sample pack of files alone is one the checkout committed under its samples with no project of its
    // own; files and nothing else is what a data mod is. Its files arrive beside these tests one folder
    // deeper than a game's own content pack (Economicon.Cli.Tests.csproj), and which checkout folder they
    // came from is read off disk, so this file names none of them.
    private static bool IsASamplePackOfFilesAlone(string folder)
    {
        var parts = folder.Split('/');
        if (parts.Length != 3 || !string.Equals(parts[2], ThePackFolder, StringComparison.Ordinal))
        {
            return false;
        }

        var committed = Path.Combine(Checkout.Root, "samples", parts[1]);
        return Directory.Exists(committed) && !Directory.EnumerateFiles(committed, "*.csproj").Any();
    }

    private static string[] ScreensListed(JsonElement report) =>
    [
        .. report.GetProperty("presentation").GetProperty("screens").GetProperty("shown").EnumerateArray()
            .Select(screen => screen.GetProperty("id").GetString()!),
    ];

    private static string[] FaultKinds(JsonElement report) =>
    [
        .. report.GetProperty("errors").GetProperty("shown").EnumerateArray()
            .Select(fault => fault.GetProperty("kind").GetString()!)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];

    private static (int ExitCode, string Output, string Error) Validate(string[] folders)
    {
        string[] arguments =
        [
            "content",
            "validate",
            .. folders.Select(folder => Path.Combine(AppContext.BaseDirectory, folder)),
            "--json",
        ];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, output.ToString(), error.ToString());
    }
}
