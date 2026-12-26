// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a milestone's acceptance record is read against. A record is a table of rows naming the evidence a
/// milestone is accepted on, so every one of them has the same lookups to make: what a row's cell names in
/// backticks, whether the repository still declares the test it names, and what this econ, these workflows
/// and the goal's own plan actually hold. M3's record and M7's both read through here
/// (work/m7-acceptance/progress.md, T1).
/// </summary>
internal static class AcceptanceRecord
{
    /// <summary>The parts of a line between backticks: every second part of the split is one.</summary>
    public static IEnumerable<string> Backticked(string line) =>
        line.Split('`').Where((_, part) => part % 2 == 1);

    /// <summary>The lines under a goal file's <c>## Done when</c>, as the file holds them.</summary>
    public static IEnumerable<string> DoneWhen(IEnumerable<string> goal) => goal
        .SkipWhile(line => !line.Equals("## Done when", StringComparison.Ordinal))
        .Skip(1)
        .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal));

    /// <summary>Whether a file under <c>tests</c> declares the class, found by its own file name.</summary>
    public static bool DeclaresTheClass(string name) => SourceOfTheClass(name) is not null;

    /// <summary>
    /// Whether the repository declares a test named <c>&lt;class&gt;.&lt;method&gt;</c>, where the class may
    /// be a nested one named through its outer class. A fixture is often a part of a partial class or a class
    /// nested in one, so every source file of the outermost class is read, not only the file of its own name.
    /// </summary>
    public static bool DeclaresTheTest(string test)
    {
        var cut = test.LastIndexOf('.');
        if (cut < 0)
        {
            return false;
        }

        var declaring = test[..cut];
        var innermost = declaring[(declaring.LastIndexOf('.') + 1)..];
        var method = test[(cut + 1)..];
        return SourcesOfTheOutermostClass(declaring.Split('.')[0])
            .Select(System.IO.File.ReadAllText)
            .Any(source =>
                source.Contains("class " + innermost, StringComparison.Ordinal)
                && source.Contains(method + "(", StringComparison.Ordinal));
    }

    public static string ClassOf(string test) => test[..test.LastIndexOf('.')];

    /// <summary>The source file under <c>tests</c> declaring the class, found by its own file name.</summary>
    public static string? SourceOfTheClass(string name) => Sources(name + ".cs")
        .FirstOrDefault(found =>
            System.IO.File.ReadAllText(found).Contains("class " + name, StringComparison.Ordinal));

    /// <summary>Every job of every workflow: a key indented under the <c>jobs:</c> mapping.</summary>
    public static IReadOnlyList<string> WorkflowJobs() =>
        [.. from path in Directory
                .EnumerateFiles(Path.Combine(Worktree.Root, ".github", "workflows"), "*.yml")
                .Order(StringComparer.Ordinal)
            from line in System.IO.File
                .ReadAllLines(path)
                .SkipWhile(line => !line.Equals("jobs:", StringComparison.Ordinal))
                .Skip(1)
            where line.StartsWith("  ", StringComparison.Ordinal) && line.EndsWith(':')
            select line.Trim().TrimEnd(':')];

    /// <summary>The ids of the tasks a goal's plan holds, in the order it holds them.</summary>
    public static IReadOnlyList<string> TasksOf(string goal)
    {
        using var plan = JsonDocument.Parse(
            System.IO.File.ReadAllText(Path.Combine(Worktree.Root, "work", goal, "plan.json")));
        return [.. plan.RootElement.GetProperty("tasks").EnumerateArray()
            .Select(task => task.GetProperty("id").GetString() ?? string.Empty)];
    }

    /// <summary>What econ's own help says it can do: the one list the binary dispatches on.</summary>
    [RequiresUnreferencedCode("Runs the econ built beside these tests to read the verbs it has.")]
    public static IReadOnlyList<string> VerbsOfThisEcon()
    {
        var econ = new EconOfItsOwn();
        var help = new StringWriter();
        Assert.That(econ.Run(["help"], help, TextWriter.Null), Is.Zero, help.ToString());

        var line = help.ToString().Split('\n')
            .Single(said => said.StartsWith("Verbs: ", StringComparison.Ordinal));
        return [.. line["Verbs: ".Length..].TrimEnd('\r', '.', ' ').Split(", ")];
    }

    /// <summary>Every source file of a class, including the parts of a partial class.</summary>
    private static IEnumerable<string> SourcesOfTheOutermostClass(string name) =>
        Sources(name + ".cs").Concat(Sources(name + ".*.cs"));

    /// <summary>The files under <c>tests</c> matching a file name, build output left out.</summary>
    private static IEnumerable<string> Sources(string fileName)
    {
        var tests = Path.Combine(Worktree.Root, "tests");
        return Directory
            .EnumerateFiles(tests, fileName, SearchOption.AllDirectories)
            .Where(found => IsSourceOfItsProject(Path.GetRelativePath(tests, found)));
    }

    /// <summary>Whether a path under <c>tests</c> is a project's source rather than its build output.</summary>
    private static bool IsSourceOfItsProject(string relativePath) =>
        EngineSources.IsSource(string.Join('/', relativePath.Split(['/', '\\']).Skip(1)));
}
