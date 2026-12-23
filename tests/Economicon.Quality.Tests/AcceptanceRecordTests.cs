// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The milestone's acceptance record, <c>work/m3-acceptance/acceptance.md</c>, read against the epic it
/// accounts for (<c>work/m3-content-data-mods/goal.md</c>, <c>## Done when</c>) and against the repository the
/// proofs live in. The record is what the milestone is accepted on, so a row that names a test class, a CI job
/// or a file no longer in the repository would read as evidence while proving nothing, and an epic item with
/// no row at all would simply go unaccounted for (work/m3-acceptance/progress.md, T1).
/// </summary>
public class AcceptanceRecordTests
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

    /// <summary>The only verdict an accepted row carries: T8 answers every row before the milestone closes.</summary>
    private const string Met = "met";

    /// <summary>Where the record states its result for the owner, and the line holding the verdict itself.</summary>
    private const string TheResultHeading = "## The result";
    private const string TheVerdictLine = "**Verdict:**";

    private static readonly string[] Record =
        System.IO.File.ReadAllLines(Path.Combine(Worktree.Root, "work", "m3-acceptance", "acceptance.md"));

    private static readonly string[] Epic = System.IO.File.ReadAllLines(
        Path.Combine(Worktree.Root, "work", "m3-content-data-mods", "goal.md"));

    private static readonly string[] Solution =
        System.IO.File.ReadAllLines(Path.Combine(Worktree.Root, "Economicon.slnx"));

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

    /// <summary>This goal's own folder: the twelfth child, which the epic gives no Mods bullet of its own.</summary>
    private const string ThisGoal = "m3-acceptance";

    /// <summary>The verb whose answer is the JSON a served world gave, so it asks for none.</summary>
    private const string TheControlApiVerb = "call";

    /// <summary>How a child's mod reaches a run: the ways the epic's Mods item accepts.</summary>
    private static readonly string[] TheWaysAModReachesARun =
        ["A pack", "The public module API", "A pack and the public module API"];

    /// <summary>Each child with the way its mod reaches a run and the tests that mod is accepted on.</summary>
    private static readonly ModProof[] ModProofs = [.. RowsUnder("## Mods").Select(ModProofOf)];

    /// <summary>Each child with the command its JSON surface is read through and the tests of that surface.</summary>
    private static readonly VisibilityProof[] VisibilityProofs =
        [.. RowsUnder("## Visibility").Select(VisibilityProofOf)];

    /// <summary>The stages of a content load, in the order the engine runs them.</summary>
    private static readonly string[] TheStages =
        ["Packs and load order", "Parsing and fields", "Parents, patches and references", "Rules"];

    /// <summary>Each stage of a content load with the two seeded-fault tests it is accepted on.</summary>
    private static readonly Stage[] Stages = [.. RowsUnder("## Validation stages").Select(StageOf)];

    /// <summary>What a session or a replay refuses over, in the order the record lists them.</summary>
    private static readonly string[] TheRefusals =
        ["A peer whose packs differ", "A peer whose modules differ", "A replay over other content"];

    /// <summary>Each refusal with the tests it is accepted on.</summary>
    private static readonly Refusal[] Refusals =
        [.. RowsUnder("## Session and replay refusals").Select(RefusalOf)];

    /// <summary>The gate a case names: the fast check, which the full check runs too, or the full check alone.</summary>
    private const string FastGate = "check.ps1";
    private const string FullGate = "check.ps1 -Full";

    /// <summary>What the fast check leaves out, written above the test or above its class.</summary>
    private const string SlowCategory = "[Category(\"Slow\")]";

    /// <summary>What a save whose packs changed must show, in the order the record lists the cases.</summary>
    private static readonly string[] TheChangedPackCases =
    [
        "A reference under another dense ID, on the content it named",
        "No difference through the diff by pack and name",
        "The commands held for ticks to come, replayed",
        "The world ticking on with the mod's own content",
        "Nothing of the save loaded, the run ending in the content-missing code",
        "Exactly the missing packs and names, each with its state references",
        "The same list from the public load call",
        "A save referring to none of a gone pack, loaded",
    ];

    /// <summary>Each case of a changed pack list with the tests it is accepted on and the gate running them.</summary>
    private static readonly SaveCase[] ChangedPackCases =
        [.. RowsUnder("## Changed-pack saves").Select(SaveCaseOf)];

    [Test]
    public void Record_HoldsARowForEveryItemTheEpicIsAcceptedOn()
    {
        Assert.That(Rows.Select(row => row.Key), Is.EquivalentTo(EpicKeys()));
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
                Assert.That(DeclaresTheClass(name), Is.True, $"no test file declares class {name}");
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
        Assert.Multiple(() =>
        {
            foreach (var path in Named(RepoFile))
            {
                Assert.That(
                    System.IO.File.Exists(Path.Combine(Worktree.Root, path)),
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

    // A row's own task is how the record stays answerable: it says who checks the row before the milestone is
    // accepted. A row pointing at a task this goal does not have would never be checked by anyone.
    [Test]
    public void Record_PointsEveryRowAtATaskOfThisGoal()
    {
        var tasks = PlannedTasks();

        Assert.Multiple(() =>
        {
            Assert.That(tasks, Is.Not.Empty);
            foreach (var row in Rows)
            {
                Assert.That(tasks, Does.Contain(row.CheckedBy), $"row {row.Key} is checked by no planned task");
            }
        });
    }

    // T8's own work: beside its proof, a row says the item is met. A row left unanswered would hand the owner
    // a record that names evidence nobody ever looked at.
    [Test]
    public void Record_AnswersEveryRowWithTheVerdictOfItsTask()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Rows, Is.Not.Empty);
            foreach (var row in Rows)
            {
                Assert.That(row.Verdict, Is.EqualTo(Met), $"row {row.Key} is answered \"{row.Verdict}\"");
            }
        });
    }

    // A gap is what a row carries while a task still has to close it (T1). An item called met over a gap would
    // say the milestone is accepted on nothing at all.
    [Test]
    public void Record_RestsNoItemItCallsMetOnAGap()
    {
        Assert.Multiple(() =>
        {
            foreach (var row in Rows)
            {
                Assert.That(
                    row.Proofs.Where(proof => proof.StartsWith(Gap, StringComparison.Ordinal)),
                    Is.Empty,
                    $"row {row.Key} is met over a gap");
            }
        });
    }

    // The one gate outside this repository is the trading game's own check against engine main. Nothing here
    // can run it, so the record names the run that did; a run named without its repository or its id could
    // never be found again, which is the whole of what the row rests on.
    [Test]
    public void Record_NamesEveryRunOutsideThisRepositoryByItsRepositoryAndId()
    {
        var runs = Named(ForeignRun);

        Assert.Multiple(() =>
        {
            Assert.That(runs, Is.Not.Empty);
            foreach (var run in runs)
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

    // The record closes with the result in the owner's own words. Its count is the one part that can go stale
    // on its own: an epic that gained a requirement would leave him reading a verdict over fewer than it has.
    [Test]
    public void Record_TellsTheOwnerTheVerdictOverEveryRequirementTheEpicAsksFor()
    {
        var requirements = DoneWhen().Count(line => line.StartsWith("- [ ] ", StringComparison.Ordinal));
        var verdict = VerdictForTheOwner();

        Assert.Multiple(() =>
        {
            Assert.That(verdict, Is.Not.Empty, "the record states no result for the owner");
            Assert.That(
                verdict,
                Does.Contain(Invariant($"{requirements} ")),
                $"the result for the owner does not say the verdict covers all {requirements} requirements");
        });
    }

    // A stage whose faults are only reported after an earlier stage is clean is proved by two tests together:
    // one fault is placed and named exactly once, and a stage that fails reports all of its own faults and
    // nothing from a stage that never ran. A missing stage would leave that half of item 3 unaccounted for.
    [Test]
    public void Record_AccountsForEveryStageOfAContentLoad()
    {
        Assert.That(Stages.Select(stage => stage.Name), Is.EqualTo(TheStages));
    }

    [Test]
    public void Record_NamesOnlySeededFaultTestsStillInTheRepository()
    {
        Assert.Multiple(() =>
        {
            foreach (var test in SeededFaultTests())
            {
                Assert.That(DeclaresTheTest(test), Is.True, $"no test file declares {test}");
            }
        });
    }

    // Item 4: a seeded-fault test is evidence only where the full check runs it, which it does for the tests
    // of every project the solution lists.
    [Test]
    public void Record_NamesOnlySeededFaultTestsTheFullCheckRuns()
    {
        Assert.Multiple(() =>
        {
            foreach (var test in SeededFaultTests())
            {
                Assert.That(TheFullCheckRuns(test), Is.True, $"check.ps1 -Full does not run {test}");
            }
        });
    }

    // The refusals the epic's session-check item turns on: a peer or a replay that would run over other
    // content is stopped, and the refusal says which pack or which module differs. A refusal listed with no
    // test, or with a test that has left the repository, would read as evidence while proving nothing.
    [Test]
    public void Record_AccountsForEveryRefusalThatKeepsARunOffOtherContent()
    {
        Assert.That(Refusals.Select(refusal => refusal.Kind), Is.EqualTo(TheRefusals));
    }

    [Test]
    public void Record_NamesOnlyRefusalTestsStillInTheRepository()
    {
        Assert.Multiple(() =>
        {
            foreach (var refusal in Refusals)
            {
                Assert.That(refusal.Tests, Is.Not.Empty, $"{refusal.Kind} is accepted on no test");
                foreach (var test in refusal.Tests)
                {
                    Assert.That(DeclaresTheTest(test), Is.True, $"no test file declares {test}");
                }
            }
        });
    }

    // A refusal test is evidence only where the full check runs it, as the seeded-fault tests are.
    [Test]
    public void Record_NamesOnlyRefusalTestsTheFullCheckRuns()
    {
        Assert.Multiple(() =>
        {
            foreach (var test in Refusals.SelectMany(refusal => refusal.Tests))
            {
                Assert.That(TheFullCheckRuns(test), Is.True, $"check.ps1 -Full does not run {test}");
            }
        });
    }

    // Items 5 and 6: a save whose pack list changed is accepted clause by clause, since one class name in the
    // row above says nothing about which of the clauses its tests reach. A case the record drops would leave
    // that clause of the epic resting on a class that may never have covered it.
    [Test]
    public void Record_AccountsForEveryCaseOfASaveWhosePacksChanged()
    {
        Assert.That(ChangedPackCases.Select(saveCase => saveCase.Name), Is.EqualTo(TheChangedPackCases));
    }

    [Test]
    public void Record_NamesOnlyChangedPackSaveTestsStillInTheRepository()
    {
        Assert.Multiple(() =>
        {
            foreach (var saveCase in ChangedPackCases)
            {
                Assert.That(saveCase.Tests, Is.Not.Empty, $"{saveCase.Name} is accepted on no test");
                foreach (var test in saveCase.Tests)
                {
                    Assert.That(DeclaresTheTest(test), Is.True, $"no test file declares {test}");
                }
            }
        });
    }

    // The gate a case names is half of what the record claims: the epic asks for these cases in the full
    // gate, and a case claiming the fast one claims more than that. A test marked slow leaves the fast check
    // (check.ps1, the TestCategory!=Slow filter), so a row naming it beside the fast gate reads as evidence
    // of a check that never ran it.
    [Test]
    public void Record_RunsEveryChangedPackSaveTestInTheGateItsCaseNames()
    {
        Assert.Multiple(() =>
        {
            foreach (var saveCase in ChangedPackCases)
            {
                Assert.That(
                    new[] { FastGate, FullGate },
                    Does.Contain(saveCase.Gate),
                    $"{saveCase.Name} names the gate {saveCase.Gate}, which is neither of this repository's");
                foreach (var test in saveCase.Tests)
                {
                    Assert.That(TheFullCheckRuns(test), Is.True, $"check.ps1 -Full does not run {test}");
                    Assert.That(
                        OnlyTheFullCheckRuns(test) && saveCase.Gate.Equals(FastGate, StringComparison.Ordinal),
                        Is.False,
                        $"{test} is marked slow, so {FastGate} does not run it");
                }
            }
        });
    }

    // Item 7: every child of the epic has a mod of its own, and the record says which tests prove it and how
    // that mod reaches the run. The epic gives a Mods bullet to the eleven children it planned mods in; this
    // goal is the twelfth, and its own mod requirement is that no engine or base-pack file names either mod
    // (work/m3-acceptance/goal.md, Moddability). A child left out would hold the item open with nothing said.
    [Test]
    public void Record_AccountsForEveryChildsMod()
    {
        Assert.That(
            ModProofs.Select(proof => proof.Child),
            Is.EqualTo(ChildrenOfItem("7").Append(ThisGoal)));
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

    // Item 8: every child's state is readable as JSON. The record names the command each surface is read
    // through, the tests of the surface itself, and the tests of the bound, the total and the paging the
    // visibility rule asks of it, since a surface proved only whole says nothing about what it prints at size.
    [Test]
    public void Record_AccountsForEveryChildsJsonSurface()
    {
        Assert.That(VisibilityProofs.Select(proof => proof.Child), Is.EqualTo(ChildrenOfItem("8")));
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
            foreach (var proof in ModProofs)
            {
                Assert.That(proof.Tests, Is.Not.Empty, $"{proof.Child}'s mod is accepted on no test");
            }

            foreach (var proof in VisibilityProofs)
            {
                Assert.That(proof.Surface, Is.Not.Empty, $"{proof.Child}'s surface is accepted on no test");
                Assert.That(proof.Paging, Is.Not.Empty, $"{proof.Child}'s output is bounded by no test");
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

    // A child's proof is evidence only where the full check runs it, as every other table's tests are.
    [Test]
    public void Record_NamesOnlyChildProofTestsTheFullCheckRuns()
    {
        Assert.Multiple(() =>
        {
            foreach (var test in ChildProofTests())
            {
                Assert.That(TheFullCheckRuns(test), Is.True, $"check.ps1 -Full does not run {test}");
            }
        });
    }

    /// <summary>The verdict the record states for the owner, under the heading that closes the file.</summary>
    private static string VerdictForTheOwner() => Record
        .SkipWhile(line => !line.Equals(TheResultHeading, StringComparison.Ordinal))
        .Skip(1)
        .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
        .FirstOrDefault(line => line.StartsWith(TheVerdictLine, StringComparison.Ordinal))
        ?? string.Empty;

    /// <summary>Every test the Mods and Visibility tables name.</summary>
    private static IEnumerable<string> ChildProofTests() =>
        ModProofs.SelectMany(proof => proof.Tests)
            .Concat(VisibilityProofs.SelectMany(proof => proof.Surface.Concat(proof.Paging)));

    /// <summary>The child goals one epic item lists, in the order the item lists them.</summary>
    private static IEnumerable<string> ChildrenOfItem(string item) => EpicKeys()
        .Where(key => key.StartsWith(item + ".", StringComparison.Ordinal))
        .Select(key => key[(item.Length + 1)..]);

    /// <summary>
    /// Every verb the binary has, read off the table <c>Program</c> looks a verb up in: each entry opens with
    /// the verb alone on its line, and nothing else there is one lowercase word. The table is declared in one
    /// file per group of verbs, so every file of the partial class is read.
    /// </summary>
    private static IReadOnlyList<string> BinaryVerbs() =>
        [.. System.IO.Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, "src", "Economicon.Cli"), "Verbs*.cs")
            .SelectMany(System.IO.File.ReadAllLines)
            .Select(line => line.Trim())
            .Where(line => line.StartsWith('"') && line.EndsWith("\",", StringComparison.Ordinal))
            .Select(line => line[1..^2])
            .Where(verb => verb.Length > 0 && verb.All(char.IsAsciiLetterLower))];

    /// <summary>Both seeded-fault tests of every stage.</summary>
    private static IEnumerable<string> SeededFaultTests() =>
        Stages.SelectMany(stage => new[] { stage.OneFault, stage.EveryFault });

    /// <summary>The proofs of every row that are of one kind, with the kind's prefix taken off.</summary>
    private static IReadOnlyList<string> Named(string kind) =>
        [.. Rows
            .SelectMany(row => row.Proofs)
            .Where(proof => proof.StartsWith(kind, StringComparison.Ordinal))
            .Select(proof => proof[kind.Length..].Trim())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

    /// <summary>
    /// The key of every epic item the record must account for: the item's number, or, where the item lists one
    /// bullet per child goal, that number and the child's folder. A parent item is accounted for by its
    /// children's rows, so it gets no key of its own.
    /// </summary>
    private static List<string> EpicKeys()
    {
        List<string> keys = [];
        var item = 0;
        var childrenOfTheItem = 0;
        foreach (var line in DoneWhen())
        {
            if (line.StartsWith("- [ ] ", StringComparison.Ordinal))
            {
                AddTheItemItself(keys, item, childrenOfTheItem);
                item++;
                childrenOfTheItem = 0;
                continue;
            }

            // Only an indented bullet is a child. An item's text wraps across lines, and those continuation
            // lines name child goals too (the Data mod item names two), which a looser rule would take as
            // bullets of their own.
            var bullet = line.TrimStart();
            if (!bullet.StartsWith("- ", StringComparison.Ordinal))
            {
                continue;
            }

            var children = Children(bullet).ToArray();
            Assert.That(children, Is.Not.Empty, $"no child goal is named in: {bullet}");
            keys.AddRange(children.Select(child => Invariant($"{item}.{child}")));
            childrenOfTheItem += children.Length;
        }

        AddTheItemItself(keys, item, childrenOfTheItem);
        return keys;
    }

    private static void AddTheItemItself(List<string> keys, int item, int childrenOfTheItem)
    {
        if (item > 0 && childrenOfTheItem == 0)
        {
            keys.Add(Invariant($"{item}"));
        }
    }

    private static IEnumerable<string> DoneWhen() => Epic
        .SkipWhile(line => !line.Equals("## Done when", StringComparison.Ordinal))
        .Skip(1)
        .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal));

    /// <summary>The child goal folders a bullet names in backticks, such as <c>m3-fingerprint</c>.</summary>
    private static IEnumerable<string> Children(string bullet) => Backticked(bullet)
        .Where(text => text.StartsWith("m3-", StringComparison.Ordinal))
        .Where(text => text.All(letter => char.IsAsciiLetterLower(letter) || char.IsAsciiDigit(letter) || letter == '-'));

    /// <summary>The parts of a line between backticks: every second part of the split is one.</summary>
    private static IEnumerable<string> Backticked(string line) =>
        line.Split('`').Where((_, part) => part % 2 == 1);

    private static bool IsRow(string line) => line.StartsWith("| `", StringComparison.Ordinal);

    private static Row RowOf(string line)
    {
        var cells = line.Split('|', StringSplitOptions.TrimEntries);
        Assert.That(cells, Has.Length.EqualTo(7), $"a row needs five cells: {line}");
        return new Row(Backticked(cells[1]).Single(), [.. Backticked(cells[3])], cells[4], cells[5]);
    }

    /// <summary>The rows of one table of the record, its heading row left out.</summary>
    private static IEnumerable<string> RowsUnder(string heading) => Record
        .SkipWhile(line => !line.Equals(heading, StringComparison.Ordinal))
        .Skip(1)
        .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
        .Where(line => line.StartsWith("| ", StringComparison.Ordinal))
        .Skip(1);

    private static Stage StageOf(string line)
    {
        var cells = line.Split('|', StringSplitOptions.TrimEntries);
        Assert.That(cells, Has.Length.EqualTo(5), $"a stage needs a name and two tests: {line}");
        return new Stage(cells[1], Backticked(cells[2]).Single(), Backticked(cells[3]).Single());
    }

    private static Refusal RefusalOf(string line)
    {
        var cells = line.Split('|', StringSplitOptions.TrimEntries);
        Assert.That(cells, Has.Length.EqualTo(5), $"a refusal needs a kind, what it names and its tests: {line}");
        return new Refusal(cells[1], [.. Backticked(cells[3])]);
    }

    private static SaveCase SaveCaseOf(string line)
    {
        var cells = line.Split('|', StringSplitOptions.TrimEntries);
        Assert.That(cells, Has.Length.EqualTo(6), $"a case needs what it shows, its tests and its gate: {line}");
        return new SaveCase(cells[1], [.. Backticked(cells[3])], Backticked(cells[4]).Single());
    }

    private static ModProof ModProofOf(string line)
    {
        var cells = line.Split('|', StringSplitOptions.TrimEntries);
        Assert.That(cells, Has.Length.EqualTo(5), $"a mod needs a child, how it reaches the run and its tests: {line}");
        return new ModProof(Backticked(cells[1]).Single(), cells[2], [.. Backticked(cells[3])]);
    }

    private static VisibilityProof VisibilityProofOf(string line)
    {
        var cells = line.Split('|', StringSplitOptions.TrimEntries);
        Assert.That(cells, Has.Length.EqualTo(6), $"a surface needs a child, a command and two sets of tests: {line}");
        var command = Backticked(cells[2]).Single();
        Assert.That(
            command.Split(' '), Has.Length.GreaterThan(1), $"a surface needs a command with a verb: {line}");
        return new VisibilityProof(
            Backticked(cells[1]).Single(), command, [.. Backticked(cells[3])], [.. Backticked(cells[4])]);
    }

    /// <summary>Whether a file under <c>tests</c> declares the class, found by its own file name.</summary>
    private static bool DeclaresTheClass(string name) => SourceOfTheClass(name) is not null;

    /// <summary>Whether the class a test is named with declares a test method of that name.</summary>
    private static bool DeclaresTheTest(string test) =>
        SourceOfTheClass(ClassOf(test)) is { } source
        && System.IO.File.ReadAllText(source).Contains(test[(ClassOf(test).Length + 1)..] + "(", StringComparison.Ordinal);

    /// <summary>
    /// Whether <c>check.ps1 -Full</c> runs a test: it tests the solution, so the project holding the test has
    /// to be one of the solution's projects.
    /// </summary>
    private static bool TheFullCheckRuns(string test)
    {
        if (SourceOfTheClass(ClassOf(test)) is not { } source)
        {
            return false;
        }

        var project = Path
            .GetRelativePath(Path.Combine(Worktree.Root, "tests"), source)
            .Split(['/', '\\'])[0];
        var entry = $"<Project Path=\"tests/{project}/{project}.csproj\" />";
        return Solution.Any(line => line.Trim().Equals(entry, StringComparison.Ordinal));
    }

    /// <summary>
    /// Whether only <c>check.ps1 -Full</c> runs a test: the fast check filters the slow category out, which a
    /// test carries on its own declaration or on its class's.
    /// </summary>
    private static bool OnlyTheFullCheckRuns(string test)
    {
        if (SourceOfTheClass(ClassOf(test)) is not { } source)
        {
            return false;
        }

        var lines = System.IO.File.ReadAllLines(source);
        return CarriesTheSlowCategory(lines, "class " + ClassOf(test))
            || CarriesTheSlowCategory(lines, test[(ClassOf(test).Length + 1)..] + "(");
    }

    /// <summary>
    /// Whether the attributes written above the line declaring <paramref name="declaration"/> hold the slow
    /// category. The block ends at the first line that is neither an attribute nor a comment.
    /// </summary>
    private static bool CarriesTheSlowCategory(string[] lines, string declaration)
    {
        for (var above = Array.FindIndex(lines, line => line.Contains(declaration, StringComparison.Ordinal)) - 1;
            above >= 0;
            above--)
        {
            var line = lines[above].Trim();
            if (line.Equals(SlowCategory, StringComparison.Ordinal))
            {
                return true;
            }

            if (!line.StartsWith('[') && !line.StartsWith("//", StringComparison.Ordinal))
            {
                return false;
            }
        }

        return false;
    }

    private static string ClassOf(string test) => test[..test.LastIndexOf('.')];

    /// <summary>The source file under <c>tests</c> declaring the class, found by its own file name.</summary>
    private static string? SourceOfTheClass(string name)
    {
        var tests = Path.Combine(Worktree.Root, "tests");
        return Directory
            .EnumerateFiles(tests, name + ".cs", SearchOption.AllDirectories)
            .Where(found => IsSourceOfItsProject(Path.GetRelativePath(tests, found)))
            .FirstOrDefault(found =>
                System.IO.File.ReadAllText(found).Contains("class " + name, StringComparison.Ordinal));
    }

    /// <summary>Whether a path under <c>tests</c> is a project's source rather than its build output.</summary>
    private static bool IsSourceOfItsProject(string relativePath) =>
        EngineSources.IsSource(string.Join('/', relativePath.Split(['/', '\\']).Skip(1)));

    /// <summary>Every job of every workflow: a key indented under the <c>jobs:</c> mapping.</summary>
    private static IReadOnlyList<string> WorkflowJobs() =>
        [.. from path in Directory
                .EnumerateFiles(Path.Combine(Worktree.Root, ".github", "workflows"), "*.yml")
                .Order(StringComparer.Ordinal)
            from line in System.IO.File
                .ReadAllLines(path)
                .SkipWhile(line => !line.Equals("jobs:", StringComparison.Ordinal))
                .Skip(1)
            where line.StartsWith("  ", StringComparison.Ordinal) && line.EndsWith(':')
            select line.Trim().TrimEnd(':')];

    private static IReadOnlyList<string> PlannedTasks()
    {
        using var plan = JsonDocument.Parse(
            System.IO.File.ReadAllText(Path.Combine(Worktree.Root, "work", "m3-acceptance", "plan.json")));
        return [.. plan.RootElement.GetProperty("tasks").EnumerateArray()
            .Select(task => task.GetProperty("id").GetString() ?? string.Empty)];
    }

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);

    /// <summary>
    /// One line of the record: the epic item it accounts for, its proofs, the task that checks it, and the
    /// verdict that task reached.
    /// </summary>
    private sealed record Row(string Key, IReadOnlyList<string> Proofs, string CheckedBy, string Verdict);

    /// <summary>One stage of a content load: the test placing one fault, and the test reporting them all.</summary>
    private sealed record Stage(string Name, string OneFault, string EveryFault);

    /// <summary>One refusal, with the tests that hold it to naming the pack or the module that differs.</summary>
    private sealed record Refusal(string Kind, IReadOnlyList<string> Tests);

    /// <summary>One child's mod: how it reaches a run, and the tests the epic's Mods item rests on for it.</summary>
    private sealed record ModProof(string Child, string Reaches, IReadOnlyList<string> Tests);

    /// <summary>
    /// One child's JSON surface: the command it is read through, the tests of what the command prints, and
    /// the tests of the bound, the total and the paging it prints at size.
    /// </summary>
    private sealed record VisibilityProof(
        string Child, string Command, IReadOnlyList<string> Surface, IReadOnlyList<string> Paging);

    /// <summary>One case of a save whose pack list changed: the tests it holds on, and the gate running them.</summary>
    private sealed record SaveCase(string Name, IReadOnlyList<string> Tests, string Gate);
}
