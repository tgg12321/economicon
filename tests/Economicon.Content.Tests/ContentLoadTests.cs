// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// One whole load, run as the stages design section 7 lays out: the packs read and ordered, their defs read
/// and bound, and whatever checks a caller attaches after that. A stage runs only when every stage before it
/// found nothing, so no fault a load reports is ever a follow-on of another.
/// </summary>
public class ContentLoadTests
{
    private const string Defs = "defs/things.json";

    private static readonly string[] TheOneDef = ["sample:thing-001"];

    [Test]
    public void Of_APackSetWithAFaultOfItsOwnAndADefFaultToo_ReportsOnlyThePackSetsFault()
    {
        using var folder = TestFolder.Create();
        folder.Write("base/pack.json", """{ "id": "base", """);
        folder.Write($"base/{Defs}", $"[{ADefWith("\"count\": 1.5")}]");
        using var packs = PackSet.Open([folder.PathOf("base")]);

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.False);
            Assert.That(load.Errors.Select(fault => fault.Stage), Is.EqualTo(new[] { ContentStage.Reading }));
            Assert.That(load.DefsChecked, Is.False, "a pack set that could not be read has no defs to bind");
            Assert.That(load.Defs, Is.Empty);
        });
    }

    [Test]
    public void Of_ADefFault_ReportsItAndKeepsTheLaterStageFromRunning()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith("\"count\": 1.5"));
        var later = new StandInStage();

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues, later.Run);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors.Select(fault => fault.Stage), Is.EqualTo(new[] { ContentStage.Binding }));
            Assert.That(load.DefsChecked, Is.True);
            Assert.That(later.Ran, Is.False);
        });
    }

    /// <summary>
    /// A name one pack mentions twice is the one fault a later stage still runs after: the repeat is never
    /// applied, so what is left is the set the pack would have had without it and every ID it mentioned
    /// still answers one whole, resolved def. That is what lets one run over a pack whose sounds are wrong
    /// report the name twice over and every sound fault together (work/engine-audio/questions.md, A4).
    /// </summary>
    [Test]
    public void Of_ADefIdWrittenTwiceInOnePack_StillRunsTheLaterStageOverTheDefThatBound()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith("\"count\": 7"), ADefWith("\"count\": 7"));
        var later = new StandInStage();

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues, later.Run);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors.Select(fault => fault.Kind),
                Is.EqualTo(new[] { ContentErrorKind.DefIdTwiceInPack }), Faults(load));
            Assert.That(later.Ran, Is.True);
            Assert.That(later.Saw.Select(def => def.Id.ToString()), Is.EqualTo(TheOneDef),
                "the first of the two stands, resolved, and the repeat is nowhere");
            Assert.That(load.Defs, Is.Empty, "nothing loads from content a stage refused");
        });
    }

    [Test]
    public void Of_ADefIdWrittenTwiceAndADefFaultToo_ReportsBothAndKeepsTheLaterStageFromRunning()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith("\"count\": 7"), ADefWith("\"count\": 7"), ASecondDefWith("1.5"));
        var later = new StandInStage();

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues, later.Run);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors.Select(fault => fault.Kind), Is.EquivalentTo(new[]
            {
                ContentErrorKind.DefIdTwiceInPack,
                ContentErrorKind.MalformedNumber,
            }), Faults(load));
            Assert.That(later.Ran, Is.False, "a def whose own fields are wrong leaves its ID answering nothing");
        });
    }

    [Test]
    public void Of_ADefIdWrittenTwiceAndAReferenceNamingNoDef_ReportsBothAndKeepsTheLaterStageFromRunning()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(
            folder, ADefWith("\"count\": 7"), ADefWith("\"count\": 7"), ASecondDefWith("2", "sample:thing-404"));
        var later = new StandInStage();

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues, later.Run);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors.Select(fault => fault.Kind), Is.EquivalentTo(new[]
            {
                ContentErrorKind.DefIdTwiceInPack,
                ContentErrorKind.MissingReference,
            }), Faults(load));
            Assert.That(later.Ran, Is.False, "a reference that answers nothing leaves the set short of a def");
        });
    }

    [Test]
    public void Of_NoFault_RunsTheLaterStageOverEveryBoundDef()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith("\"count\": 7"));
        var later = new StandInStage();

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues, later.Run);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True);
            Assert.That(later.Ran, Is.True);
            Assert.That(later.Saw.Select(def => def.Id.ToString()), Is.EqualTo(TheOneDef));
            Assert.That(load.Defs, Has.Length.EqualTo(1));
        });
    }

    [Test]
    public void Of_ALaterStageThatFaults_ReportsItAndKeepsTheStageAfterItFromRunning()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith("\"count\": 7"));
        var faulty = new StandInStage(ContentErrorKind.MissingField);
        var after = new StandInStage();

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues, faulty.Run, after.Run);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors.Select(fault => fault.Kind),
                Is.EqualTo(new[] { ContentErrorKind.MissingField }));
            Assert.That(after.Ran, Is.False);
        });
    }

    [Test]
    public void Of_NoFaultAnywhere_RunsEveryLaterStageInTheOrderTheyWereAttached()
    {
        using var folder = TestFolder.Create();
        using var packs = Opened(folder, ADefWith("\"count\": 7"));
        var first = new StandInStage();
        var second = new StandInStage();

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues, first.Run, second.Run);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(first.Ran, Is.True);
            Assert.That(second.Ran, Is.True);
        });
    }

    [Test]
    public void Of_AWatch_ReportsEveryStageInTheOrderTheStagesRun()
    {
        using var folder = TestFolder.Create();
        var seen = new List<ContentStage>();
        using var packs = Opened(folder, ADefWith("\"count\": 7"), seen.Add);
        var later = new StandInStage();

        var load = ContentLoad.Watched(packs, Things.Registered(), NoValues, seen.Add, later.Run);

        Assert.That(load.Errors, Is.Empty, Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(seen, Is.EqualTo(new[]
            {
                ContentStage.Reading,
                ContentStage.Ordering,
                ContentStage.Binding,
                ContentStage.Resolving,
                ContentStage.Rules,
                ContentStage.References,
                ContentStage.Checks,
            }));
            Assert.That(load.Defs, Has.Length.EqualTo(1), "a watched load loads what an unwatched one does");
            Assert.That(later.Ran, Is.True);
        });
    }

    [Test]
    public void Of_AWatchAndADefFault_StopsReportingAtTheStageThatFaulted()
    {
        using var folder = TestFolder.Create();
        var seen = new List<ContentStage>();
        using var packs = Opened(folder, ADefWith("\"count\": 1.5"), seen.Add);

        var load = ContentLoad.Watched(packs, Things.Registered(), NoValues, seen.Add);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.False);
            Assert.That(seen, Is.EqualTo(new[] { ContentStage.Reading, ContentStage.Ordering }));
        });
    }

    /// <summary>The def type these tests load carries no rule, so the values a rule may name play no part.</summary>
    private static RuleValueCatalogue NoValues => new([]);

    private static PackSet Opened(TestFolder folder, string def, ContentStageWatch? watch = null) =>
        Written(folder, watch, def);

    private static PackSet Opened(TestFolder folder, params string[] defs) => Written(folder, watch: null, defs);

    private static PackSet Written(TestFolder folder, ContentStageWatch? watch, params string[] defs)
    {
        folder.Write("base/pack.json", """
            {
              "id": "base",
              "version": "1.0.0",
              "gameVersions": "(,)"
            }
            """);
        folder.Write($"base/{Defs}", $"[{string.Join(",", defs)}]");
        return PackSet.OpenWatched([folder.PathOf("base")], watch: watch);
    }

    private static string ADefWith(string count) => $$"""
        {
          "type": "sample:thing",
          "id": "sample:thing-001",
          {{count}},
          "rate": 0.1,
          "enabled": true,
          "label": "one",
          "needs": "sample:thing-001",
          "steps": [1],
          "part": { "weight": 2.5, "limit": 9 }
        }
        """;

    // A second def of the pack, so a test can put a fault of its own beside a name mentioned twice.
    private static string ASecondDefWith(string count, string needs = "sample:thing-001") => $$"""
        {
          "type": "sample:thing",
          "id": "sample:thing-002",
          "count": {{count}},
          "rate": 0.1,
          "enabled": true,
          "label": "two",
          "needs": "{{needs}}",
          "steps": [1],
          "part": { "weight": 2.5, "limit": 9 }
        }
        """;

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.ToString()));

    /// <summary>
    /// A stage of its own attached after binding, standing in for the reference resolving and the checks
    /// after it that later goals attach here: it records that it ran and what it was handed, and reports a
    /// fault when the test gave it one.
    /// </summary>
    private sealed class StandInStage(ContentErrorKind fault = ContentErrorKind.None)
    {
        public bool Ran { get; private set; }

        public ImmutableArray<BoundDef> Saw { get; private set; }

        public void Run(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults)
        {
            Ran = true;
            Saw = defs;
            if (fault != ContentErrorKind.None)
            {
                faults.Add(new ContentError(
                    fault, ContentStage.Binding, new ContentLocation("base", Defs, 1, 1), "the stand-in says so"));
            }
        }
    }
}
