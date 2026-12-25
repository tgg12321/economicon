// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// The mod a crash came from, and the lines a mod adds to a report of its own. The mod's code is loaded from
/// its file into a load context of its own, as a pack's code reaches a run, so that the walk from an error's
/// stack to the mod that raised it is the walk a real run makes.
/// </summary>
public class ModsInAReportTests
{
    /// <summary>What the stand-in mod's module writes into a report when it is asked for its own lines.</summary>
    private const string WhatTheTillSays = "the drawer would not close";

    /// <summary>The module of the stand-in mod whose system throws on every tick.</summary>
    private const string TheJammingModule = "TestMod.Throws.TillThatJams";

    /// <summary>The stand-in mod's own code: a method that throws and one that calls through to another's.</summary>
    private const string TheModsOwnCode = "TestMod.Throws.Jams";

    /// <summary>
    /// A wait that never returns: a mod whose report lines hang. Never set and never given up, so the thread
    /// a report abandoned stays parked here until the test run ends and writes nothing.
    /// </summary>
    private static readonly ManualResetEventSlim ALineThatNeverComes = new(initialState: false);

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-crash-mods-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    [Test]
    public void Write_ForAnErrorRaisedInAModsCode_NamesThePackItCameFromAndTheModule()
    {
        var code = AModLoadedAsAPacksCodeIs("pack testthrows");
        using var worlds = new AWorldToRun();
        var world = worlds.Build(TheJammingModuleOf(code));
        var jammed = Assert.Throws<InvalidOperationException>(world.Advance)!;

        var written = AReportWriter().Write(
            ARunWith(AMod(code, "testthrows", "1.4.0")), "simulation", jammed);

        var raised = TheReportIn(written).GetProperty("modThatRaisedIt");
        Assert.Multiple(() =>
        {
            Assert.That(jammed.Message, Is.EqualTo("the till jammed"));
            Assert.That(raised.GetProperty("id").GetString(), Is.EqualTo("testthrows"));
            Assert.That(raised.GetProperty("version").GetString(), Is.EqualTo("1.4.0"));
            Assert.That(raised.GetProperty("module").GetString(), Is.EqualTo("testthrows:jamming-till"));
        });
    }

    // Every frame of this one is the engine's own or the test's, which the host loaded itself: a report that
    // named a mod here would blame a mod for the engine's faults.
    [Test]
    public void Write_ForAnErrorNoModsCodeIsIn_NamesNoMod()
    {
        var code = AModLoadedAsAPacksCodeIs("pack testthrows");

        var written = AReportWriter().Write(
            ARunWith(AMod(code, "testthrows", "1.4.0")), "frame", AnErrorRaisedByTheEngine());

        var report = TheReportIn(written);
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("modThatRaisedIt").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(report.GetProperty("modsInTheStack").GetArrayLength(), Is.Zero);
        });
    }

    [Test]
    public void Write_ForAnErrorWhoseStackPassesThroughTwoMods_NamesTheOneItWasRaisedIn_AndKeepsBoth()
    {
        var raisedIt = AModLoadedAsAPacksCodeIs("pack jams");
        var calledIt = AModLoadedAsAPacksCodeIs("pack calls");
        var jammed = Assert.Throws<InvalidOperationException>(() => OneModsCodeCalls(calledIt, raisedIt))!;

        var written = AReportWriter().Write(
            ARunWith(AMod(raisedIt, "jams", "1.0.0"), AMod(calledIt, "calls", "2.0.0")), "frame", jammed);

        var report = TheReportIn(written);
        var stack = report.GetProperty("modsInTheStack");
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("modThatRaisedIt").GetProperty("id").GetString(), Is.EqualTo("jams"));
            Assert.That(stack.GetArrayLength(), Is.EqualTo(2));
            Assert.That(stack[0].GetProperty("id").GetString(), Is.EqualTo("jams"));
            Assert.That(stack[1].GetProperty("id").GetString(), Is.EqualTo("calls"));
        });
    }

    // The error a run reports is often not the one a mod raised: the engine hands a failure on wrapped in
    // what it was doing, and the mod's own frames are in the error inside that one.
    [Test]
    public void Write_ForAnErrorWithAModsOwnErrorInsideIt_NamesTheModTheInnerOneWasRaisedIn()
    {
        var code = AModLoadedAsAPacksCodeIs("pack testthrows");
        using var worlds = new AWorldToRun();
        var world = worlds.Build(TheJammingModuleOf(code));
        var jammed = Assert.Throws<InvalidOperationException>(world.Advance)!;

        var written = AReportWriter().Write(
            ARunWith(AMod(code, "testthrows", "1.4.0")),
            "simulation",
            new InvalidOperationException("the tick would not finish", jammed));

        var raised = TheReportIn(written).GetProperty("modThatRaisedIt");
        Assert.That(raised.GetProperty("id").GetString(), Is.EqualTo("testthrows"));
    }

    [Test]
    public void Write_ForAModThatAddsItsOwnLinesThroughItsModule_HoldsThemAgainstThatMod()
    {
        var code = AModLoadedAsAPacksCodeIs("pack testthrows");
        var module = TheJammingModuleOf(code);

        var written = AReportWriter().Write(
            ARunWith(AMod(code, "testthrows", "1.4.0") with { ReportLines = module.WriteCrashReportLines }),
            "frame",
            AnErrorRaisedByTheEngine());

        var lines = TheModLinesIn(TheReportIn(written));
        Assert.Multiple(() =>
        {
            Assert.That(lines.GetArrayLength(), Is.EqualTo(1));
            Assert.That(lines[0].GetProperty("id").GetString(), Is.EqualTo("testthrows"));
            Assert.That(lines[0].GetProperty("module").GetString(), Is.EqualTo("testthrows:jamming-till"));
            Assert.That(lines[0].GetProperty("lines").GetString(), Does.Contain(WhatTheTillSays));
            Assert.That(lines[0].GetProperty("cut").GetInt32(), Is.Zero);
            Assert.That(lines[0].GetProperty("notWritten").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Write_ForAModThatAddsNoLines_HoldsNoneForIt()
    {
        var written = AReportWriter().Write(
            ARunWith(AModWhoseLines(_ => { })), "frame", AnErrorRaisedByTheEngine());

        Assert.That(TheModLinesIn(TheReportIn(written)).GetArrayLength(), Is.Zero);
    }

    [Test]
    public void Write_ForAModWritingMoreThanAReportHoldsOfOne_KeepsTheBoundAndSaysWhatWasCut()
    {
        var far = new string('x', ModsOwnLines.CharactersFromAMod * 2);

        var written = AReportWriter().Write(
            ARunWith(AModWhoseLines(lines => lines.Write(far))), "frame", AnErrorRaisedByTheEngine());

        var lines = TheModLinesIn(TheReportIn(written))[0];
        Assert.Multiple(() =>
        {
            Assert.That(lines.GetProperty("lines").GetString(), Has.Length.EqualTo(ModsOwnLines.CharactersFromAMod));
            Assert.That(lines.GetProperty("cut").GetInt32(), Is.EqualTo(ModsOwnLines.CharactersFromAMod));
        });
    }

    [Test]
    public void Write_ForAModWhoseLinesNeverCome_SaysSoAndStillHoldsEverythingElse()
    {
        var limit = ReportTimeLimit.Default with { ModLines = TimeSpan.FromMilliseconds(50) };

        var written = AReportWriter(limit).Write(
            ARunWith(AModWhoseLines(_ => ALineThatNeverComes.Wait())),
            "frame",
            AnErrorRaisedByTheEngine());

        var report = TheReportIn(written);
        Assert.Multiple(() =>
        {
            Assert.That(
                TheModLinesIn(report)[0].GetProperty("notWritten").GetString(),
                Is.EqualTo(CrashReport.TookTooLong));
            Assert.That(report.GetProperty("error").GetProperty("message").GetString(), Is.Not.Empty);
        });
    }

    [Test]
    public void Write_ForAModWhoseLinesThrow_RecordsItAgainstThatModAndWritesTheNextModsLines()
    {
        var throws = AModWhoseLines(_ => throw new InvalidOperationException("the till has no paper"));
        var writes = AModWhoseLines(lines => lines.Write(WhatTheTillSays)) with
        {
            Pack = new VersionedId("after", "1.0.0"),
        };

        var written = AReportWriter().Write(
            ARunWith(throws, writes), "frame", AnErrorRaisedByTheEngine());

        var report = TheReportIn(written);
        var lines = TheModLinesIn(report);
        Assert.Multiple(() =>
        {
            Assert.That(lines[0].GetProperty("notWritten").GetString(), Is.EqualTo("the till has no paper"));
            Assert.That(lines[1].GetProperty("id").GetString(), Is.EqualTo("after"));
            Assert.That(lines[1].GetProperty("lines").GetString(), Is.EqualTo(WhatTheTillSays));
            Assert.That(report.GetProperty("error").GetProperty("message").GetString(), Is.Not.Empty);
        });
    }

    /// <summary>
    /// The stand-in mod's assembly, loaded from its file into a context of its own, which is how a pack's
    /// code reaches a run (<c>Economicon.Mods.PackAssemblies</c>). Nothing in these tests is built against
    /// it, so the default context never has it and a type of it is only ever reached by name.
    /// </summary>
    private static Assembly AModLoadedAsAPacksCodeIs(string context) =>
        new AssemblyLoadContext(context).LoadFromAssemblyPath(
            Path.Combine(AppContext.BaseDirectory, "mods", "TestMod.Throws.dll"));

    private static IModule TheJammingModuleOf(Assembly code) =>
        (IModule)Activator.CreateInstance(code.GetType(TheJammingModule, throwOnError: true)!)!;

    // One mod's code calling another's, so that the stack holds two mods with the throw in the deeper one.
    private static void OneModsCodeCalls(Assembly calls, Assembly raises)
    {
        var jam = (Action)Delegate.CreateDelegate(
            typeof(Action), TheCodeOf(raises).GetMethod("Now")!);
        var through = (Action<Action>)Delegate.CreateDelegate(
            typeof(Action<Action>), TheCodeOf(calls).GetMethod("Through")!);
        through(jam);
    }

    private static Type TheCodeOf(Assembly code) => code.GetType(TheModsOwnCode, throwOnError: true)!;

    private static ModInTheRun AMod(Assembly code, string pack, string version) =>
        new(new VersionedId(pack, version), "testthrows:jamming-till", TheCodeOf(code));

    // A mod whose lines are the test's own code: the bounds and the failures of a mod's lines are about what
    // the writing does, not about where the mod was loaded from.
    private static ModInTheRun AModWhoseLines(Action<TextWriter> lines) =>
        new(new VersionedId("tilly", "1.0.0"), "tilly:till", typeof(ModsInAReportTests)) { ReportLines = lines };

    private static CrashedRun ARunWith(params ModInTheRun[] mods) =>
        new(new CrashFacts()) { Mods = [.. mods] };

    private CrashReport AReportWriter(ReportTimeLimit? limit = null) =>
        new(_reports, TimeProvider.System, () => 0, recentLog: null, limit ?? ReportTimeLimit.Default);

    private static JsonElement TheReportIn(string folder) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, CrashReport.FileName))).RootElement;

    private static JsonElement TheModLinesIn(JsonElement report) => report.GetProperty("modLines");

    // A real stack trace of the engine's own frames: an exception that was never thrown has none at all.
    private static InvalidOperationException AnErrorRaisedByTheEngine()
    {
        try
        {
            throw new InvalidOperationException("the till jammed");
        }
        catch (InvalidOperationException caught)
        {
            return caught;
        }
    }
}
