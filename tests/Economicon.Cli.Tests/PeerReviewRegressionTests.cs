// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

public class PeerReviewRegressionTests
{
    private const string Scenario = """
        {
          "formatVersion": 2,
          "name": "test:peer-rules",
          "modules": [
            { "id": "diag:load", "version": "1.0.0" },
            { "id": "testmod:mod", "version": "2.1.0" }
          ],
          "seed": 7,
          "ticks": 6,
          "settings": { "checkInterval": 2 }
        }
        """;

    [Test]
    public void AdvanceTick_PeersWithAnExplicitCheckInterval_ChecksAtThatInterval()
    {
        using var folder = ScenarioFolder.Create();
        using var jobs = new JobScheduler(1);
        var file = ScenarioFile.ReadFrom(folder.Write(Scenario));
        using var peers = ScenarioPeers.Start(
            file, Catalog(), TimeProvider.System, jobs, 2, 2, recordsCommands: false);

        Assert.That(peers.AdvanceTick(), Is.True);
        Assert.That(peers.AdvanceTick(), Is.True);
        Assert.That(peers.AdvanceTick(), Is.False, "tick 2 must check the workshop capacity");
    }

    [Test]
    public void Run_PeerBreaksAnInvariant_ExitsOneAndNamesThePeerAndRule()
    {
        using var folder = ScenarioFolder.Create();
        using var runs = RunsFolder.Create();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            ["run", folder.Write(Scenario), "--peers", "2", "--threads", "1", "--runs", runs.Path],
            output, error, TimeProvider.System, Catalog());

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(1), error.ToString());
            Assert.That(output.ToString(), Does.Contain("peer 0").And.Contain("testmod:within-capacity"));
            Assert.That(output.ToString(), Does.Not.Contain("Engine error"));
        });
    }

    private static ModuleCatalog Catalog() => new(
        () => new DiagModule(), () => new TestMod.WorkshopModule { Capacity = 1 });
}
