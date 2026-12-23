// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The workflow files as text, and the pieces of one a test asks about by name. Reading a job or a step as
/// one line lets a value written on a continuation line of a folded command be read as part of the command.
/// </summary>
internal static class CiWorkflow
{
    /// <summary>Every line of every workflow file, in file order, with the file it came from.</summary>
    public static IEnumerable<(string File, int Number, string Text)> Lines() =>
        from path in Directory
            .EnumerateFiles(Path.Combine(Worktree.Root, ".github"), "*.yml", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
        from line in File.ReadAllLines(path).Select((text, index) => (Number: index + 1, Text: text))
        select (Path.GetFileName(path), line.Number, line.Text);

    /// <summary>
    /// One workflow step as one line: the step with this name and every line under it up to the next step.
    /// Null where no step has that name.
    /// </summary>
    public static string? StepNamed(string name)
    {
        var lines = Lines().Select(line => line.Text).ToArray();
        var start = Array.FindIndex(lines, text => text.Contains($"- name: {name}", StringComparison.Ordinal));
        if (start < 0)
        {
            return null;
        }

        var after = lines
            .Skip(start + 1)
            .TakeWhile(text => !text.Contains("- name:", StringComparison.Ordinal));
        return string.Join(' ', after.Prepend(lines[start]).Select(text => text.Trim()));
    }

    /// <summary>
    /// One workflow job as one line: the line that names it and every line under it up to the next job, so
    /// what the job runs on and what its steps are given are read together. Null where no job has that name.
    /// </summary>
    public static string? JobNamed(string name)
    {
        var lines = Lines().Select(line => line.Text).ToArray();
        var start = Array.FindIndex(lines, text => string.Equals(text, $"  {name}:", StringComparison.Ordinal));
        if (start < 0)
        {
            return null;
        }

        var after = lines.Skip(start + 1).TakeWhile(text => !NamesAJob(text));
        return string.Join(' ', after.Prepend(lines[start]).Select(text => text.Trim()));
    }

    // A job's own line: two spaces of indent, a name and a colon. Anything deeper belongs to the job above.
    private static bool NamesAJob(string text) =>
        text.StartsWith("  ", StringComparison.Ordinal)
        && text.Length > 2
        && text[2] is not (' ' or '#')
        && text.EndsWith(':');

    /// <summary>The names of the jobs of one workflow file, in the order the file declares them.</summary>
    public static string[] JobsOf(string file) =>
    [
        .. Lines()
            .Where(line => string.Equals(line.File, file, StringComparison.Ordinal))
            .Select(line => line.Text)
            .SkipWhile(text => !string.Equals(text, "jobs:", StringComparison.Ordinal))
            .Where(NamesAJob)
            .Select(text => text.Trim().TrimEnd(':')),
    ];
}
