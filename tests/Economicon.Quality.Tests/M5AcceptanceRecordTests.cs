// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using static Economicon.Quality.Tests.AcceptanceProofs;

namespace Economicon.Quality.Tests;

/// <summary>
/// The UI milestone's acceptance record, <c>work/m5-acceptance/acceptance.md</c>, read against the epic it
/// accounts for (<c>work/m5-game-ui-tools/goal.md</c>, <c>## Done when</c>) and against the repository the
/// proofs live in. The record is what the milestone is accepted on, so a row that names a test class, a CI job
/// or a file no longer in the repository would read as evidence while proving nothing, an epic item with no
/// row at all would simply go unaccounted for, and an item called met over a gap would say the milestone is
/// accepted on nothing (work/m5-acceptance/progress.md, T1).
/// </summary>
public class M5AcceptanceRecordTests
{
    /// <summary>
    /// What a row's proof cell may name: a test class, a CI job, a repository file, a CI run of another
    /// repository, or a gap. A run is for a gate that cannot be run from here at all - the trading game's own
    /// check - so it is named by the repository it ran in and its run id.
    /// </summary>
    private const string TestClass = "test:";
    private const string CiJob = "job:";
    private const string RepoFile = "file:";
    private const string ForeignRun = "run:";
    private const string Gap = "gap:";

    private static readonly string[] Kinds = [TestClass, CiJob, RepoFile, ForeignRun, Gap];

    /// <summary>What a row's verdict may read: answered, or still waiting for the task beside it.</summary>
    private static readonly string[] Verdicts = ["met", "open"];

    private const string Met = "met";

    private static readonly string[] Record =
        File.ReadAllLines(Path.Combine(Worktree.Root, "work", "m5-acceptance", "acceptance.md"));

    private static readonly string[] Epic =
        File.ReadAllLines(Path.Combine(Worktree.Root, "work", "m5-game-ui-tools", "goal.md"));

    /// <summary>
    /// Every row of the record's main table, in the order it stands in the file. The tables under it are read
    /// by their own headings: their first cell holds a key in backticks too, so a sweep of the whole file
    /// would take their rows for rows of this one.
    /// </summary>
    private static readonly Row[] Rows =
    [
        .. Record
            .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
            .Where(IsRow)
            .Select(RowOf),
    ];

    /// <summary>The verb whose answer is the JSON a served world gave, so it asks for none.</summary>
    private const string TheControlApiVerb = "call";

    /// <summary>
    /// How a child's mod reaches a run: the ways the epic's Mods item accepts, and the one child the epic
    /// gives no mod at all - the spike that opens the milestone.
    /// </summary>
    private const string NoModAtAll = "None: a spike";

    /// <summary>The epic item that asks for every screen and tool in one driven run, and what answers it.</summary>
    private const string TheEndToEndItem = "7";
    private const string TheDrivenRunScript = ".github/ui-acceptance.ps1";
    private const string TheJobThatDrivesThem = "check";

    private static readonly string[] TheWaysAModReachesARun =
        ["A pack", "The public module API", "A pack and the public module API", NoModAtAll];

    /// <summary>Each child with the way its mod reaches a run and the tests that mod is accepted on.</summary>
    private static readonly ModProof[] ModProofs = [.. RowsUnder("## Mods").Select(ModProofOf)];

    /// <summary>Each child with the command its JSON surface is read through and the tests of that surface.</summary>
    private static readonly VisibilityProof[] VisibilityProofs =
        [.. RowsUnder("## Visibility").Select(VisibilityProofOf)];

    [Test]
    public void Record_HoldsARowForEveryItemTheEpicIsAcceptedOn()
    {
        Assert.That(Rows.Select(row => row.Key), Is.EqualTo(EpicKeys()));
    }

    [Test]
    public void Record_NamesOnlyTestClassesStillInTheRepository()
    {
        var classes = Named(TestClass);

        Assert.Multiple(() =>
        {
            Assert.That(classes, Is.Not.Empty);
            foreach (var name in classes)
            {
                Assert.That(
                    DeclaresTheClass(name), Is.True, $"no test file declares class {name}");
            }
        });
    }

    [Test]
    public void Record_NamesOnlyJobsStillInTheWorkflows()
    {
        var jobs = WorkflowJobs();

        Assert.Multiple(() =>
        {
            Assert.That(jobs, Is.Not.Empty);
            foreach (var name in Named(CiJob))
            {
                Assert.That(jobs, Does.Contain(name), $"no workflow has a {name} job");
            }
        });
    }

    [Test]
    public void Record_NamesOnlyFilesStillInTheRepository()
    {
        var files = Named(RepoFile);

        Assert.Multiple(() =>
        {
            Assert.That(files, Is.Not.Empty);
            foreach (var path in files)
            {
                Assert.That(
                    File.Exists(Path.Combine(Worktree.Root, path)),
                    Is.True,
                    $"the record names {path}, which is not in the repository");
            }
        });
    }

    [Test]
    public void Record_GivesEveryRowAProofOfAKnownKind()
    {
        Assert.Multiple(() =>
        {
            foreach (var row in Rows)
            {
                Assert.That(row.Proofs, Is.Not.Empty, $"row {row.Key} names no proof and no gap");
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

    // A row's own task is how the record stays answerable: it says who closes the row's gaps and answers it
    // before the milestone is accepted. A row pointing at a task this goal does not have would never be
    // checked by anyone.
    [Test]
    public void Record_PointsEveryRowAtATaskOfThisGoal()
    {
        var tasks = PlannedTasks("m5-acceptance");

        Assert.Multiple(() =>
        {
            Assert.That(tasks, Is.Not.Empty);
            foreach (var row in Rows)
            {
                Assert.That(tasks, Does.Contain(row.CheckedBy), $"row {row.Key} is checked by no planned task");
            }
        });
    }

    [Test]
    public void Record_AnswersEveryRowWithAVerdictOrLeavesItOpen()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Rows, Is.Not.Empty);
            foreach (var row in Rows)
            {
                Assert.That(Verdicts, Does.Contain(row.Verdict), $"row {row.Key} is answered \"{row.Verdict}\"");
            }
        });
    }

    // A gap is what a row carries while a task still has to close it. An item called met over a gap would say
    // the milestone is accepted on nothing at all.
    [Test]
    public void Record_RestsNoItemItCallsMetOnAGap()
    {
        Assert.Multiple(() =>
        {
            foreach (var row in Rows.Where(row => row.Verdict.Equals(Met, StringComparison.Ordinal)))
            {
                Assert.That(
                    row.Proofs.Where(proof => proof.StartsWith(Gap, StringComparison.Ordinal)),
                    Is.Empty,
                    $"row {row.Key} is met over a gap");
            }
        });
    }

    /// <summary>
    /// The epic's end-to-end item is the one no test of a single tool can answer: it asks that every screen
    /// and every development tool be driven by widget ID in one CI run, on the three systems. The row for it
    /// rests on the script that drives them and the job that runs it, so a row left naming only the per-tool
    /// tests would read as answered while nothing ran them together (goal.md, "End to end by widget ID").
    /// </summary>
    [Test]
    public void Record_AcceptsTheEndToEndItem_OnTheDrivenRunOfEveryToolAndTheJobThatRunsIt()
    {
        var item = Array.Find(Rows, each => each.Key.Equals(TheEndToEndItem, StringComparison.Ordinal));

        Assert.That(item, Is.Not.Null, $"a row for epic item {TheEndToEndItem}");
        Assert.Multiple(() =>
        {
            Assert.That(item!.Proofs, Does.Contain($"{RepoFile}{TheDrivenRunScript}"));
            Assert.That(item.Proofs, Does.Contain($"{CiJob}{TheJobThatDrivesThem}"));
        });
    }

    // The one gate outside this repository is the trading game's own check against engine main. Nothing here
    // can run it, so the record names the run that did; a run named without its repository or its id could
    // never be found again, which is the whole of what the row rests on.
    [Test]
    public void Record_NamesEveryRunOutsideThisRepositoryByItsRepositoryAndId()
    {
        Assert.Multiple(() =>
        {
            foreach (var run in Named(ForeignRun))
            {
                var parts = run.Split('#');
                Assert.That(parts, Has.Length.EqualTo(2), $"{run} names no repository ahead of a run id");
                Assert.That(parts[0].Split('/'), Has.Length.EqualTo(2), $"{run} names no owner of that repository");
                Assert.That(
                    parts[^1].Length > 0 && parts[^1].All(char.IsAsciiDigit),
                    Is.True,
                    $"{run} ends in \"{parts[^1]}\", which is no run id");
            }
        });
    }

    // The epic's Mods item is carried by the children's own mods, one row a child. A child left out would hold
    // the item open with nothing said about it.
    [Test]
    public void Record_AccountsForEveryChildsMod()
    {
        Assert.That(ModProofs.Select(proof => proof.Child), Is.EqualTo(ChildrenOfTheEpic()));
    }

    // The epic accepts a mod only where it loads as a pack or reaches the engine through the public module
    // API: a child whose proof went through some other path would prove the engine moddable nowhere.
    [Test]
    public void Record_ReachesEveryChildsModAsAPackOrThroughTheModuleApi()
    {
        Assert.Multiple(() =>
        {
            foreach (var proof in ModProofs)
            {
                Assert.That(
                    TheWaysAModReachesARun,
                    Does.Contain(proof.Reaches),
                    $"{proof.Child}'s mod reaches the run as \"{proof.Reaches}\", which is none of the ways the epic takes");
            }
        });
    }

    // The epic's Visibility item is read child by child through a JSON command of the binary. A child read
    // through a command econ does not have, or through one that asks for no JSON, could not be read at all.
    [Test]
    public void Record_AccountsForEveryChildsJsonSurface()
    {
        Assert.That(VisibilityProofs.Select(proof => proof.Child), Is.EqualTo(ChildrenOfTheEpic()));
    }

    [Test]
    public void Record_ReadsEveryChildsSurfaceThroughAJsonCommandTheBinaryHas()
    {
        var verbs = BinaryVerbs();

        Assert.Multiple(() =>
        {
            Assert.That(verbs, Is.Not.Empty);
            foreach (var proof in VisibilityProofs)
            {
                // The parser has held the command to a binary and a verb, so both words are there.
                var words = proof.Command.Split(' ');
                Assert.That(words[0], Is.EqualTo("econ"), $"{proof.Child} is read through {proof.Command}");
                Assert.That(verbs, Does.Contain(words[1]), $"econ has no {words[1]} verb");
                Assert.That(
                    proof.Command.Contains("--json", StringComparison.Ordinal)
                        || words[1].Equals(TheControlApiVerb, StringComparison.Ordinal),
                    Is.True,
                    $"{proof.Child} is read through {proof.Command}, which asks for no JSON");
            }
        });
    }

    [Test]
    public void Record_AcceptsEveryChildsModAndSurfaceOnTestsOfItsOwn()
    {
        Assert.Multiple(() =>
        {
            foreach (var proof in ModProofs.Where(proof => !proof.Reaches.Equals(NoModAtAll, StringComparison.Ordinal)))
            {
                Assert.That(proof.Tests, Is.Not.Empty, $"{proof.Child}'s mod is accepted on no test");
            }

            foreach (var proof in VisibilityProofs)
            {
                Assert.That(proof.Surface, Is.Not.Empty, $"{proof.Child}'s surface is accepted on no test");
            }
        });
    }

    [Test]
    public void Record_NamesOnlyChildProofTestsStillInTheRepository()
    {
        Assert.Multiple(() =>
        {
            foreach (var test in ChildProofTests())
            {
                Assert.That(DeclaresTheTest(test), Is.True, $"no test file declares {test}");
            }
        });
    }

    // A child's proof is evidence only where the full check runs it, which it does for the tests of every
    // project the solution lists.
    [Test]
    public void Record_NamesOnlyChildProofTestsTheFullCheckRuns()
    {
        Assert.Multiple(() =>
        {
            foreach (var test in ChildProofTests())
            {
                Assert.That(
                    TheFullCheckRuns(test), Is.True, $"check.ps1 -Full does not run {test}");
            }
        });
    }

    /// <summary>Every test the Mods and Visibility tables name.</summary>
    private static IEnumerable<string> ChildProofTests() =>
        ModProofs.SelectMany(proof => proof.Tests).Concat(VisibilityProofs.SelectMany(proof => proof.Surface));

    /// <summary>
    /// The key of every epic item the record must account for: the item's number. No item of this epic lists a
    /// bullet per child goal, so no item is keyed by a child.
    /// </summary>
    private static IEnumerable<string> EpicKeys() =>
        Enumerable.Range(1, DoneWhen().Count(line => line.StartsWith("- [ ] ", StringComparison.Ordinal)))
            .Select(item => item.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static IEnumerable<string> DoneWhen() => Epic
        .SkipWhile(line => !line.Equals("## Done when", StringComparison.Ordinal))
        .Skip(1)
        .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal));

    /// <summary>
    /// Every child goal of the epic, in the order its Breakdown lists them: each is a numbered line opening
    /// with the child's folder in backticks.
    /// </summary>
    private static IReadOnlyList<string> ChildrenOfTheEpic() =>
        [.. Epic
            .SkipWhile(line => !line.Equals("## Breakdown", StringComparison.Ordinal))
            .TakeWhile(line => !line.StartsWith("### ", StringComparison.Ordinal))
            .Where(line => line.TrimStart().StartsWith('`') is false)
            .Select(line => line.TrimStart())
            .Where(line => line.Length > 0 && char.IsAsciiDigit(line[0]) && line.Contains(". `", StringComparison.Ordinal))
            .Select(line => Backticked(line).First())];

    /// <summary>The proofs of every row that are of one kind, with the kind's prefix taken off.</summary>
    private static IReadOnlyList<string> Named(string kind) =>
        [.. Rows
            .SelectMany(row => row.Proofs)
            .Where(proof => proof.StartsWith(kind, StringComparison.Ordinal))
            .Select(proof => proof[kind.Length..].Trim())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

    private static bool IsRow(string line) => line.StartsWith("| `", StringComparison.Ordinal);

    private static Row RowOf(string line)
    {
        var cells = line.Split('|', StringSplitOptions.TrimEntries);
        Assert.That(cells, Has.Length.EqualTo(7), $"a row needs five cells: {line}");
        return new Row(
            Backticked(cells[1]).Single(),
            [.. Backticked(cells[3])],
            cells[4],
            cells[5]);
    }

    /// <summary>The rows of one table of the record, its heading row and its rule left out.</summary>
    private static IEnumerable<string> RowsUnder(string heading) => Record
        .SkipWhile(line => !line.Equals(heading, StringComparison.Ordinal))
        .Skip(1)
        .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
        .Where(line => line.StartsWith("| ", StringComparison.Ordinal))
        .Skip(1);

    private static ModProof ModProofOf(string line)
    {
        var cells = line.Split('|', StringSplitOptions.TrimEntries);
        Assert.That(cells, Has.Length.EqualTo(5), $"a mod needs a child, how it reaches the run and its tests: {line}");
        return new ModProof(
            Backticked(cells[1]).Single(), cells[2], [.. Backticked(cells[3])]);
    }

    private static VisibilityProof VisibilityProofOf(string line)
    {
        var cells = line.Split('|', StringSplitOptions.TrimEntries);
        Assert.That(cells, Has.Length.EqualTo(5), $"a surface needs a child, a command and its tests: {line}");
        var command = Backticked(cells[2]).Single();
        Assert.That(
            command.Split(' '), Has.Length.GreaterThan(1), $"a surface needs a command with a verb: {line}");
        return new VisibilityProof(
            Backticked(cells[1]).Single(), command, [.. Backticked(cells[3])]);
    }

    /// <summary>
    /// One line of the record: the epic item it accounts for, its proofs, the task that answers it, and the
    /// verdict that task reached.
    /// </summary>
    private sealed record Row(string Key, IReadOnlyList<string> Proofs, string CheckedBy, string Verdict);

    /// <summary>One child's mod: how it reaches a run, and the tests the epic's Mods item rests on for it.</summary>
    private sealed record ModProof(string Child, string Reaches, IReadOnlyList<string> Tests);

    /// <summary>One child's JSON surface: the command it is read through and the tests of what it prints.</summary>
    private sealed record VisibilityProof(string Child, string Command, IReadOnlyList<string> Surface);
}
