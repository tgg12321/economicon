// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a milestone's acceptance record is read against: the test classes, CI jobs, binary verbs and planned
/// tasks its rows name. Each milestone has a record of its own (<c>work/m3-acceptance/acceptance.md</c>,
/// <c>work/m5-acceptance/acceptance.md</c>, <c>work/m7-acceptance/acceptance.md</c>), and every one of them has to tell a name still in the repository
/// from one that has left it, which is what these lookups answer.
/// </summary>
internal static class AcceptanceProofs
{
    // Every source file under tests, listed once a process. A record names dozens of classes and the lookup
    // below walked the whole tree - every project's build output with it - once for each of them, which cost
    // the fast tier more than a dozen seconds a fixture (progress.md, T3).
    private static readonly Lazy<IReadOnlyList<string>> TestSources = new(() =>
    {
        var tests = Path.Combine(Worktree.Root, "tests");
        return
        [
            .. Directory
                .EnumerateFiles(tests, "*.cs", SearchOption.AllDirectories)
                .Where(found => IsSourceOfItsProject(Path.GetRelativePath(tests, found))),
        ];
    });

    /// <summary>The parts of a line between backticks: every second part of the split is one.</summary>
    public static IEnumerable<string> Backticked(string line) =>
        line.Split('`').Where((_, part) => part % 2 == 1);

    /// <summary>The lines under a goal file's <c>## Done when</c>, as the file holds them.</summary>
    public static IEnumerable<string> DoneWhen(IEnumerable<string> goal) => goal
        .SkipWhile(line => !line.Equals("## Done when", StringComparison.Ordinal))
        .Skip(1)
        .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal));

    /// <summary>Whether a file under <c>tests</c> declares the class, found by its own file name.</summary>
    public static bool DeclaresTheClass(string name) => SourcesOfTheClass(name).Count > 0;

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
        return SourcesOfTheClass(declaring.Split('.')[0])
            .Select(File.ReadAllText)
            .Any(source =>
                source.Contains("class " + innermost, StringComparison.Ordinal)
                && source.Contains(method + "(", StringComparison.Ordinal));
    }

    public static string ClassOf(string test) => test[..test.LastIndexOf('.')];

    /// <summary>
    /// Whether <c>check.ps1 -Full</c> runs a test: it tests the solution, so the project holding the test has
    /// to be one of the solution's projects.
    /// </summary>
    public static bool TheFullCheckRuns(string test)
    {
        var sources = SourcesOfTheClass(ClassOf(test));
        if (sources.Count == 0)
        {
            return false;
        }

        var source = sources[0];
        var project = Path
            .GetRelativePath(Path.Combine(Worktree.Root, "tests"), source)
            .Split(['/', '\\'])[0];
        var entry = $"<Project Path=\"tests/{project}/{project}.csproj\" />";
        return File
            .ReadAllLines(Path.Combine(Worktree.Root, "Economicon.slnx"))
            .Any(line => line.Trim().Equals(entry, StringComparison.Ordinal));
    }

    /// <summary>
    /// Every source file under <c>tests</c> declaring the class, found by its own file name. A partial class
    /// is written across <c>Name.cs</c> and <c>Name.&lt;part&gt;.cs</c>, and a test of it may be declared in
    /// any of them, so all of them are read.
    /// </summary>
    public static IReadOnlyList<string> SourcesOfTheClass(string name) =>
    [
        .. TestSources.Value
            .Where(found => TheFileIsNamedFor(name, Path.GetFileName(found)))
            .Where(found => File.ReadAllText(found).Contains("class " + name, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>Every job of every workflow: a key indented under the <c>jobs:</c> mapping.</summary>
    public static IReadOnlyList<string> WorkflowJobs() =>
        [.. from path in Directory
                .EnumerateFiles(Path.Combine(Worktree.Root, ".github", "workflows"), "*.yml")
                .Order(StringComparer.Ordinal)
            from line in File
                .ReadAllLines(path)
                .SkipWhile(line => !line.Equals("jobs:", StringComparison.Ordinal))
                .Skip(1)
            where line.StartsWith("  ", StringComparison.Ordinal) && line.EndsWith(':')
            select line.Trim().TrimEnd(':')];

    /// <summary>
    /// Every verb the binary has, read off the table <c>Program</c> looks a verb up in: each entry opens with
    /// the verb alone on its line, and nothing else there is one lowercase word. The table is declared in one
    /// file per group of verbs, so every file of the partial class is read.
    /// </summary>
    public static IReadOnlyList<string> BinaryVerbs() =>
        [.. Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, "src", "Economicon.Cli"), "Verbs*.cs")
            .SelectMany(File.ReadAllLines)
            .Select(line => line.Trim())
            .Where(line => line.StartsWith('"') && line.EndsWith("\",", StringComparison.Ordinal))
            .Select(line => line[1..^2])
            .Where(verb => verb.Length > 0 && verb.All(char.IsAsciiLetterLower))];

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

    /// <summary>The ids of the tasks a goal was planned with.</summary>
    public static IReadOnlyList<string> PlannedTasks(string goal)
    {
        using var plan = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(Worktree.Root, "work", goal, "plan.json")));
        return [.. plan.RootElement.GetProperty("tasks").EnumerateArray()
            .Select(task => task.GetProperty("id").GetString() ?? string.Empty)];
    }

    /// <summary>Whether a path under <c>tests</c> is a project's source rather than its build output.</summary>
    // Name.cs or Name.<part>.cs, which is how a partial class is written across files. Case-insensitively,
    // as the file patterns this replaced matched on Windows.
    private static bool TheFileIsNamedFor(string name, string file) =>
        file.StartsWith(name + ".", StringComparison.OrdinalIgnoreCase)
        && file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

    private static bool IsSourceOfItsProject(string relativePath) =>
        EngineSources.IsSource(string.Join('/', relativePath.Split(['/', '\\']).Skip(1)));
}
