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
    /// <summary>What a row's proof cell may name: a test class, a CI job, a repository file, or a gap.</summary>
    private const string TestClass = "test:";
    private const string CiJob = "job:";
    private const string RepoFile = "file:";
    private const string Gap = "gap:";

    private static readonly string[] Kinds = [TestClass, CiJob, RepoFile, Gap];

    private static readonly string[] Record =
        System.IO.File.ReadAllLines(Path.Combine(Worktree.Root, "work", "m3-acceptance", "acceptance.md"));

    private static readonly string[] Epic = System.IO.File.ReadAllLines(
        Path.Combine(Worktree.Root, "work", "m3-content-data-mods", "goal.md"));

    /// <summary>Every row of the record, in the order it stands in the file.</summary>
    private static readonly Row[] Rows = [.. Record.Where(IsRow).Select(RowOf)];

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
        Assert.That(cells, Has.Length.EqualTo(6), $"a row needs four cells: {line}");
        return new Row(Backticked(cells[1]).Single(), [.. Backticked(cells[3])], cells[4]);
    }

    /// <summary>Whether a file under <c>tests</c> declares the class, found by its own file name.</summary>
    private static bool DeclaresTheClass(string name)
    {
        var tests = Path.Combine(Worktree.Root, "tests");
        return Directory
            .EnumerateFiles(tests, name + ".cs", SearchOption.AllDirectories)
            .Where(found => IsSourceOfItsProject(Path.GetRelativePath(tests, found)))
            .Any(found => System.IO.File.ReadAllText(found).Contains("class " + name, StringComparison.Ordinal));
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

    /// <summary>One line of the record: the epic item it accounts for, its proofs, and the task that checks it.</summary>
    private sealed record Row(string Key, IReadOnlyList<string> Proofs, string CheckedBy);
}
