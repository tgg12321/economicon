// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core.Jobs;
using Economicon.Net;
using Economicon.Session;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>Failures and disconnected clients leave a served world bounded and stopped at its failure.</summary>
public class ServedFailureTests
{
    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;
    private JobScheduler _jobs = null!;
    private StringWriter _error = null!;
    private ScenarioRun _run = null!;
    private ServedWorld _served = null!;
    private Thread _thread = null!;

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
        _jobs = new JobScheduler(threadCount: 1);
        _error = new StringWriter();
    }

    [TearDown]
    public void StopTheServe()
    {
        using (var client = ControlCaller.ConnectTo(_run.Folder.Path))
        {
            _ = client.Call("host:stop");
        }

        Assert.That(_thread.Join(Serving.Patience), Is.True);
        _served.Dispose();
        _run.Dispose();
        _jobs.Dispose();
        _error.Dispose();
        _scenarios.Dispose();
        _runs.Dispose();
    }

    [TestCase("world:step", null)]
    [TestCase("world:run-to", "{\"tick\":2}")]
    [TestCase("world:run-to", "{\"tick\":0}")]
    public void Advance_AfterATickFailed_RefusesWithTheOriginalError(string method, string? arguments)
    {
        StartServing("failmod:mod", new ModuleCatalog(() => new DiagModule(), () => new ThrowingModule(failsAt: 0)));
        using var client = ControlCaller.ConnectTo(_run.Folder.Path);

        var first = ErrorIn(client.Call("world:step"));
        var retry = ErrorIn(client.Call(method, arguments: arguments));

        Assert.Multiple(() =>
        {
            Assert.That(first, Does.Contain(ThrowingModule.Said));
            Assert.That(retry, Is.EqualTo(first));
            Assert.That(_run.Errors, Has.Count.EqualTo(1), "a retry must not advance the faulted world");
        });
    }

    [Test]
    public void Tick_BeforeAndAfterATickFails_ReportsTheWorldsFault()
    {
        StartServing("failmod:mod", new ModuleCatalog(() => new DiagModule(), () => new ThrowingModule(failsAt: 0)));
        using var client = ControlCaller.ConnectTo(_run.Folder.Path);
        using var healthy = JsonDocument.Parse(client.Call("world:tick"));
        Assert.That(healthy.RootElement.GetProperty("result").TryGetProperty("fault", out _), Is.False);

        _ = ErrorIn(client.Call("world:step"));
        using var failed = JsonDocument.Parse(client.Call("world:tick"));
        var status = failed.RootElement.GetProperty("result");
        Assert.That(status.GetProperty("tick").GetInt64(), Is.EqualTo(_run.World.Tick));
        var fault = status.GetProperty("fault");
        Assert.Multiple(() =>
        {
            Assert.That(fault.GetProperty("tick").GetInt64(), Is.EqualTo(0));
            Assert.That(fault.GetProperty("module").GetString(), Is.EqualTo("failmod:mod"));
            Assert.That(fault.GetProperty("errorType").GetString(), Is.EqualTo("System.InvalidOperationException"));
            Assert.That(fault.GetProperty("errorMessage").GetString(), Is.EqualTo("the workshop caught fire"));
            Assert.That(fault.GetProperty("source").GetString(), Is.Not.Empty);
        });
    }

    [Test]
    public void Step_WhenARuleBreaks_ReportsTheRuleModuleTickAndMessage()
    {
        StartServing("testmod:mod", new ModuleCatalog(() => new DiagModule(), () => new WorkshopModule { Capacity = 0 }), "2.1.0");
        using var client = ControlCaller.ConnectTo(_run.Folder.Path);

        var error = ErrorIn(client.Call("world:step"));

        Assert.That(error, Does.Contain("testmod:within-capacity").And.Contain("testmod:mod")
            .And.Contain("tick 0").And.Contain("room for"));
    }

    [Test]
    public void ClientCount_AfterAClientDisconnects_ReturnsToZero()
    {
        StartServing("failmod:mod", new ModuleCatalog(() => new DiagModule(), () => new ThrowingModule(failsAt: int.MaxValue)));
        using (var client = ControlCaller.ConnectTo(_run.Folder.Path))
        {
            Assert.That(SpinWait.SpinUntil(() => _served.ClientCount == 1, Serving.Patience), Is.True);
        }

        Assert.That(SpinWait.SpinUntil(() => _served.ClientCount == 0, Serving.Patience), Is.True);
    }

    private void StartServing(string module, ModuleCatalog catalog, string version = "1.0.0")
    {
        _run = ScenarioRun.Start(
            ScenarioFile.ReadFrom(_scenarios.Write(Scenario(module, version))), catalog,
            RunFolder.New(_runs.Path, TimeProvider.System), TimeProvider.System, _jobs,
            writesTrace: false, capturesHitches: false);
        _served = new ServedWorld(_run, _error, listener: ControlListener.StartOnLoopback());
        _thread = new Thread(_served.Serve) { IsBackground = true };
        _thread.Start();
        Assert.That(SpinWait.SpinUntil(() => File.Exists(_run.Folder.PathOf(ConnectionFile.Name)), Serving.Patience), Is.True);
    }

    private static string ErrorIn(string response)
    {
        using var answer = JsonDocument.Parse(response);
        return answer.RootElement.GetProperty("error").GetProperty("message").GetString()!;
    }

    private static string Scenario(string module, string version = "1.0.0") => $$"""
        {
          "formatVersion": 2,
          "name": "test:served-failure",
          "modules": [
            { "id": "diag:load", "version": "1.0.0" },
            { "id": "{{module}}", "version": "{{version}}" }
          ],
          "seed": 7,
          "ticks": 3,
          "settings": { "checkInterval": 1 }
        }
        """;
}
