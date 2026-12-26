// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace SampleScene.Run.WithTheModeOff.Tests;

/// <summary>
/// What a build of the sample that ships the development tools does when mod-development mode is off: it is
/// the game exactly as it ships. No pack of theirs is loaded, no assembly of theirs, no file watcher is
/// opened, and its frames allocate what the build that left the tools out entirely allocates
/// (work/m5-mod-dev-mode/goal.md, *Done when*, "Off means absent").
/// </summary>
/// <remarks>
/// A project of its own, because what it reads is of the whole process and not of one call: the tools'
/// assembly loaded by any other test here would still be loaded for this one. Not parallel, and slow: the
/// run owns a real device and draws the scene whole before it reports, which is seconds and not the fast
/// tier's one (.claude/rules/tests.md).
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class ModeOffCostsNothingTests
{
    /// <summary>Room for the tools' panel, had this run any, and the scene behind it.</summary>
    private const int Width = 1024;
    private const int Height = 768;

    /// <summary>The tick the capture is taken at: enough for the scene to have published its figures.</summary>
    private const long Tick = 5;

    /// <summary>
    /// The assembly the tools live in, named rather than referenced: naming the type would load it, and this
    /// whole process is the run that must not hold it.
    /// </summary>
    private const string TheToolsAssembly = "Economicon.DevTools";

    /// <summary>
    /// The assembly the engine's reload driver lives in, named for the same reason. Only a run in
    /// mod-development mode composes it, so a run with the mode off must hold it no more than the tools'.
    /// </summary>
    private const string TheReloadDriversAssembly = "Economicon.HotReload";

    /// <summary>
    /// The assembly a file watcher's own type lives in, named for the same reason. Nothing here watches a
    /// folder until mod-development mode is on, so a run with it off never loads it.
    /// </summary>
    private const string TheFileWatchersAssembly = "System.IO.FileSystem.Watcher";

    /// <summary>What the tools' own pack calls itself, which this run's load order must not name.</summary>
    private const string TheToolsPack = "economicon.devtools";

    /// <summary>
    /// Every assembly mod-development mode brings with it. The check is over the whole of what the run
    /// loaded rather than over these alone, so whatever else of the mode reached the process shows up too.
    /// </summary>
    private static readonly string[] TheAssembliesTheModeBrings =
        [TheToolsAssembly, TheReloadDriversAssembly, TheFileWatchersAssembly];

    private string _folder = null!;
    private JsonElement _report;

    [OneTimeSetUp]
    public void CaptureTheSceneWithTheModeOff()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sample-mode-off-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_folder);
        using var output = new StringWriter();
        using var error = new StringWriter();

        // The program's own entry point, started as the owner starts it and with no mod-development option
        // on the line. It is asked to open the tools all the same: a run with the mode off has none to open.
        var code = Program.Run(
            [
                "--capture", Path.Combine(_folder, "scene.png"),
                "--seed", "1",
                "--tick", Tick.ToString(CultureInfo.InvariantCulture),
                "--size", $"{Width}x{Height}",
                "--open-the-tools",
            ],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), $"{error}{output}");
        _report = JsonDocument.Parse(output.ToString()).RootElement.Clone();
    }

    [OneTimeTearDown]
    public void RemoveTheCaptureFolder()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void Run_WithTheModeOff_DrawsTheSceneAloneAndSaysTheToolsAreOff()
    {
        var packs = _report.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(_report.GetProperty("developmentTools").GetBoolean(), Is.False, "this run composed none");
            Assert.That(_report.GetProperty("toolsQuadsDrawn").GetInt32(), Is.Zero, "no widget of theirs drew");
            Assert.That(_report.GetProperty("toolsGlyphsDrawn").GetInt32(), Is.Zero);
            Assert.That(
                _report.GetProperty("tunablesListed").ValueKind,
                Is.EqualTo(JsonValueKind.Null),
                "and no panel of theirs listed its world's tunables");
            Assert.That(packs, Has.No.Member(TheToolsPack), "and its load order has no pack of theirs");
            Assert.That(
                _report.GetProperty("figuresDrawn").GetInt32(),
                Is.EqualTo(SampleSceneReport.Figures),
                "the scene drew as ever");
        });
    }

    [Test]
    public void Run_WithTheModeOff_LoadsNoAssemblyTheModeWouldBring()
    {
        var loaded = AppDomain.CurrentDomain.GetAssemblies().Select(each => each.GetName().Name).ToArray();

        Assert.That(
            loaded.Intersect(TheAssembliesTheModeBrings, StringComparer.Ordinal),
            Is.Empty,
            () => "a run with the mode off reaches no line that names the tools, their reload driver or a "
                + $"file watcher, so it loads none of them. What it did load: {string.Join(", ", loaded)}");
    }

    /// <summary>
    /// That the three names above are the names those assemblies are really built under, so the check over
    /// them can fail: a misspelled one names nothing and is never found among what loaded. They cannot be
    /// read off their own types here, that being the load this fixture forbids, so they are looked for in
    /// the list of assemblies this process is allowed to load, which the runtime hands every program and
    /// which holds a path for each. Reading it loads nothing.
    /// </summary>
    [Test]
    public void TheAssembliesTheModeWouldBring_AreNamedAsTheyAreBuilt()
    {
        var loadable = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(Path.GetFileNameWithoutExtension)
            .ToArray();

        Assert.That(
            TheAssembliesTheModeBrings.Except(loadable, StringComparer.Ordinal),
            Is.Empty,
            "each is an assembly this run could load, so finding none of them loaded says something");
    }

    [Test]
    public void Run_WithTheModeOff_AllocatesNothingOverItsSteadyFrames()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_report.GetProperty("steadyFrames").GetInt32(), Is.GreaterThan(0), "frames to count");
            Assert.That(
                _report.GetProperty("steadyFrameBytes").GetInt64(),
                Is.EqualTo(SampleSceneReport.BytesSteadyFramesAllocate),
                "which is what the same run of the build without the tools in it allocates");
        });
    }
}
