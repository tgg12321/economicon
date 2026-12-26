// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ new-game</c> leaves behind: a game folder of the shape a game on this engine has, the whole
/// list of what it wrote, and nothing at all where it refuses. The folder it writes is built in Release by
/// <c>NewGameBuildsTests</c>; these tests are about the files, the report and the refusals.
/// </summary>
public class NewGameCommandTests
{
    // Design section 9: 0 ok, 2 a usage error.
    private const int UsageError = 2;

    /// <summary>What a created game holds, as paths from its folder: the starter's whole manifest.</summary>
    private static readonly string[] TheStartersFiles =
    [
        ".github/workflows/check.yml",
        ".gitignore",
        "CLAUDE.md",
        "Directory.Build.props",
        "Directory.Build.targets",
        "Directory.Packages.props",
        "Game.slnx",
        "LICENSE-NOTE.md",
        "README.md",
        "engine-version.txt",
        "scripts/check.ps1",
        "src/Game.Run/Game.Run.csproj",
        "src/Game.Run/GameJson.cs",
        "src/Game.Run/GameLook.cs",
        "src/Game.Run/GameReadings.cs",
        "src/Game.Run/GameReport.cs",
        "src/Game.Run/GameRun.cs",
        "src/Game.Run/GameScreen.cs",
        "src/Game.Run/GameScreensJson.cs",
        "src/Game.Run/GameScreensModule.cs",
        "src/Game.Run/GameWorld.cs",
        "src/Game.Run/Program.cs",
        "src/Game.Run/ScreenLoading.cs",
        "src/Game.Run/ScreenShown.cs",
        "src/Game.Run/ThingHeld.cs",
        "src/Game.Run/ThingRow.cs",
        "src/Game/Game.csproj",
        "src/Game/GameDefs.cs",
        "src/Game/GameModule.cs",
        "src/Game/GamePack.cs",
        "src/Game/ThingDef.cs",
        "src/Game/pack/defs/look.json",
        "src/Game/pack/defs/screens.json",
        "src/Game/pack/defs/things.json",
        "src/Game/pack/defs/words.json",
        "src/Game/pack/pack.json",
        "tests/Directory.Build.props",
        "tests/Game.Tests/GainingSystemTests.cs",
        "tests/Game.Tests/Game.Tests.csproj",
        "tests/Game.Tests/GameUnderTest.cs",
        "tests/Game.Tests/ScreenTests.cs",
    ];

    // What the two refusal tests leave behind: the file or the marker the test itself put there, and
    // nothing of the starter's.
    private static readonly string[] OnlyTheTestsOwnFile = ["notes.txt"];

    private static readonly string[] OnlyTheEnginesSolution = ["Economicon.slnx"];

    [Test]
    public void NewGame_InAFolderThatIsNotThere_WritesTheStartersWholeManifest()
    {
        using var folder = NewGameFolder.Create();

        var exitCode = TheBinary(["new-game", folder.Game], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero, error);
            Assert.That(folder.Files(), Is.EqualTo(TheStartersFiles));
            Assert.That(error, Is.Empty);
            Assert.That(output, Does.Contain(folder.Game));
        });
    }

    // The report is the only way a caller learns what is on disk, so it names every file and not a page of
    // them (.claude/rules/visibility.md, "Output is bounded": the whole list is the bound here).
    [Test]
    public void NewGame_WithoutJson_NamesEveryFileItWrote()
    {
        using var folder = NewGameFolder.Create();

        TheBinary(["new-game", folder.Game], out var output, out _);

        Assert.That(TheStartersFiles.Where(file => !output.Contains(file, StringComparison.Ordinal)), Is.Empty);
    }

    [Test]
    public void NewGameJson_ReportsTheFolderAndEveryFileItWrote()
    {
        using var folder = NewGameFolder.Create();

        var exitCode = TheBinary(["new-game", folder.Game, "--json"], out var output, out var error);

        var written = JsonSerializer.Deserialize(output, EconJsonContext.Default.GameWritten);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero, error);
            Assert.That(written!.Folder, Is.EqualTo(folder.Game));
            Assert.That(written.Files, Is.EqualTo(TheStartersFiles));
        });
    }

    // Every verb's JSON ends in the one byte a line ends with, whatever the writer or the platform would
    // choose: CI compares these lines between systems byte for byte (JsonAnswer).
    [Test]
    public void NewGameJson_ThroughAWriterWhoseNewLineIsTheWindowsOne_EndsWithALineFeedAlone()
    {
        using var folder = NewGameFolder.Create();
        using var output = new StringWriter { NewLine = "\r\n" };
        using var error = new StringWriter();

        Program.Run(["new-game", folder.Game, "--json"], output, error);

        Assert.That(output.ToString(), Does.EndWith("}\n").And.Not.Contain("\r"));
    }

    [Test]
    public void NewGame_InAnEmptyFolderThatIsAlreadyThere_WritesTheStarterIntoIt()
    {
        using var folder = NewGameFolder.Create();
        Directory.CreateDirectory(folder.Game);

        var exitCode = TheBinary(["new-game", folder.Game], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero, error);
            Assert.That(folder.Files(), Is.EqualTo(TheStartersFiles));
        });
    }

    // A folder with anything in it may be a game, a checkout or the owner's documents: overwriting it is the
    // one mistake this verb could make that cannot be undone, so it is refused before anything is written.
    [Test]
    public void NewGame_InAFolderThatHoldsAFile_ExitsTwo_AndWritesNothing()
    {
        using var folder = NewGameFolder.Create();
        Directory.CreateDirectory(folder.Game);
        File.WriteAllText(Path.Combine(folder.Game, "notes.txt"), "mine");

        var exitCode = TheBinary(["new-game", folder.Game], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain(folder.Game).And.Contain("holds"));
            Assert.That(output, Is.Empty);
            Assert.That(folder.Files(), Is.EqualTo(OnlyTheTestsOwnFile));
        });
    }

    [Test]
    public void NewGame_InAFolderThatHoldsAFolder_ExitsTwo_AndWritesNothing()
    {
        using var folder = NewGameFolder.Create();
        Directory.CreateDirectory(Path.Combine(folder.Game, "src"));

        var exitCode = TheBinary(["new-game", folder.Game], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("holds"));
            Assert.That(folder.Files(), Is.Empty);
        });
    }

    // A game inside the engine's own checkout would be built by the engine's solution and gate, and its
    // build props would find the engine around it rather than beside it. The checkout is recognised by the
    // engine's solution file, which is the same marker the game's own build props walk up for.
    [Test]
    public void NewGame_InsideAFolderHoldingTheEnginesSolution_ExitsTwo_AndWritesNothing()
    {
        using var folder = NewGameFolder.Create();
        File.WriteAllText(folder.PathOf("Economicon.slnx"), "<Solution />");

        var exitCode = TheBinary(["new-game", folder.Game], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("Economicon.slnx"));
            Assert.That(output, Is.Empty);
            Assert.That(folder.Everything(), Is.EqualTo(OnlyTheEnginesSolution));
        });
    }

    // And the engine checkout these tests themselves run in, which is the folder the owner would reach for.
    [Test]
    public void NewGame_InTheEngineCheckoutTheseTestsRunIn_ExitsTwo_AndWritesNothing()
    {
        var inside = Path.Combine(TheEngineCheckout(), "tmp", $"new-game-tests-{Guid.NewGuid():N}");

        var exitCode = TheBinary(["new-game", inside], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("Economicon.slnx"));
            Assert.That(output, Is.Empty);
            Assert.That(Directory.Exists(inside), Is.False);
        });
    }

    // A path is an input whose forms cannot be listed, so whatever the system will not make a path of is a
    // usage error with its reason, and never a crash.
    [Test]
    public void NewGame_WithAFolderTheSystemCannotMake_ExitsTwo_AndSaysSo()
    {
        var exitCode = TheBinary(["new-game", "\0not-a-path"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("no folder this system can make"));
            Assert.That(output, Is.Empty);
        });
    }

    // A file where the game's folder would go is not a folder that holds files, and saying it holds files
    // would send the reader looking for files that are not there.
    [Test]
    public void NewGame_WhereAFileAlreadySitsUnderThatName_ExitsTwo_AndSaysItIsAFile()
    {
        using var folder = NewGameFolder.Create();
        File.WriteAllText(folder.Game, string.Empty);

        var exitCode = TheBinary(["new-game", folder.Game], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("that is a file"));
            Assert.That(output, Is.Empty);
        });
    }

    [TestCase("new-game")]
    [TestCase("new-game", "--json")]
    public void NewGame_WithNoFolderToWrite_ExitsTwo_AndWritesItsUsage(params string[] args)
    {
        var exitCode = TheBinary(args, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain(Verbs.NewGame.Usage));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void NewGame_WithAnOptionItDoesNotKnow_ExitsTwo_AndNamesIt()
    {
        using var folder = NewGameFolder.Create();

        var exitCode = TheBinary(["new-game", folder.Game, "--jsno"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("--jsno"));
            Assert.That(output, Is.Empty);
            Assert.That(folder.Files(), Is.Empty);
        });
    }

    // The files are templates travelling inside the binary, so a template dropped from the build would leave
    // a game missing a file with nothing to say so. Every file of the manifest has to arrive with content.
    [Test]
    public void NewGame_WritesEveryFileOfTheManifestWithSomethingInIt()
    {
        using var folder = NewGameFolder.Create();

        TheBinary(["new-game", folder.Game], out _, out var error);

        Assert.That(error, Is.Empty);
        Assert.That(TheStartersFiles.Where(file => folder.Text(file).Length == 0), Is.Empty);
    }

    // The game reaches the engine the way ../tradegame-game does (questions.md, A1): its own build props
    // walk up for a checkout named economicon beside it and import the engine's shared settings from there.
    [Test]
    public void NewGame_WritesBuildPropsThatFindTheEngineBesideTheGame()
    {
        using var folder = NewGameFolder.Create();

        TheBinary(["new-game", folder.Game], out _, out _);

        Assert.That(
            folder.Text("Directory.Build.props"),
            Does.Contain("economicon/Economicon.slnx").And.Contain("quality/Economicon.props"));
    }

    private static string TheEngineCheckout()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Economicon.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new DirectoryNotFoundException("No folder above the tests holds Economicon.slnx.");
    }

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
