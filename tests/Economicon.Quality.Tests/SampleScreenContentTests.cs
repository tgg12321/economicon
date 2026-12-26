// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What the sample screen needs at runtime travels with the program that runs it, and the program really
/// opens that screen: these tests start it as a player's own machine would, offscreen and behind a hidden
/// window, and read the one line of JSON it writes. The pack is referenced, not copied by hand, so they are
/// also what says the reference carries the layout file, the font and the notices that stay with it.
/// </summary>
public class SampleScreenContentTests
{
    // The screen the pack declares, which is the one a run opens when its line names none.
    private const string TheScreen = "samplescreen:main";

    // The layout file the screen is written in, as the content check names it inside its pack.
    private const string LayoutFile = "defs/screens.json";

    // The kind of widget that file names, and a kind nothing registers, for the broken copy below.
    private const string TheKindTheLayoutNames = "engine:column";
    private const string BrokenKind = "engine:nosuchkind";

    // What econ exits with over content it found a fault in (design section 9).
    private const int ContentFaults = 1;

    // A capture asked for in a size and a tick none of the program's defaults would give, so a report that
    // agrees with them is a report of what this command line asked for.
    private const int CaptureTick = 2;
    private const int CaptureWidth = 320;
    private const int CaptureHeight = 192;
    private const int CaptureFrames = 3;

    /// <summary>A run draws a handful of frames in about a second; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    // The packs the sample screen is made of, in load order: the engine's own navigation keys, which ship as
    // an ordinary data pack so the screen can be walked by the keyboard, and the screen's own pack, whose
    // layout file is the screen - so a run that reports the screen reported a screen read from that pack.
    private static readonly string[] TheScreensOwnPacks = ["economicon.ui", "samplescreen"];

    // The sample screen's pack as it is beside a built program: this test project references the program, so
    // the pack reached this folder the same way it reaches the program's own.
    private static string PackBesideTheProgram =>
        Path.Combine(AppContext.BaseDirectory, "samples", "SampleScreenPack", "pack");

    [TestCase("pack.json", TestName = "SampleScreenPackBesideTheProgram_HoldsItsManifest")]
    [TestCase("defs/screens.json", TestName = "SampleScreenPackBesideTheProgram_HoldsItsLayoutFile")]
    [TestCase("fonts/samplescreen/syncopate.ttf", TestName = "SampleScreenPackBesideTheProgram_HoldsItsFont")]
    [TestCase(
        "fonts/samplescreen/syncopate-LICENSE.txt",
        TestName = "SampleScreenPackBesideTheProgram_HoldsTheFontLicence")]
    [TestCase(
        "fonts/samplescreen/syncopate-README.md",
        TestName = "SampleScreenPackBesideTheProgram_HoldsTheFontNotice")]
    public void SampleScreenPackBesideTheProgram_HoldsTheFileThePackNames(string file)
    {
        var path = Path.Combine(PackBesideTheProgram, file.Replace('/', Path.DirectorySeparatorChar));

        Assert.That(File.Exists(path), Is.True, $"{file} did not ship beside the program");
        Assert.That(new FileInfo(path).Length, Is.GreaterThan(0), $"{file} shipped empty");
    }

    [Test]
    [Category("Slow")]
    public async Task SampleScreenProgram_StartedOutsideTheCheckout_FindsItsPackAndCapturesTheScreen()
    {
        var elsewhere = Elsewhere();
        var picture = Path.Combine(elsewhere, "screen.png");
        try
        {
            var run = await RunTheScreenAsync(elsewhere, "--capture", picture);

            Assert.That(run.StandardError, Is.Empty);
            Assert.That(run.ExitCode, Is.Zero, run.Output);
            using var report = JsonDocument.Parse(run.StandardOutput);
            var screen = report.RootElement;
            using var beside = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(picture, ".json")));
            Assert.Multiple(() =>
            {
                Assert.That(
                    screen.GetProperty("contentRoot").GetString(),
                    Is.EqualTo(PackBesideTheProgram),
                    "the program looked for its content somewhere other than beside itself");
                Assert.That(
                    screen.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                    Is.EqualTo(TheScreensOwnPacks),
                    "the program loaded something other than the sample screen's own pack");
                Assert.That(screen.GetProperty("screen").GetString(), Is.EqualTo(TheScreen));
                Assert.That(
                    screen.GetProperty("widgets").GetInt32(),
                    Is.GreaterThan(1),
                    "the screen opened with no widget of its own under the tree's root");
                Assert.That(
                    screen.GetProperty("publicationTick").GetInt64(),
                    Is.GreaterThanOrEqualTo(CaptureTick),
                    "the screen was drawn before the tick the line asked for had been published");
                Assert.That(
                    screen.GetProperty("frames").GetInt32(),
                    Is.GreaterThanOrEqualTo(CaptureFrames),
                    "the run reported fewer frames than it was asked to draw");
                Assert.That(
                    screen.GetProperty("host").GetProperty("hostFrame").GetInt64(),
                    Is.GreaterThanOrEqualTo(CaptureFrames),
                    "the host's own report of what the frames cost did not come through");
                Assert.That(
                    screen.GetProperty("takesTheWindowsInput").GetBoolean(),
                    Is.False,
                    "a run drawing a picture reported a pointer and a keyboard reaching the screen");
                Assert.That(screen.GetProperty("width").GetInt32(), Is.EqualTo(CaptureWidth));
                Assert.That(screen.GetProperty("height").GetInt32(), Is.EqualTo(CaptureHeight));
                Assert.That(File.Exists(picture), Is.True, "the run wrote no picture");
                Assert.That(
                    beside.RootElement.GetProperty("screen").GetString(),
                    Is.EqualTo(TheScreen),
                    "the report beside the picture names another screen than the one on stdout");
            });
        }
        finally
        {
            FolderRemoval.Delete(elsewhere);
        }
    }

    /// <summary>
    /// The same screen behind a window of its own, hidden and unfocusable: the owner plays on the machine
    /// agents work on, so nothing here may show or take a window (CLAUDE.md). A windowed run that could not
    /// make its window would exit nonzero rather than draw offscreen in silence.
    /// </summary>
    [Test]
    [Category("Slow")]
    public async Task SampleScreenProgram_BehindAHiddenWindow_DrawsTheScreenAndExitsZero()
    {
        var elsewhere = Elsewhere();
        try
        {
            var run = await RunTheScreenAsync(elsewhere, "--window");

            Assert.That(run.StandardError, Is.Empty);
            Assert.That(run.ExitCode, Is.Zero, run.Output);
            using var report = JsonDocument.Parse(run.StandardOutput);
            var screen = report.RootElement;
            Assert.Multiple(() =>
            {
                Assert.That(screen.GetProperty("screen").GetString(), Is.EqualTo(TheScreen));
                Assert.That(screen.GetProperty("widgets").GetInt32(), Is.GreaterThan(1));
                Assert.That(
                    screen.GetProperty("publicationTick").GetInt64(),
                    Is.GreaterThanOrEqualTo(CaptureTick));
                Assert.That(
                    screen.GetProperty("capture").ValueKind,
                    Is.EqualTo(JsonValueKind.Null),
                    "a windowed run wrote a picture");

                // The bug this catches: a window a person could sit at whose mouse and keyboard never reach
                // the screen, which no picture and no report of what was drawn would show.
                Assert.That(
                    screen.GetProperty("takesTheWindowsInput").GetBoolean(),
                    Is.True,
                    "the window's own input does not reach the screen");
            });
        }
        finally
        {
            FolderRemoval.Delete(elsewhere);
        }
    }

    /// <summary>
    /// The screen is layout data in the pack and not C#, so the engine's own content check reads it: it
    /// names the screen with the pack, the file and the line it was written on, which is how an agent sees
    /// what a pack would draw without opening a window (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    [Category("Slow")]
    public async Task ContentValidate_OverTheSampleScreensPack_ExitsZero_AndNamesTheScreenWithItsPackFileAndLine()
    {
        var validate = await ValidateAsync(PackInTheCheckout);

        Assert.Multiple(() =>
        {
            Assert.That(validate.ExitCode, Is.Zero, validate.Output);
            Assert.That(validate.StandardOutput, Does.Contain("1 screen"));
            Assert.That(
                validate.StandardOutput,
                Does.Match($@"{TheScreen} at samplescreen {LayoutFile}:\d+"),
                "the check named the screen without the pack, the file and the line it was written on");
        });
    }

    /// <summary>
    /// Every widget and every binding the layout file holds is named by the check with its own file and
    /// line, so an agent that cannot open a window still sees what a pack would draw and what it reads
    /// (.claude/rules/visibility.md). A widget added to the file and left unnamed by the check fails here.
    /// </summary>
    [Test]
    [Category("Slow")]
    public async Task ContentValidate_OverTheSampleScreensPack_NamesEveryWidgetAndBindingWithItsFileAndLine()
    {
        var validate = await ValidateAsync(PackInTheCheckout);

        Assert.That(validate.ExitCode, Is.Zero, validate.Output);
        var widgets = TheWidgetIdsIn(PackInTheCheckout);
        Assert.That(widgets, Is.Not.Empty, "the layout file holds no widget at all");
        Assert.Multiple(() =>
        {
            foreach (var widget in widgets)
            {
                Assert.That(
                    validate.StandardOutput,
                    Does.Match($@"{widget} engine:widget slot \d+ at samplescreen {LayoutFile}:\d+"),
                    $"the check did not name widget {widget} with its file and line");
            }

            foreach (var binding in TheBindingsIn(PackInTheCheckout))
            {
                Assert.That(
                    validate.StandardOutput,
                    Does.Match($@"binding text {binding} at samplescreen {LayoutFile}:\d+"),
                    $"the check did not name binding {binding} with its file and line");
            }
        });
    }

    /// <summary>
    /// And the other way about: a name in that file no game registered is a fault of the pack, reported
    /// against the line it was written on rather than against the pack as a whole.
    /// </summary>
    [Test]
    [Category("Slow")]
    public async Task ContentValidate_OverAPackWhoseLayoutNamesAKindNothingRegistered_ExitsRed_AndNamesTheLine()
    {
        using var folder = ScratchFolder.Create();
        var pack = WriteThePackWithABrokenName(folder);

        var validate = await ValidateAsync(pack);

        Assert.Multiple(() =>
        {
            Assert.That(validate.ExitCode, Is.EqualTo(ContentFaults), validate.Output);
            Assert.That(validate.StandardOutput, Does.Contain(BrokenKind));
            Assert.That(
                validate.StandardOutput,
                Does.Match($@"{LayoutFile}:{TheLineTheKindIsWrittenOnIn(PackInTheCheckout)}:\d+"),
                "the fault did not name the line the broken name was written on");
        });
    }

    // Every widget the committed layout file declares, and every view-model value one of them is bound to,
    // read out of the file itself so that a widget or a binding added to it is checked here without this
    // test being rewritten.
    private static string[] TheWidgetIdsIn(string pack) =>
        [.. DefsOf(pack)
            .Where(def => string.Equals(def.GetProperty("type").GetString(), "engine:widget", StringComparison.Ordinal))
            .Select(def => def.GetProperty("id").GetString()!)];

    private static string[] TheBindingsIn(string pack) =>
        [.. DefsOf(pack)
            .Where(def => def.TryGetProperty("binding", out _))
            .Select(def => def.GetProperty("binding").GetString()!)
            .Distinct(StringComparer.Ordinal)];

    // The layout file as the content reader takes it: a def file may hold comments and trailing commas.
    private static JsonElement[] DefsOf(string pack)
    {
        using var defs = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(pack, "defs", "screens.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        return [.. defs.RootElement.EnumerateArray().Select(def => def.Clone())];
    }

    // The line of the committed layout file the widget's kind is written on, which a fault over that name
    // has to name. Found in the file rather than written down here, so a line added to it moves this with it.
    private static int TheLineTheKindIsWrittenOnIn(string pack) =>
        Array.FindIndex(
            File.ReadAllLines(Path.Combine(pack, "defs", "screens.json")),
            line => line.Contains(TheKindTheLayoutNames, StringComparison.Ordinal)) + 1;

    // The sample screen's pack as the repository holds it, which is the one the check reads: beside the
    // program it is a copy of these same files.
    private static string PackInTheCheckout =>
        Path.Combine(Worktree.Root, "samples", "SampleScreenPack", "pack");

    // The pack with one name in its layout file broken, written into a folder of this test's own: the
    // committed pack is never touched.
    private static string WriteThePackWithABrokenName(ScratchFolder folder)
    {
        var pack = Directory.CreateDirectory(folder.PathOf("pack")).FullName;
        var defs = Directory.CreateDirectory(Path.Combine(pack, "defs")).FullName;
        File.Copy(Path.Combine(PackInTheCheckout, "pack.json"), Path.Combine(pack, "pack.json"));
        File.WriteAllText(
            Path.Combine(defs, "screens.json"),
            File.ReadAllText(Path.Combine(PackInTheCheckout, "defs", "screens.json"))
                .Replace(TheKindTheLayoutNames, BrokenKind, StringComparison.Ordinal));
        return pack;
    }

    // The engine's own content check over one pack, as a developer or CI runs it. econ.dll is beside these
    // tests because the project references Economicon.Cli, so it is the one the solution build produced.
    private static Task<CommandResult> ValidateAsync(string pack) =>
        Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [Path.Combine(AppContext.BaseDirectory, "econ.dll"), "content", "validate", pack]);

    // A folder of this test's own outside the checkout, so a run started there finds its content beside the
    // program and never beside the folder it was started from.
    private static string Elsewhere() =>
        Directory.CreateDirectory(Path.Combine(
            TempFolder.Path, "economicon-sample-screen-tests", Guid.NewGuid().ToString("N"))).FullName;

    // One run of the screen, as a player's own machine would: the program from beside these tests, started in
    // a folder of its own outside the checkout.
    private static Task<CommandResult> RunTheScreenAsync(string elsewhere, params string[] how)
    {
        string[] line =
        [
            Path.Combine(AppContext.BaseDirectory, "SampleScreen.Run.dll"),
            .. how,
            "--tick",
            CaptureTick.ToString(CultureInfo.InvariantCulture),
            "--frames",
            CaptureFrames.ToString(CultureInfo.InvariantCulture),
            "--size",
            $"{CaptureWidth}x{CaptureHeight}",
        ];

        return Command.RunAsync(elsewhere, RunTimeout, "dotnet", line);
    }
}
