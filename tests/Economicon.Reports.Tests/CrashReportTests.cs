// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// What a crash report holds: the error with the errors inside it, the kind of thread it was raised on and
/// the tick the simulation had reached. Each report gets a folder of its own, so a second crash - of this
/// process or another - never writes over the first one's evidence.
/// </summary>
public class CrashReportTests
{
    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-crash-report-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    [Test]
    public void Write_NamesTheThreadTheErrorWasRaisedOn_AndTheTickTheSimulationHadReached()
    {
        var written = CrashReport.Write(
            _reports, TimeProvider.System, "job worker", tick: 1309, new InvalidOperationException("the till jammed"));

        var report = TheReportIn(written);
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("thread").GetString(), Is.EqualTo("job worker"));
            Assert.That(report.GetProperty("tick").GetInt64(), Is.EqualTo(1309));
        });
    }

    [Test]
    public void Write_HoldsTheErrorsTypeMessageAndStack()
    {
        var thrown = ErrorThrownAndCaught(new InvalidOperationException("the till jammed"));

        var written = CrashReport.Write(_reports, TimeProvider.System, "frame", tick: 0, thrown);

        var error = TheReportIn(written).GetProperty("error");
        Assert.Multiple(() =>
        {
            Assert.That(error.GetProperty("type").GetString(), Is.EqualTo("System.InvalidOperationException"));
            Assert.That(error.GetProperty("message").GetString(), Is.EqualTo("the till jammed"));
            Assert.That(error.GetProperty("stack").GetString(), Does.Contain(nameof(ErrorThrownAndCaught)));
        });
    }

    [Test]
    public void Write_ForAnErrorWithAnErrorInside_HoldsBoth()
    {
        var inside = new InvalidOperationException("the till jammed");
        var error = new InvalidOperationException("the shop could not open", inside);

        var written = CrashReport.Write(_reports, TimeProvider.System, "simulation", tick: 4, error);

        var inner = TheReportIn(written).GetProperty("error").GetProperty("inner");
        Assert.Multiple(() =>
        {
            Assert.That(inner.GetArrayLength(), Is.EqualTo(1));
            Assert.That(inner[0].GetProperty("message").GetString(), Is.EqualTo("the till jammed"));
        });
    }

    // A faulted task hands its failures over as one AggregateException, so a report that followed
    // InnerException alone would hold the first of them and lose the rest.
    [Test]
    public void Write_ForSeveralErrorsInsideOne_HoldsEveryOneOfThem()
    {
        var error = new AggregateException(
            new InvalidOperationException("the till jammed"), new InvalidOperationException("the door stuck"));

        var written = CrashReport.Write(_reports, TimeProvider.System, "background task", tick: 4, error);

        var inner = TheReportIn(written).GetProperty("error").GetProperty("inner");
        Assert.Multiple(() =>
        {
            Assert.That(inner.GetArrayLength(), Is.EqualTo(2));
            Assert.That(inner[0].GetProperty("message").GetString(), Is.EqualTo("the till jammed"));
            Assert.That(inner[1].GetProperty("message").GetString(), Is.EqualTo("the door stuck"));
        });
    }

    // Without a limit a chain of errors that refer to each other would be written until the report ran out of
    // disk; what is left out is counted, so a reader is never told the chain ended where it did not.
    [Test]
    public void Write_ForAChainOfErrorsDeeperThanTheLimit_StopsAtTheLimitAndCountsWhatIsLeftOut()
    {
        var error = ErrorsNestedToADepthOf(CrashReport.InnerErrorDepth + 2);

        var written = CrashReport.Write(_reports, TimeProvider.System, "frame", tick: 0, error);

        var deepest = TheReportIn(written).GetProperty("error");
        for (var level = 0; level < CrashReport.InnerErrorDepth; level++)
        {
            deepest = deepest.GetProperty("inner")[0];
        }

        Assert.Multiple(() =>
        {
            Assert.That(deepest.TryGetProperty("inner", out _), Is.False);
            Assert.That(deepest.GetProperty("innerErrorsNotWritten").GetInt32(), Is.EqualTo(1));
        });
    }

    [Test]
    public void Write_Twice_LeavesTwoReportsAndWritesOverNeither()
    {
        var first = CrashReport.Write(_reports, TimeProvider.System, "frame", 1, new InvalidOperationException("one"));
        var second = CrashReport.Write(_reports, TimeProvider.System, "frame", 2, new InvalidOperationException("two"));

        Assert.Multiple(() =>
        {
            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(TheReportIn(first).GetProperty("tick").GetInt64(), Is.EqualTo(1));
            Assert.That(TheReportIn(second).GetProperty("tick").GetInt64(), Is.EqualTo(2));
        });
    }

    [Test]
    public void Write_ToAReportsFolderThatIsNotThereYet_MakesIt()
    {
        var folder = Path.Combine(_reports, "reports", "crashes");

        var written = CrashReport.Write(folder, TimeProvider.System, "frame", 0, new InvalidOperationException("one"));

        Assert.That(written, Does.StartWith(folder));
    }

    private static JsonElement TheReportIn(string folder) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, CrashReport.FileName))).RootElement;

    // A real stack trace: an exception that was never thrown has none at all.
    private static InvalidOperationException ErrorThrownAndCaught(InvalidOperationException error)
    {
        try
        {
            throw error;
        }
        catch (InvalidOperationException caught)
        {
            return caught;
        }
    }

    private static InvalidOperationException ErrorsNestedToADepthOf(int depth)
    {
        var error = new InvalidOperationException("the deepest");
        for (var level = 0; level < depth; level++)
        {
            error = new InvalidOperationException(FormattableString.Invariant($"level {level}"), error);
        }

        return error;
    }
}
