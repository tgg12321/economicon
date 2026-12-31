// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Quality.Tests;

/// <summary>
/// A copy of the worktree's files in a git repository of its own (or, for a test that only builds it, with no
/// repository), in the OS temp folder, removed on dispose.
/// A test changes the copy and runs the real gate on it, so the worktree it runs in is never touched.
/// </summary>
internal sealed class RepoCopy : IDisposable
{
    private static readonly TimeSpan GitTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(1));

    private static readonly TimeSpan CheckTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(5));

    private RepoCopy(string root) => Root = root;

    public string Root { get; }

    public static Task<RepoCopy> CreateAsync() => CreateAsync(asARepository: true, at: null);

    /// <summary>
    /// The copy as a repository in a folder of its own at <paramref name="folder"/>, which must not be there
    /// yet: a game created by <c>econ new-game</c> finds the engine by walking up for a folder named
    /// <c>mercator</c>. A real folder and not a link to one: NuGet follows a link where MSBuild does not, so
    /// on Linux a project reached through one is restored under two names and does not build.
    /// </summary>
    public static Task<RepoCopy> CreateAtAsync(string folder) => CreateAsync(asARepository: true, at: folder);

    /// <summary>
    /// The same files with no repository around them, for a test that only builds the copy and never asks git
    /// or the gate about it. The history it would get is one the build never reads.
    /// </summary>
    public static Task<RepoCopy> CreateFilesOnlyAsync() => CreateAsync(asARepository: false, at: null);

    /// <summary>The files alone, in the folder a created game looks for (<see cref="CreateAtAsync"/>).</summary>
    public static Task<RepoCopy> CreateFilesOnlyAtAsync(string folder) =>
        CreateAsync(asARepository: false, at: folder);

    private static async Task<RepoCopy> CreateAsync(bool asARepository, string? at)
    {
        var root = at ?? Path.Combine(TempFolder.Path, "mercator-quality-tests", Guid.NewGuid().ToString("N"));
        if (Directory.Exists(root))
        {
            throw new InvalidOperationException($"'{root}' is already there, and a copy removes its folder.");
        }

        var copy = new RepoCopy(root);
        Directory.CreateDirectory(copy.Root);
        try
        {
            await copy.CopyTheWorktreeAsync();
            if (asARepository)
            {
                await copy.InitialiseAsync();
            }

            return copy;
        }
        catch
        {
            copy.Dispose();
            throw;
        }
    }

    public string PathOf(string file) => Path.Combine(Root, file);

    /// <summary>
    /// Commits everything the copy now holds and answers the commit's full sha, so a test can make a commit
    /// of its own - one that does not build, say - and name it to whatever reads this repository.
    /// </summary>
    public async Task<string> CommitAsync(string message)
    {
        await GitAsync(Root, "add", "--all");

        // The copy is thrown away: it borrows no identity or signing key from the machine, which CI lacks.
        await GitAsync(
            Root,
            "-c", "user.name=Mercator tests", "-c", "user.email=tests@mercator.invalid", "-c", "commit.gpgsign=false",
            "commit", "--quiet", "--message", message);
        return (await GitAsync(Root, "rev-parse", "HEAD")).Trim();
    }

    /// <summary>
    /// Runs the copy's own gate, fast tier, the way a developer runs it in the worktree: on the solution the
    /// gate finds, or on the copy's file of the one the gate running these tests was told to check.
    /// </summary>
    /// <param name="solution">
    /// The solution to check, as a path from the copy's root, for a test that needs the gate's answer over a
    /// part of the repo alone. The one the gate running these tests was told to check still comes first: it
    /// leaves out what this machine cannot build.
    /// </param>
    public async Task<CommandResult> CheckAsync(string? solution = null)
    {
        using var turn = await BuildTurns.ForALongRun.TakeAsync();
        return await Command.RunWithAsync(
            Root,
            CheckTimeout,
            (BuildTurns.FolderVariable, PathOf(Path.Combine("tmp", "build-turns"))),
            "pwsh",
            GateSolution.CheckArguments(Root, ToldToCheck ?? solution));
    }

    private static string? ToldToCheck =>
        Environment.GetEnvironmentVariable(GateSolution.Variable) is { Length: > 0 } told ? told : null;

    public void Replace(string file, string text, string replacement)
    {
        var content = File.ReadAllText(PathOf(file));
        if (!content.Contains(text, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{file} does not hold the text to replace: {text}");
        }

        File.WriteAllText(PathOf(file), content.Replace(text, replacement, StringComparison.Ordinal));
    }

    // Root is only ever the absolute path of a folder CreateAsync made and nothing was in before, so this deletes nothing else.
    public void Dispose()
    {
        // git writes its objects read-only, and on Windows a read-only file stops Directory.Delete.
        if (OperatingSystem.IsWindows())
        {
            foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }

        // A gate or a compiler ran inside this copy and can still be letting go of it, the same race
        // ScratchFolder is over (T3's review, left for T9).
        FolderRemoval.Delete(Root);
    }

    // The files git tracks or would track, as they are on disk: what the gate would check in the worktree,
    // uncommitted edits included, with no build output.
    private async Task CopyTheWorktreeAsync()
    {
        var files = await GitAsync(Worktree.Root, "ls-files", "--cached", "--others", "--exclude-standard", "-z");
        foreach (var file in files.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            // A tracked file deleted in the worktree is still listed.
            var source = Path.Combine(Worktree.Root, file);
            if (File.Exists(source))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PathOf(file)) ?? Root);
                File.Copy(source, PathOf(file));
            }
        }
    }

    // The gate finds its repo with git and scans what changed since a commit. On a branch named main it scans
    // against HEAD and skips the goal-branch rules, so the copy's gate does not depend on the branch the
    // worktree is on.
    private async Task InitialiseAsync()
    {
        await GitAsync(Root, "init", "--quiet", "--initial-branch=main");
        await BorrowTheWorktreesObjectsAsync();
        await CommitAsync("The worktree as the test found it");
    }

    // git stores each file it adds as a small file of its own unless its repository can already read that
    // object, so the copy is told where the worktree's are: 0.3 s to add every file rather than 9 on the
    // owner's PC (2026-12-24). It only reads there; what a test changes is stored in the copy.
    private async Task BorrowTheWorktreesObjectsAsync()
    {
        var objects = await GitAsync(
            Worktree.Root, "rev-parse", "--path-format=absolute", "--git-path", "objects");
        await File.WriteAllTextAsync(PathOf(Path.Combine(".git", "objects", "info", "alternates")), objects.Trim() + "\n");
    }

    private static async Task<string> GitAsync(string folder, params string[] arguments)
    {
        var git = await Command.RunAsync(folder, GitTimeout, "git", arguments);
        return git.ExitCode == 0
            ? git.Output
            : throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed in {folder}: {git.Output}");
    }
}
