// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text;

namespace Mercator.Quality.Tests;

/// <summary>
/// A reader following the guide: it applies each block of each page, in order, to the folder it has reached,
/// and runs the commands the guide tells the reader to run. A block that writes code nothing compiles, a
/// change whose place the file does not hold, a file the guide and the game disagree on or a command that
/// failed stops the walk with a <see cref="GuideFault"/> naming the page and line.
/// </summary>
internal sealed class GuideWalk
{
    /// <summary>The word the guide writes for the engine's own tool, which is a built binary here.</summary>
    private const string TheEnginesTool = "econ";

    private readonly string _root;
    private readonly string? _econ;
    private readonly TimeSpan _timeout;
    private readonly List<string> _did = [];

    // A name and address for the commits the guide tells the reader to make. A reader has their own in git's
    // configuration; a CI runner has none, and `git commit` refuses without one. Given as environment
    // variables to every command of the guide, which no command but git reads.
    private static readonly IReadOnlyDictionary<string, string> AReadersGitIdentity =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GIT_AUTHOR_NAME"] = "A reader of the guide",
            ["GIT_AUTHOR_EMAIL"] = "reader@example.invalid",
            ["GIT_COMMITTER_NAME"] = "A reader of the guide",
            ["GIT_COMMITTER_EMAIL"] = "reader@example.invalid",
        };
    private string _printed = string.Empty;
    private GuideBlock? _lastCode;

    /// <summary>A reader starting in <paramref name="root"/>, with the engine's tool to hand.</summary>
    /// <param name="root">The folder a reader starts in: the guide's first command makes the game inside it.</param>
    /// <param name="econ">The engine's tool, which the guide calls <c>econ</c>, or null where the guide needs none.</param>
    /// <param name="timeout">How long one command of the guide may take.</param>
    public GuideWalk(string root, string? econ = null, TimeSpan? timeout = null)
    {
        _root = Path.GetFullPath(root);
        _econ = econ;
        _timeout = timeout ?? ChildProcessTimeout.Of(TimeSpan.FromMinutes(10));
        At = _root;
    }

    /// <summary>The folder the walk has reached, which the guide's own <c>cd</c> lines move.</summary>
    public string At { get; private set; }

    /// <summary>
    /// Follows every block in order and answers one line per block saying what was done with it, so a test
    /// reads the walk it really made rather than only what its assertions look for.
    /// </summary>
    /// <exception cref="GuideFault">The guide says something a reader could not follow.</exception>
    public async Task<ImmutableArray<string>> FollowAsync(IEnumerable<GuideBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        foreach (var block in blocks)
        {
            await ApplyAsync(block);
        }

        return [.. _did];
    }

    private async Task ApplyAsync(GuideBlock block)
    {
        switch (block.Directive)
        {
            case GuideDirective.File:
                File.WriteAllText(Made(block, block.Path!), block.Text + "\n");
                _lastCode = block;
                _did.Add($"file {block.Path}");
                break;
            case GuideDirective.Change:
                File.WriteAllText(Of(block, block.Path!), Changed(block, Read(block, block.Path!)));
                _lastCode = block;
                _did.Add($"change {block.Path}");
                break;
            case GuideDirective.Matches:
                AgreeOrFault(block, Read(block, block.Path!));
                _did.Add($"matches {block.Path}");
                break;
            case GuideDirective.Run:
                await RunAsync(block);
                break;
            case GuideDirective.Prints:
                WasPrintedOrFault(block);
                _did.Add("prints");
                break;
            case GuideDirective.Aside:
                _did.Add("aside");
                break;
            default:
                throw new GuideFault($"{block.Where}: the guide test does nothing with '{block.Directive}'.");
        }
    }

    // Every path the guide names is inside the folder the reader has reached: a guide that writes anywhere
    // else is not a guide to one game's own folder.
    private string Of(GuideBlock block, string path)
    {
        var full = Path.GetFullPath(Path.Combine(At, path));
        return string.Equals(full, _root, StringComparison.Ordinal)
            || full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? full
            : throw new GuideFault($"{block.Where}: '{path}' is outside the folder the guide is working in.");
    }

    private string Made(GuideBlock block, string path)
    {
        var full = Of(block, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        return full;
    }

    private string Read(GuideBlock block, string path)
    {
        var full = Of(block, path);
        return File.Exists(full)
            ? File.ReadAllText(full).Replace("\r\n", "\n", StringComparison.Ordinal)
            : throw new GuideFault($"{block.Where}: the game holds no file '{path}' for this block to be about.");
    }

    private static void AgreeOrFault(GuideBlock block, string held)
    {
        if (string.Equals(held.TrimEnd('\n'), block.Text.TrimEnd('\n'), StringComparison.Ordinal))
        {
            return;
        }

        throw new GuideFault(
            $"{block.Where}: the guide shows '{block.Path}' as one thing and the game holds another."
            + Environment.NewLine + "The guide says:" + Environment.NewLine + block.Text
            + Environment.NewLine + "The game holds:" + Environment.NewLine + held);
    }

    // A change is read as a diff: a leading space is a line the file already holds, a plus one to add, a
    // minus one to take away. The context has to match in exactly one place, so a change can never land
    // somewhere the guide did not mean.
    private static string Changed(GuideBlock block, string held)
    {
        var before = new List<string>();
        var after = new List<string>();
        var context = 0;
        foreach (var line in block.Text.Split('\n'))
        {
            if (line.Length == 0)
            {
                before.Add(string.Empty);
                after.Add(string.Empty);
                context++;
                continue;
            }

            switch (line[0])
            {
                case ' ': before.Add(line[1..]); after.Add(line[1..]); context++; break;
                case '+': after.Add(line[1..]); break;
                case '-': before.Add(line[1..]); break;
                default:
                    throw new GuideFault(
                        $"{block.Where}: every line of a change starts with ' ', '+' or '-', and "
                        + $"'{line}' starts with '{line[0]}'.");
            }
        }

        if (context == 0)
        {
            throw new GuideFault(
                $"{block.Where}: this change holds no line of context, so there is no place in "
                + $"'{block.Path}' it could be put. Show at least one line the file already holds.");
        }

        var lines = held.Split('\n');
        var found = -1;
        for (var at = 0; at + before.Count <= lines.Length; at++)
        {
            if (!Matches(lines, at, before))
            {
                continue;
            }

            if (found >= 0)
            {
                throw new GuideFault(
                    $"{block.Where}: '{block.Path}' reads like this change's context in more than one place, "
                    + "so the guide does not say where the change goes. Show more of the lines around it.");
            }

            found = at;
        }

        if (found < 0)
        {
            throw new GuideFault(
                $"{block.Where}: no place in '{block.Path}' holds the lines this change is written around."
                + Environment.NewLine + "It looks for:" + Environment.NewLine + string.Join('\n', before));
        }

        return string.Join('\n', lines[..found].Concat(after).Concat(lines[(found + before.Count)..]));
    }

    private static bool Matches(string[] lines, int at, List<string> before)
    {
        for (var i = 0; i < before.Count; i++)
        {
            if (!string.Equals(lines[at + i], before[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private void WasPrintedOrFault(GuideBlock block)
    {
        if (_printed.Length == 0)
        {
            throw new GuideFault(
                $"{block.Where}: this block says what was printed, and nothing has been run yet.");
        }

        var printed = Collapsed(_printed);
        var missing = block.Text.Split('\n')
            .Select(Collapsed)
            .Where(line => line.Length > 0 && !printed.Contains(line, StringComparison.Ordinal))
            .ToArray();
        if (missing.Length > 0)
        {
            throw new GuideFault(
                $"{block.Where}: the guide says the game prints lines it did not print."
                + Environment.NewLine + "Missing:" + Environment.NewLine + string.Join(Environment.NewLine, missing)
                + Environment.NewLine + "It printed:" + Environment.NewLine + _printed);
        }
    }

    // Runs matched on their words rather than their spacing: a guide that lines a JSON line up differently
    // from the game is a wording difference, not a broken guide.
    private static string Collapsed(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private async Task RunAsync(GuideBlock block)
    {
        foreach (var line in block.Text.Split('\n').Select(line => line.Trim()))
        {
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var words = Words(block, line);
            if (string.Equals(words[0], "cd", StringComparison.Ordinal))
            {
                At = Of(block, string.Join(' ', words[1..]));
                _did.Add($"cd {Path.GetFileName(At)}");
                continue;
            }

            var program = string.Equals(words[0], TheEnginesTool, StringComparison.Ordinal)
                ? _econ ?? throw new GuideFault(
                    $"{block.Where}: this guide runs '{TheEnginesTool}', and the guide test was given no "
                    + "econ to run it with.")
                : null;

            // Of what the guide has a reader run, these two build the game or check it whole.
            var builds = program is null && words[0] is "dotnet" or "pwsh";
            using var turn = builds ? await BuildTurns.ForALongRun.TakeAsync() : null;
            var ran = await RanAsync(
                program is null ? words[0] : "dotnet",
                program is null ? words[1..] : [program, .. words[1..]]);

            if (ran.ExitCode != 0)
            {
                throw new GuideFault(
                    $"{block.Where}: '{line}' failed with exit code {ran.ExitCode}."
                    + (_lastCode is null ? string.Empty : $" The last code the guide applied was {_lastCode.Where} ({_lastCode.Path}).")
                    + Environment.NewLine + ran.Output);
            }

            _printed = ran.StandardOutput;
            _did.Add($"run {line}");
        }
    }

    private async Task<CommandResult> RanAsync(string program, string[] arguments)
    {
        using var running = RunningCommand.Start(At, program, arguments, AReadersGitIdentity);
        return await running.WaitAsync(_timeout);
    }

    // A command line as a shell reads it, with double quotes around an argument that holds spaces. The guide
    // writes nothing cleverer, and anything cleverer is refused rather than guessed at.
    private static string[] Words(GuideBlock block, string line)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        var quoted = false;
        var started = false;
        foreach (var letter in line)
        {
            switch (letter)
            {
                case '"':
                    quoted = !quoted;
                    started = true;
                    break;
                case ' ' when !quoted:
                    if (started)
                    {
                        words.Add(word.ToString());
                        word.Clear();
                        started = false;
                    }

                    break;
                default:
                    word.Append(letter);
                    started = true;
                    break;
            }
        }

        if (quoted)
        {
            throw new GuideFault($"{block.Where}: '{line}' opens a quote it never closes.");
        }

        if (started)
        {
            words.Add(word.ToString());
        }

        return words.Count > 0 ? [.. words] : throw new GuideFault($"{block.Where}: '{line}' is no command.");
    }
}
