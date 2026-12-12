// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;

namespace Economicon.Quality.Tests;

/// <summary>
/// A git repository of its own in the OS temp folder, holding empty commits whose commit dates the test
/// chose, and clones of it. Removed on dispose. A test needs chosen dates because what reads this history
/// picks a commit by its age, and git takes a commit's date only from the environment
/// (<c>GIT_COMMITTER_DATE</c>) - so the commits are made through pwsh, which sets it for that one command
/// and leaves the test host's own environment alone.
/// </summary>
internal sealed class GitHistory : IDisposable
{
    private static readonly TimeSpan GitTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(1));

    private readonly string _root;

    private GitHistory(string root, string repository, IReadOnlyList<string> shas)
    {
        _root = root;
        Repository = repository;
        Shas = shas;
    }

    /// <summary>The repository the commits were made in, which is what reads it is pointed at.</summary>
    public string Repository { get; }

    /// <summary>The commits' full shas, oldest first, in the order they were asked for.</summary>
    public IReadOnlyList<string> Shas { get; }

    /// <summary>
    /// A repository on branch <c>main</c> holding one empty commit per entry, each dated that long before
    /// now, in the order given.
    /// </summary>
    public static async Task<GitHistory> OfAsync(params (string Message, TimeSpan Ago)[] commits)
    {
        ArgumentNullException.ThrowIfNull(commits);

        var root = Path.Combine(
            Path.GetTempPath(), "economicon-git-history", Guid.NewGuid().ToString("N"));
        var repository = Path.Combine(root, "repository");
        try
        {
            Directory.CreateDirectory(repository);
            await RunAsync(repository, "pwsh", "-NoProfile", "-Command", ScriptFor(commits));
            var shas = (await RunAsync(repository, "git", "log", "--format=%H", "--reverse"))
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(static sha => sha.Trim())
                .ToArray();
            return shas.Length == commits.Length
                ? new GitHistory(root, repository, shas)
                : throw new InvalidOperationException(
                    $"{commits.Length} commits were asked for and {shas.Length} were made in {repository}.");
        }
        catch
        {
            Remove(root);
            throw;
        }
    }

    /// <summary>
    /// A clone of this repository, as a CI job's checkout is one: its log of where each ref pointed holds a
    /// single entry, the clone itself.
    /// </summary>
    public async Task<string> CloneAsync()
    {
        var clone = Path.Combine(_root, "clone");
        await RunAsync(_root, "git", "clone", "--quiet", "--branch", "main", Repository, clone);
        return clone;
    }

    public void Dispose() => Remove(_root);

    // The folder is only ever the absolute path OfAsync made under a new name, so this deletes nothing else.
    private static void Remove(string folder)
    {
        // git writes its objects read-only, and on Windows a read-only file stops Directory.Delete (RepoCopy).
        if (OperatingSystem.IsWindows() && Directory.Exists(folder))
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }

        FolderRemoval.Delete(folder);
    }

    // One pwsh command for the whole history: the date of a commit is an environment variable of the command
    // that makes it, and each line sets its own. The repository borrows no identity or signing key from the
    // machine, which CI lacks (RepoCopy).
    private static string ScriptFor((string Message, TimeSpan Ago)[] commits)
    {
        var now = DateTimeOffset.UtcNow;
        var script = new StringBuilder("git init --quiet --initial-branch=main;");
        foreach (var (message, ago) in commits)
        {
            script.Append(
                CultureInfo.InvariantCulture,
                $" $env:GIT_COMMITTER_DATE = '{(now - ago).ToString("o", CultureInfo.InvariantCulture)}';");
            script.Append(
                CultureInfo.InvariantCulture,
                $" git -c user.name='Economicon tests' -c user.email='tests@economicon.invalid'"
                + $" -c commit.gpgsign=false commit --quiet --allow-empty --message '{message}';");
        }

        return script.Append(" exit $LASTEXITCODE").ToString();
    }

    private static async Task<string> RunAsync(string folder, string program, params string[] arguments)
    {
        var run = await Command.RunAsync(folder, GitTimeout, program, arguments);
        return run.ExitCode == 0
            ? run.StandardOutput
            : throw new InvalidOperationException(
                $"{program} {string.Join(' ', arguments)} exited {run.ExitCode} in {folder}: {run.Output}");
    }
}
