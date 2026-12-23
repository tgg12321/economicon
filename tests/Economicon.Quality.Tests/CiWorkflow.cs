// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The workflow files as the tests read them: their plain lines, and a job or a step as one line, so a value
/// written on a continuation line of a folded command is read as part of the command it belongs to.
/// </summary>
internal static class CiWorkflow
{
    internal static IEnumerable<(string File, int Number, string Text)> Lines() =>
        from path in Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, ".github"), "*.yml", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
        from line in File.ReadAllLines(path).Select((text, index) => (Number: index + 1, Text: text))
        select (Path.GetFileName(path), line.Number, line.Text);

    /// <summary>The step with this name and every line under it, up to the next step.</summary>
    internal static string StepNamed(string name)
    {
        var lines = Lines().Select(line => line.Text).ToArray();
        var start = Array.FindIndex(lines, text => text.Contains($"- name: {name}", StringComparison.Ordinal));
        Assert.That(start, Is.GreaterThanOrEqualTo(0), $"a workflow step named '{name}'");

        var after = lines
            .Skip(start + 1)
            .TakeWhile(text => !text.Contains("- name:", StringComparison.Ordinal));
        return string.Join(' ', after.Prepend(lines[start]).Select(text => text.Trim()));
    }

    /// <summary>The line that names a job and every line under it, so what it runs on and what its steps are given are read together.</summary>
    internal static string JobNamed(string name) => string.Join(' ', LinesOfTheJob(name).Select(text => text.Trim()));

    /// <summary>Every step of one job, each as one line, so a step can be read without the steps around it.</summary>
    internal static string[] StepsOfTheJob(string name)
    {
        var lines = LinesOfTheJob(name);
        var first = Array.Find(lines, StartsAStep);
        Assert.That(first, Is.Not.Null, $"steps in the workflow job '{name}'");
        var indent = IndentOf(first);

        var steps = new List<string>();
        foreach (var text in lines)
        {
            // A comment runs nothing, and the comment that introduces a step sits above it: read as part of
            // the step before, it would say that step does what the next one does.
            if (text.TrimStart().StartsWith('#'))
            {
                continue;
            }

            if (StartsAStep(text) && IndentOf(text) == indent)
            {
                steps.Add(text.Trim());
            }
            else if (steps.Count > 0)
            {
                steps[^1] = $"{steps[^1]} {text.Trim()}";
            }
        }

        return [.. steps];
    }

    private static string[] LinesOfTheJob(string name)
    {
        var lines = Lines().Select(line => line.Text).ToArray();
        var start = Array.FindIndex(lines, text => string.Equals(text, $"  {name}:", StringComparison.Ordinal));
        Assert.That(start, Is.GreaterThanOrEqualTo(0), $"a workflow job named '{name}'");

        return [lines[start], .. lines.Skip(start + 1).TakeWhile(text => !NamesAJob(text))];
    }

    // A job's own line: two spaces of indent, a name and a colon. Anything deeper belongs to the job above.
    private static bool NamesAJob(string text) =>
        text.StartsWith("  ", StringComparison.Ordinal)
        && text.Length > 2
        && text[2] is not (' ' or '#')
        && text.EndsWith(':');

    // A step is a list entry of the job's steps, which are the only list the job indents this far.
    private static bool StartsAStep(string text) => text.TrimStart().StartsWith("- ", StringComparison.Ordinal);

    private static int IndentOf(string text) => text.Length - text.TrimStart().Length;
}
