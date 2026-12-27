// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The M7 acceptance record, <c>work/m7-acceptance/acceptance.md</c>, read against the epic it answers
/// (<c>work/m7-sample-game/goal.md</c>, <c>## Done when</c>) and against the repository its evidence lives in.
/// The record is what the owner is told the engine is ready on, so a row naming a verb this econ has not got,
/// a test method no test project declares or a path that is not here would read as evidence and prove
/// nothing, and an epic item with no row would go unanswered (work/m7-acceptance/goal.md, *Done when*).
/// </summary>
public class M7AcceptanceRecordTests
{
    /// <summary>What a row's proof cell may name.</summary>
    private const string TestMethod = "test:";
    private const string CiJob = "job:";
    private const string RepoFile = "file:";
    private const string EconVerb = "verb:";
    private const string Open = "open:";

    private static readonly string[] Kinds = [TestMethod, CiJob, RepoFile, EconVerb, Open];

    /// <summary>This goal, whose plan holds the tasks an open row is closed by.</summary>
    private const string ThisGoal = "m7-acceptance";

    private static readonly string[] Record = System.IO.File.ReadAllLines(
        Path.Combine(Worktree.Root, "work", ThisGoal, "acceptance.md"));

    private static readonly string[] Epic = System.IO.File.ReadAllLines(
        Path.Combine(Worktree.Root, "work", "m7-sample-game", "goal.md"));

    /// <summary>Every row of the record's table, in the order it stands in the file.</summary>
    private static readonly Row[] Rows = [.. Record.Where(IsRow).Select(RowOf)];

    [Test]
    public void Record_HoldsARowForEveryItemTheEpicIsAcceptedOn()
    {
        Assert.That(Rows.Select(row => row.Key), Is.EqualTo(EpicKeys()));
    }

    [Test]
    public void Record_GivesEveryRowAProofOfAKnownKind()
    {
        Assert.Multiple(() =>
        {
            foreach (var row in Rows)
            {
                Assert.That(row.Proofs, Is.Not.Empty, $"row {row.Key} names no proof and no open task");
                foreach (var proof in row.Proofs)
                {
                    Assert.That(
                        Kinds.Any(kind => proof.StartsWith(kind, StringComparison.Ordinal)),
                        Is.True,
                        $"row {row.Key} names \"{proof}\", which is none of {string.Join(", ", Kinds)}");
                }
            }
        });
    }

    [Test]
    public void Record_NamesOnlyTestMethodsATestProjectDeclares()
    {
        var tests = Named(TestMethod);

        Assert.Multiple(() =>
        {
            Assert.That(tests, Is.Not.Empty);
            foreach (var test in tests)
            {
                Assert.That(
                    AcceptanceProofs.DeclaresTheTest(test),
                    Is.True,
                    $"the record names {test}, which no test project declares");
            }
        });
    }

    [Test]
    [RequiresUnreferencedCode("Runs the econ built beside these tests to read the verbs it has.")]
    public void Record_NamesOnlyVerbsThisEconHas()
    {
        var verbs = AcceptanceProofs.VerbsOfThisEcon();
        var named = Named(EconVerb);

        Assert.Multiple(() =>
        {
            Assert.That(named, Is.Not.Empty);
            foreach (var verb in named)
            {
                Assert.That(
                    verbs,
                    Does.Contain(verb),
                    $"the record names econ {verb}, and econ has: {string.Join(", ", verbs)}");
            }
        });
    }

    [Test]
    public void Record_NamesOnlyPathsInTheRepository()
    {
        var paths = Named(RepoFile);

        Assert.Multiple(() =>
        {
            Assert.That(paths, Is.Not.Empty);
            foreach (var path in paths)
            {
                var here = Path.Combine(Worktree.Root, path);
                Assert.That(
                    System.IO.File.Exists(here) || Directory.Exists(here),
                    Is.True,
                    $"the record names {path}, which is not in the repository");
            }
        });
    }

    [Test]
    public void Record_NamesOnlyJobsStillInTheWorkflows()
    {
        var jobs = AcceptanceProofs.WorkflowJobs();

        Assert.Multiple(() =>
        {
            Assert.That(jobs, Is.Not.Empty);
            foreach (var named in Named(CiJob))
            {
                Assert.That(jobs, Does.Contain(named), $"no workflow has a {named} job");
            }
        });
    }

    // An open row is only answerable while a task of this goal is going to close it: a row pointing at a task
    // the plan has not got would leave the item open with nobody coming for it.
    [Test]
    public void Record_ClosesEveryOpenItemWithATaskOfThisGoal()
    {
        var tasks = AcceptanceProofs.PlannedTasks(ThisGoal);

        Assert.Multiple(() =>
        {
            Assert.That(tasks, Is.Not.Empty);
            foreach (var task in Named(Open))
            {
                Assert.That(tasks, Does.Contain(task), $"the record is waiting on {task}, which this goal has not got");
            }
        });
    }

    // The two cells say one thing between them: a row proved here says what running it gave, and a row that is
    // not proved yet says it is open and why. A row claiming a result over an open proof, or one open with no
    // reason, is the one way this record could read as evidence of something nobody ran.
    [Test]
    public void Record_SaysOfEveryRowWhatRunningItGaveOrWhyItIsOpen()
    {
        Assert.Multiple(() =>
        {
            foreach (var row in Rows)
            {
                var isOpen = row.Proofs.Any(proof => proof.StartsWith(Open, StringComparison.Ordinal));
                Assert.That(
                    row.Result.StartsWith(Open, StringComparison.Ordinal),
                    Is.EqualTo(isOpen),
                    $"row {row.Key} is answered \"{row.Result}\" over a proof that is {(isOpen ? "open" : "not open")}");
                Assert.That(
                    row.Result[(isOpen ? Open.Length : 0)..].Trim(),
                    Is.Not.Empty,
                    $"row {row.Key} says nothing of what running it gave or why it is open");
            }
        });
    }

    /// <summary>The proofs of every row that are of one kind, with the kind's prefix taken off.</summary>
    private static IReadOnlyList<string> Named(string kind) =>
        [.. Rows
            .SelectMany(row => row.Proofs)
            .Where(proof => proof.StartsWith(kind, StringComparison.Ordinal))
            .Select(proof => proof[kind.Length..].Trim())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

    /// <summary>The key of every epic item the record must answer: the item's number, from one.</summary>
    private static IReadOnlyList<string> EpicKeys()
    {
        var items = AcceptanceProofs.DoneWhen(Epic).Count(line => line.StartsWith("- [ ] ", StringComparison.Ordinal));
        return [.. Enumerable.Range(1, items).Select(item => FormattableString.Invariant($"{item}"))];
    }

    private static bool IsRow(string line) => line.StartsWith("| `", StringComparison.Ordinal);

    private static Row RowOf(string line)
    {
        var cells = line.Split('|', StringSplitOptions.TrimEntries);
        Assert.That(cells, Has.Length.EqualTo(6), $"a row needs an item, what it is accepted on, its proof and its result: {line}");
        return new Row(AcceptanceProofs.Backticked(cells[1]).Single(), [.. AcceptanceProofs.Backticked(cells[3])], cells[4]);
    }

    /// <summary>One line of the record: the epic item it answers, its proofs, and what answering it gave.</summary>
    private sealed record Row(string Key, IReadOnlyList<string> Proofs, string Result);
}
