// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The committed baseline file: one entry per machine and scenario, read back by a later run. The tests parse
/// the file themselves, so the format is held by a test and not by a golden file.
/// </summary>
public class BaselineFileTests
{
    private const string FileName = "baselines.jsonl";

    private static readonly Machine ThisPc = new("AMD Ryzen 9 9950X3D 16-Core Processor", "x64", "windows", 32);
    private static readonly Machine ARunner = new("AMD EPYC 7763 64-Core Processor", "x64", "linux", 4);

    private static readonly ScenarioBaseline DiagLoad = new(54_600, 139_500, 532_000);

    // A drawn scene whose identity holds more than its name: the two shape lines below differ in the one
    // fact a command line can change without the name changing, which is the queue depth.
    private const string FrameLoad = "presentation:frame-load";
    private const string TwoInFlight = "direct3d12, 2560x1440, 2 frames in flight, frame completion intervals";
    private const string OneInFlight = "direct3d12, 2560x1440, 1 frame in flight, frame completion intervals";

    [Test]
    public void Record_ABaselineForAMachineAndScenario_ReadsItBackEqual()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baseline = new ScenarioBaseline(54_600, 139_500, 532_000);

        BaselineFile.ReadFrom(path).Record(ThisPc, "economicon:diag-load", baseline);

        Assert.That(BaselineFile.ReadFrom(path).Of(ThisPc, "economicon:diag-load"), Is.EqualTo(baseline));
    }

    // A baseline is never re-recorded by an agent (goal.md): the owner re-records by removing the stored
    // entry and recording again, so no call writes over one.
    [Test]
    public void Record_AnEntryThatIsAlreadyStored_ThrowsNamingTheMachineAndScenarioAndChangesNoByte()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(ThisPc, "economicon:diag-load", new ScenarioBaseline(54_600, 139_500, 532_000));
        var asRecorded = File.ReadAllBytes(path);

        var refused = Assert.Throws<InvalidOperationException>(() =>
            BaselineFile.ReadFrom(path).Record(ThisPc, "economicon:diag-load", new ScenarioBaseline(1, 2, 3)));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain("economicon:diag-load").And.Contains(ThisPc.ToString()));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(asRecorded));
        });
    }

    // A file that cannot be written is told the same way as one that cannot be read: what could not be done
    // and to which file, never a stack trace out of econ bench (work/m1-measurement/progress.md, T22).
    [Test]
    public void Record_IntoAFileSomethingElseHoldsOpen_ThrowsNamingTheFile()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        using var held = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);

        var refused = Assert.Throws<InvalidOperationException>(
            () => baselines.Record(ThisPc, "economicon:diag-load", DiagLoad));

        Assert.That(refused!.Message, Does.StartWith($"Cannot write '{path}'"));
    }

    // Two entries for one machine and scenario would make the stored baseline whichever line came first.
    [Test]
    public void ReadFrom_AFileHoldingTwoEntriesForOneMachineAndScenario_ThrowsNamingTheFile()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(ThisPc, "economicon:diag-load", new ScenarioBaseline(54_600, 139_500, 532_000));
        var entry = File.ReadAllText(path);
        File.WriteAllText(path, entry + entry);

        var unreadable = Assert.Throws<InvalidOperationException>(() => BaselineFile.ReadFrom(path));

        Assert.That(unreadable!.Message, Does.Contain(path).And.Contains("economicon:diag-load"));
    }

    [Test]
    public void Record_ABaselineForAMachineAndScenario_WritesOneLineHoldingTheMachineTheScenarioAndTheThreeTimes()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);

        BaselineFile.ReadFrom(path).Record(ThisPc, "economicon:diag-load", DiagLoad);

        var lines = File.ReadAllLines(path);
        Assert.That(lines, Has.Length.EqualTo(1));
        using var entry = JsonDocument.Parse(lines[0]);
        var fields = entry.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(fields.GetProperty("scenario").GetString(), Is.EqualTo("economicon:diag-load"));
            Assert.That(fields.GetProperty("cpu").GetString(), Is.EqualTo(ThisPc.Cpu));
            Assert.That(fields.GetProperty("architecture").GetString(), Is.EqualTo("x64"));
            Assert.That(fields.GetProperty("os").GetString(), Is.EqualTo("windows"));
            Assert.That(fields.GetProperty("logicalProcessors").GetInt32(), Is.EqualTo(32));
            Assert.That(fields.GetProperty("medianNanoseconds").GetInt64(), Is.EqualTo(54_600));
            Assert.That(fields.GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(139_500));
            Assert.That(fields.GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(532_000));
        });
    }

    [Test]
    public void Of_AMachineOrScenarioWithNoEntry_IsNone()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(ThisPc, "economicon:diag-load", DiagLoad);

        var stored = BaselineFile.ReadFrom(path);

        Assert.Multiple(() =>
        {
            Assert.That(stored.Of(ARunner, "economicon:diag-load"), Is.Null);
            Assert.That(stored.Of(ThisPc, "testmod:workshop"), Is.Null);
            Assert.That(stored.Of(ThisPc with { LogicalProcessors = 16 }, "economicon:diag-load"), Is.Null);
        });
    }

    [Test]
    public void ReadFrom_NoFileYet_HasNoBaselineAndTakesTheFirstOne()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);

        var stored = BaselineFile.ReadFrom(path);

        Assert.That(stored.Of(ThisPc, "economicon:diag-load"), Is.Null);
        stored.Record(ThisPc, "economicon:diag-load", DiagLoad);
        Assert.That(BaselineFile.ReadFrom(path).Of(ThisPc, "economicon:diag-load"), Is.EqualTo(DiagLoad));
    }

    [Test]
    public void Record_ANewEntry_LeavesEveryOtherEntryAsItWas()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var workshop = new ScenarioBaseline(800, 1_900, 4_100);
        var onARunner = new ScenarioBaseline(91_200, 240_000, 980_000);
        var stored = BaselineFile.ReadFrom(path);
        stored.Record(ThisPc, "economicon:diag-load", DiagLoad);
        stored.Record(ARunner, "economicon:diag-load", onARunner);

        BaselineFile.ReadFrom(path).Record(ThisPc, "testmod:workshop", workshop);

        var afterwards = BaselineFile.ReadFrom(path);
        Assert.Multiple(() =>
        {
            Assert.That(afterwards.Of(ThisPc, "economicon:diag-load"), Is.EqualTo(DiagLoad));
            Assert.That(afterwards.Of(ARunner, "economicon:diag-load"), Is.EqualTo(onARunner));
            Assert.That(afterwards.Of(ThisPc, "testmod:workshop"), Is.EqualTo(workshop));
        });
    }

    // The file is committed: the same entries are the same bytes, so a recorded baseline is one added line in
    // the diff and a re-written file is no diff at all.
    [Test]
    public void Record_TheSameEntriesInEitherOrder_WritesTheSameBytesWithLineFeedEnds()
    {
        using var folder = BaselinesFolder.Create();
        var oneOrder = folder.FilePath("one-order.jsonl");
        var theOther = folder.FilePath("the-other-order.jsonl");
        var workshop = new ScenarioBaseline(800, 1_900, 4_100);

        var first = BaselineFile.ReadFrom(oneOrder);
        first.Record(ThisPc, "testmod:workshop", workshop);
        first.Record(ARunner, "economicon:diag-load", DiagLoad);
        var second = BaselineFile.ReadFrom(theOther);
        second.Record(ARunner, "economicon:diag-load", DiagLoad);
        second.Record(ThisPc, "testmod:workshop", workshop);

        var bytes = File.ReadAllBytes(oneOrder);
        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(theOther), Is.EqualTo(bytes));
            Assert.That(Encoding.UTF8.GetString(bytes), Does.EndWith("}\n").And.Not.Contains("\r"));
        });
    }

    // Nothing says a CPU model holds no tab: CpuModel takes the spaces out of what the processor reported and
    // leaves the rest, so the format has to carry whatever came back.
    [Test]
    public void Record_ACpuModelHoldingATab_ReadsItBackUnchanged()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var odd = new Machine("Imaginary\tTabbed Processor", "arm64", "macos", 8);

        BaselineFile.ReadFrom(path).Record(odd, "economicon:diag-load", DiagLoad);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllLines(path), Has.Length.EqualTo(1));
            Assert.That(BaselineFile.ReadFrom(path).Of(odd, "economicon:diag-load"), Is.EqualTo(DiagLoad));
        });
    }

    // A file that cannot be read is an error naming the file, never an empty set of baselines: an empty set
    // would read as "no baseline yet" and let a recording write over the entries the file still holds.
    [TestCase("not json at all", TestName = "ReadFrom_ALineThatIsNotJson_ThrowsNamingTheFile")]
    [TestCase("[1,2,3]", TestName = "ReadFrom_ALineThatIsNotAnObject_ThrowsNamingTheFile")]
    [TestCase("{}", TestName = "ReadFrom_ALineWithoutTheFields_ThrowsNamingTheFile")]
    [TestCase(
        "{\"scenario\":\"economicon:diag-load\",\"cpu\":\"A Processor\",\"architecture\":\"x64\","
        + "\"os\":\"windows\",\"logicalProcessors\":32,\"percentile99Nanoseconds\":139500,"
        + "\"maximumNanoseconds\":532000}",
        TestName = "ReadFrom_AnEntryMissingATime_ThrowsNamingTheFile")]
    [TestCase(
        "{\"scenario\":\"economicon:diag-load\",\"cpu\":\"\",\"architecture\":\"x64\","
        + "\"os\":\"windows\",\"logicalProcessors\":32,\"medianNanoseconds\":54600,"
        + "\"percentile99Nanoseconds\":139500,\"maximumNanoseconds\":532000}",
        TestName = "ReadFrom_AnEntryWithoutACpuModel_ThrowsNamingTheFile")]
    [TestCase(
        "{\"scenario\":\"economicon:diag-load\",\"cpu\":\"A Processor\",\"architecture\":\"x64\","
        + "\"os\":\"windows\",\"logicalProcessors\":0,\"medianNanoseconds\":54600,"
        + "\"percentile99Nanoseconds\":139500,\"maximumNanoseconds\":532000}",
        TestName = "ReadFrom_AnEntryOnAMachineWithNoProcessor_ThrowsNamingTheFile")]
    [TestCase(
        "{\"scenario\":\"economicon:diag-load\",\"cpu\":\"A Processor\",\"architecture\":\"x64\","
        + "\"os\":\"windows\",\"logicalProcessors\":32,\"medianNanoseconds\":-1,"
        + "\"percentile99Nanoseconds\":139500,\"maximumNanoseconds\":532000}",
        TestName = "ReadFrom_AnEntryWithATimeBelowZero_ThrowsNamingTheFile")]
    public void ReadFrom_AFileThatIsNotTheFormat_ThrowsNamingTheFileAndTheLine(string line)
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var good = BaselineFile.ReadFrom(path);
        good.Record(ARunner, "economicon:diag-load", DiagLoad);
        File.AppendAllText(path, line + "\n");

        var unreadable = Assert.Throws<InvalidOperationException>(() => BaselineFile.ReadFrom(path));

        Assert.That(unreadable!.Message, Does.Contain(path).And.Contains("line 2"));
    }

    // The shape a run was measured under is part of the identity a baseline is stored under: two runs of one
    // scenario on one machine that drew on different GPU backends, at different sizes or with different
    // queue depths did not measure the same work, so each keeps a baseline of its own
    // (work/m4-frame-bench/goal.md, "a workload or metric that is not comparable must be named distinctly").
    [Test]
    public void Record_TwoShapesOfOneScenarioAndMachine_KeepsBothAndReadsEachBackUnderItsOwnShape()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var deep = new ScenarioBaseline(1_000, 2_000, 3_000);
        var shallow = new ScenarioBaseline(4_000, 5_000, 6_000);
        var stored = BaselineFile.ReadFrom(path);

        stored.Record(ThisPc, FrameLoad, deep, TwoInFlight);
        stored.Record(ThisPc, FrameLoad, shallow, OneInFlight);

        var afterwards = BaselineFile.ReadFrom(path);
        Assert.Multiple(() =>
        {
            Assert.That(afterwards.Of(ThisPc, FrameLoad, TwoInFlight), Is.EqualTo(deep));
            Assert.That(afterwards.Of(ThisPc, FrameLoad, OneInFlight), Is.EqualTo(shallow));
        });
    }

    // The identity, shape and all, is never written over: a second run under the same shape is refused in the
    // same words a second run under the same name is, and names the shape so a reader sees which entry is in
    // the way.
    [Test]
    public void Record_TheSameScenarioMachineAndShapeTwice_ThrowsNamingTheShapeAndChangesNoByte()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(ThisPc, FrameLoad, DiagLoad, TwoInFlight);
        var asRecorded = File.ReadAllBytes(path);

        var refused = Assert.Throws<InvalidOperationException>(() =>
            BaselineFile.ReadFrom(path).Record(ThisPc, FrameLoad, new ScenarioBaseline(1, 2, 3), TwoInFlight));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain(FrameLoad).And.Contains(TwoInFlight));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(asRecorded));
        });
    }

    // A run of unlike work reads as no baseline at all and never as the other shape's: the file says which
    // shapes it does hold, so whoever reads the run knows a first baseline is what it needs.
    [Test]
    public void Of_AScenarioStoredOnlyUnderAnotherShape_IsNoneAndTheOtherShapesAreNamed()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(ThisPc, FrameLoad, DiagLoad, TwoInFlight);

        var stored = BaselineFile.ReadFrom(path);

        Assert.Multiple(() =>
        {
            Assert.That(stored.Of(ThisPc, FrameLoad, OneInFlight), Is.Null);
            Assert.That(stored.StoredUnderOtherShapes(ThisPc, FrameLoad, OneInFlight), Is.EqualTo(new[] { TwoInFlight }));
            Assert.That(stored.StoredUnderOtherShapes(ThisPc, FrameLoad, TwoInFlight), Is.Empty);
            Assert.That(stored.StoredUnderOtherShapes(ARunner, FrameLoad, OneInFlight), Is.Empty);
        });
    }

    // An entry recorded without a shape is the identity every committed entry has: the field is absent from
    // its line altogether, so the 65 entries the repository holds are the same bytes they were.
    [Test]
    public void Record_WithAndWithoutAShape_WritesTheFieldOnlyForTheEntryThatHasOne()
    {
        using var folder = BaselinesFolder.Create();
        var withAShape = folder.FilePath("with-a-shape.jsonl");
        var without = folder.FilePath("without.jsonl");

        BaselineFile.ReadFrom(withAShape).Record(ThisPc, FrameLoad, DiagLoad, TwoInFlight);
        BaselineFile.ReadFrom(without).Record(ThisPc, FrameLoad, DiagLoad);

        using var shaped = JsonDocument.Parse(File.ReadAllLines(withAShape)[0]);
        using var plain = JsonDocument.Parse(File.ReadAllLines(without)[0]);
        Assert.Multiple(() =>
        {
            Assert.That(shaped.RootElement.GetProperty("measuredUnder").GetString(), Is.EqualTo(TwoInFlight));
            Assert.That(plain.RootElement.TryGetProperty("measuredUnder", out _), Is.False);
            Assert.That(BaselineFile.ReadFrom(without).Of(ThisPc, FrameLoad), Is.EqualTo(DiagLoad));
        });
    }

    // Two entries of one identity are a file that cannot be used, shape and all: which of the two a run would
    // be judged against is whichever line came first, which is no identity at all.
    [Test]
    public void ReadFrom_TwoEntriesForOneScenarioMachineAndShape_ThrowsNamingTheFileAndTheShape()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(ThisPc, FrameLoad, DiagLoad, TwoInFlight);
        File.AppendAllText(path, File.ReadAllLines(path)[0] + "\n");

        var unreadable = Assert.Throws<InvalidOperationException>(() => BaselineFile.ReadFrom(path));

        Assert.That(unreadable!.Message, Does.Contain(path).And.Contains(TwoInFlight));
    }

    // A shape that is there but empty is not "no shape": a file saying a run was measured under nothing would
    // match a scenario that declares no shape at all and let unlike work share one identity.
    [Test]
    public void ReadFrom_AnEntryWhoseShapeIsEmpty_ThrowsNamingTheFileAndTheLine()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(ARunner, "economicon:diag-load", DiagLoad);
        File.AppendAllText(
            path,
            "{\"scenario\":\"economicon:diag-load\",\"cpu\":\"A Processor\",\"architecture\":\"x64\","
            + "\"os\":\"windows\",\"logicalProcessors\":32,\"measuredUnder\":\"\","
            + "\"medianNanoseconds\":54600,\"percentile99Nanoseconds\":139500,\"maximumNanoseconds\":532000}\n");

        var unreadable = Assert.Throws<InvalidOperationException>(() => BaselineFile.ReadFrom(path));

        Assert.That(unreadable!.Message, Does.Contain(path).And.Contains("line 2"));
    }
}
