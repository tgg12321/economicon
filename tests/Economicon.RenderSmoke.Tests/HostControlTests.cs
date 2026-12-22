// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Economicon.Session;
using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

// The method tests run a real host, and SDL's state is process-wide: one App may exist at a time, so this
// fixture never runs beside another.
[NonParallelizable]
public sealed class HostControlTests
{
    private static readonly string[] TheNamesAHostAnswers =
        ["world:tick", "world:pause", "world:resume", "world:step", "world:run-to", "world:state-hash", "host:stop"];

    private string _folder = null!;

    [SetUp]
    public void MakeARunFolder() =>
        _folder = Path.Combine(Path.GetTempPath(), "econ-host-control-" + Path.GetRandomFileName());

    [TearDown]
    public void RemoveTheRunFolder()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void AskedFor_WithNoRunFolderNamed_CreatesNoServeAtAll()
    {
        var control = HostControl.AskedFor(null, [], TextWriter.Null);

        Assert.Multiple(() =>
        {
            // No server means no listener, no token and no thread accepting clients: there is nothing to own
            // them. The folder a serve would have used is not even created, so no client can find this host.
            Assert.That(control, Is.Null);
            Assert.That(Directory.Exists(_folder), Is.False);
        });
    }

    [Test]
    public void AskedFor_WithARunFolderNamed_SaysWhereTheHostIsReachedAndWithWhatToken()
    {
        using var control = HostControl.AskedFor(_folder, [], TextWriter.Null);

        var published = ConnectionFile.ReadFrom(_folder);
        Assert.Multiple(() =>
        {
            Assert.That(published?.Endpoint, Is.EqualTo(control!.Endpoint));
            Assert.That(published?.RunId, Is.EqualTo(Path.GetFileName(_folder)));
            Assert.That(published?.Token, Has.Length.EqualTo(43));
        });
    }

    [Test]
    public void AskedFor_WhenTheHostCloses_WithdrawsWhereItWasReached()
    {
        using (HostControl.AskedFor(_folder, [], TextWriter.Null))
        {
            Assert.That(ConnectionFile.ReadFrom(_folder), Is.Not.Null);
        }

        Assert.That(Directory.GetFiles(_folder), Is.Empty);
    }

    [Test]
    public void MethodsFor_NamesOnlyWhatTheShippedClientAlreadyAsksFor()
    {
        using var run = new HostedRun();

        Assert.That(
            HostControl.MethodsFor(run.Ticks, run.Host.RequestStop).Select(method => method.Name),
            Is.EqualTo(TheNamesAHostAnswers));
    }

    [Test]
    public void MethodsFor_Tick_AnswersTheTickAndTheFramesTheHostHasDrawn()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();
        var frames = run.Ticks.FramesDrawn;

        Assert.That(
            Answer(run, "world:tick"),
            Is.EqualTo($$"""{"tick":{{paused}},"framesDrawn":{{frames}}}"""));
    }

    [Test]
    public void MethodsFor_Pause_HoldsTheRunAndNamesTheBoundary()
    {
        using var run = new HostedRun();

        var answer = Answer(run, "world:pause");

        Assert.That(answer, Is.EqualTo($$"""{"tick":{{run.Ticks.Tick}},"paused":true}"""));
    }

    [Test]
    public void MethodsFor_Resume_LetsTheRunGoOnAndSaysSo()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();

        Assert.That(Answer(run, "world:resume"), Is.EqualTo($$"""{"tick":{{paused}},"paused":false}"""));
    }

    [Test]
    public void MethodsFor_Step_RunsOneTickAndStaysPaused()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();

        Assert.That(Answer(run, "world:step"), Is.EqualTo($$"""{"tick":{{paused + 1}},"paused":true}"""));
    }

    [Test]
    public void MethodsFor_RunTo_RunsOnToTheTickItWasGiven()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();

        var answer = Answer(run, "world:run-to", $$"""{"tick":{{paused + 5}}}""");

        Assert.That(answer, Is.EqualTo($$"""{"tick":{{paused + 5}},"paused":true}"""));
    }

    [Test]
    public void MethodsFor_RunTo_WithNoTickAsked_IsRefused()
    {
        using var run = new HostedRun();
        run.Ticks.Pause();

        Assert.That(
            Assert.Throws<InvalidOperationException>(() => Answer(run, "world:run-to"))!.Message,
            Does.Contain("tick"));
    }

    [Test]
    public void MethodsFor_StateHash_AnswersTheHashAndTheTickItWasTakenAt()
    {
        using var run = new HostedRun();
        var paused = run.Ticks.Pause();
        var (_, hash) = run.Ticks.StateHash();

        Assert.That(
            Answer(run, "world:state-hash"),
            Is.EqualTo($$"""{"tick":{{paused}},"stateHash":"{{hash:x16}}"}"""));
    }

    [Test]
    public void MethodsFor_Stop_EndsTheHostAndSaysSo()
    {
        using var run = new HostedRun();

        var answer = Answer(run, "host:stop");

        Assert.Multiple(() =>
        {
            Assert.That(run.Host.StopRequested, Is.True);
            Assert.That(answer, Is.EqualTo("""{"stopping":true}"""));
        });
    }

    private static string Answer(HostedRun run, string name, string? arguments = null)
    {
        var method = HostControl.MethodsFor(run.Ticks, run.Host.RequestStop).Single(m => string.Equals(m.Name, name, StringComparison.Ordinal)).Method;
        var request = new ControlRequest(
            name, default, arguments is null ? default : Encoding.UTF8.GetBytes(arguments));
        var written = new ArrayBufferWriter<byte>();
        using (var result = new Utf8JsonWriter(written))
        {
            method(request, result);
        }

        return Encoding.UTF8.GetString(written.WrittenSpan);
    }
}
