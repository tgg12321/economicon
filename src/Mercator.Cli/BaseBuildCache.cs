// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Cli;

/// <summary>
/// The base builds of one repository, one folder per commit, made on demand: a commit-ish is resolved to its
/// sha, a throwaway worktree is checked out at it, <c>src/Mercator.Cli</c> is built there in Release, and
/// the build is kept under the sha so the next comparison against the same commit builds nothing
/// (goal.md, *Risks and unknowns*).
/// </summary>
/// <param name="Repository">
/// The folder to ask git in: the checkout whose history <c>--against</c> names a commit of.
/// </param>
/// <param name="Folder">
/// Where the builds are kept, one sub-folder per sha. Outside every checkout, so a build never writes inside
/// a tree a gate is walking and so every worktree of the repository shares what has been built
/// (work/bench-ab/progress.md, T5).
/// </param>
/// <param name="BuildTimeout">
/// How long one git call or one base build may take before it is stopped. It has to cover a build that
/// restores its packages first.
/// </param>
public sealed record BaseBuildCache(string Repository, string Folder, TimeSpan BuildTimeout)
{
    /// <summary>What the build of src/Mercator.Cli is named, under the configuration it is built in.</summary>
    private const string EconAssembly = "econ.dll";

    private const string Configuration = "Release";

    /// <summary>
    /// Of the build's own error lines, how many a message carries. An error is the one thing a reader needs
    /// and a broken build can print hundreds (.claude/rules/visibility.md).
    /// </summary>
    private const int MostErrorLinesCarried = 20;

    /// <summary>
    /// The base build of <paramref name="commitish"/>, built now if this folder does not have it yet.
    /// </summary>
    /// <exception cref="NotACommitException">
    /// Git does not know <paramref name="commitish"/> as a commit. Nothing was built.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The commit is a commit but its build could not be made: git could not check it out, the build failed,
    /// or it produced no econ.
    /// </exception>
    public BaseBuild Of(string commitish)
    {
        // The sha first and before anything is created: a commit-ish nothing can be built from is the
        // caller's mistake, not a half-made folder.
        var sha = ShaOf(commitish);
        var econ = Path.Combine(Folder, sha, EconAssembly);
        return File.Exists(econ)
            ? new BaseBuild(sha, econ, Built: false)
            : new BaseBuild(sha, Build(sha), Built: true);
    }

    private string ShaOf(string commitish)
    {
        // ^{commit} makes git refuse a tag or a tree that is not one, so what comes back is always a commit
        // a worktree can be checked out at.
        var git = Git("rev-parse", "--verify", "--end-of-options", $"{commitish}^{{commit}}");
        if (git.ExitCode != 0)
        {
            throw new NotACommitException(
                $"'{commitish}' is not a commit that the repository at '{Repository}' knows. Nothing was "
                + $"built. git said {git.OnBothStreams}.");
        }

        var sha = git.StandardOutput.Trim();

        // The sha becomes a folder name, so it is read for being one: git's output is this engine's external
        // data like any other (.claude/rules/code-quality.md).
        return sha.Length > 0 && sha.All(char.IsAsciiHexDigit)
            ? sha
            : throw new InvalidOperationException(
                $"git resolved '{commitish}' to '{sha}', which is not a commit sha. Nothing was built.");
    }

    // Each build gets a worktree of its own under a name no other run can be using, so two comparisons that
    // want the same commit at the same time never build in one folder: two builds that share one obj/ leave
    // one of them failing on the econ.dll the other is writing (work/bench-ab/progress.md, T5). Whichever
    // finishes first puts its build under the sha with a single rename; the other finds the name taken and
    // uses what is there, so a half-written build is never visible.
    private string Build(string sha)
    {
        Directory.CreateDirectory(Folder);
        var worktree = Path.Combine(Folder, $"building-{Guid.NewGuid():N}");
        string econ;
        try
        {
            // Not the path asked for: where git made it, which is the point of CheckedOut.
            var made = CheckedOut(sha, worktree);
            econ = Kept(BuiltIn(made, sha), Path.Combine(Folder, sha));
        }
        catch
        {
            // The worktree goes either way, but a failed removal stays unsaid here: the failure on its way
            // out is why the caller has no build, and a second one raised over it would replace that reason
            // with a folder that could not be deleted (work/m4-platform-input/progress.md, T10).
            WhyTheWorktreeIsStillThere(worktree);
            throw;
        }

        return WhyTheWorktreeIsStillThere(worktree) is { } stillThere
            ? throw new InvalidOperationException(stillThere)
            : econ;
    }

    // Checks the commit out and answers where git made the worktree, which is not always where it was asked
    // to: git records a worktree under the path with every link resolved, and the build has to be given that
    // path and not the one this cache spelled. Given a project path spelled through a link, a restore records
    // no project reference at all - measured, `"projectReferences": {}` - so a package the project gets
    // through a project reference never reaches the compile, which then fails on the package's own namespace.
    // That is every base build on macOS, where Path.GetTempPath() answers $TMPDIR under /var, a link to
    // private/var (work/bench-ab/progress.md, T14).
    private string CheckedOut(string sha, string worktree)
    {
        // --detach: the worktree is thrown away, so it takes no branch with it and leaves no branch behind.
        var git = Git("worktree", "add", "--detach", "--quiet", worktree, sha);
        if (git.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"The commit {sha} could not be checked out at '{worktree}': git exited {git.ExitCode} and "
                + $"said {git.OnBothStreams}.");
        }

        // GetFullPath, because git answers with forward slashes on Windows too.
        var top = Git("-C", worktree, "rev-parse", "--show-toplevel");
        var made = top.ExitCode == 0 ? top.StandardOutput.Trim() : string.Empty;
        return made.Length > 0 && Directory.Exists(made)
            ? Path.GetFullPath(made)
            : throw new InvalidOperationException(
                $"git checked the commit {sha} out at '{worktree}' but then would not say where that worktree "
                + $"is: it exited {top.ExitCode} and said {top.OnBothStreams}.");
    }

    // dotnet tells MSBuild to start a helper program per processor, and several such builds side by side take the
    // whole of a PC's memory. Said on the command line, because dotnet's own number wins over a response file's.
    private static string AtMostEightHelpers =>
        FormattableString.Invariant($"-maxcpucount:{Math.Min(8, Environment.ProcessorCount)}");

    // A base build is measured and thrown away, and its commit went through the analyzers when it was made. With
    // them, and no compiler server to keep them warm, one took 151 s on a busy PC; without them it took 38 s.
    private const string WithoutAnalyzers = "-p:RunAnalyzers=false";

    // The folder the build put its output in, which is the whole build and not only the assembly: econ reads
    // its runtime configuration and its dependencies from beside itself.
    private string BuiltIn(string worktree, string sha)
    {
        var project = Path.Combine(worktree, "src", "Mercator.Cli", "Mercator.Cli.csproj");
        var build = new ChildProcess(
            "dotnet",
            [
                "build", project, AtMostEightHelpers, WithoutAnalyzers, "--configuration", Configuration, "--nologo",
                "--verbosity:quiet",
            ])
        {
            In = worktree,
            WithoutMsBuildNodeReuse = true,
        };

        var printed = Run(build);
        if (printed.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"The build of {sha} at '{worktree}' failed: dotnet exited {printed.ExitCode}. Command: "
                + $"{build.CommandLine}. Its errors:{Environment.NewLine}{ErrorsIn(printed)}");
        }

        // The framework the base commit built for is the base commit's business, so it is read off the build
        // rather than assumed: there is one econ under bin/<configuration> and it is in that framework's folder.
        var bin = Path.Combine(worktree, "src", "Mercator.Cli", "bin", Configuration);
        var assemblies = Directory.Exists(bin)
            ? Directory.GetFiles(bin, EconAssembly, SearchOption.AllDirectories)
            : [];
        return assemblies.Length == 1
            ? Path.GetDirectoryName(assemblies[0])!
            : throw new InvalidOperationException(
                $"The build of {sha} at '{worktree}' succeeded but left {assemblies.Length} {EconAssembly} "
                + $"under '{bin}', not one. Command: {build.CommandLine}.");
    }

    // One rename, so the folder under the sha either is not there or is a build that finished. A rename onto
    // a name that is already taken fails, which is how a comparison that lost the race to build the same
    // commit finds out it has nothing to do.
    private static string Kept(string built, string underTheSha)
    {
        try
        {
            Directory.Move(built, underTheSha);
        }
        catch (IOException) when (Directory.Exists(underTheSha))
        {
            // Another run built the same commit while this one was building it. Its build is the one that is
            // kept; this one goes with the worktree it was made in.
        }

        var econ = Path.Combine(underTheSha, EconAssembly);
        return File.Exists(econ)
            ? econ
            : throw new InvalidOperationException(
                $"The build kept at '{underTheSha}' has no {EconAssembly}.");
    }

    // Removes the throwaway worktree and answers why it could not be, or null when it is gone. git takes the
    // folder and its registration away together: a plain delete would leave the registration in the git dir
    // every worktree of the repository shares, and git then refuses to check anything out at that path again
    // (work/bench-ab/progress.md, T5). It answers rather than throws because its caller is as often as not on
    // the way out of a failure that matters more than this one.
    private string? WhyTheWorktreeIsStillThere(string worktree)
    {
        if (!Directory.Exists(worktree))
        {
            return null;
        }

        // --force: the build it was made for left its output and its obj/ behind, which git counts as changes.
        // core.longpaths: on Windows git refuses a path over 260 characters unless it is told to use the long
        // form, so a cache folder deep enough is otherwise what stops the removal - and the repository's own
        // setting is not it, because this has to hold on the owner's PC, where it is unset. git ignores
        // configuration it does not know, so the one command line serves every system.
        var git = Git("-c", "core.longpaths=true", "worktree", "remove", "--force", worktree);
        return git.ExitCode == 0
            ? null
            : $"The throwaway worktree at '{worktree}' could not be removed: git exited {git.ExitCode} and "
                + $"said {git.OnBothStreams}.";
    }

    private Printed Git(params string[] arguments) =>
        Run(new ChildProcess("git", arguments) { In = Repository });

    private Printed Run(ChildProcess child)
    {
        try
        {
            return child.Run(BuildTimeout);
        }
        catch (TimeoutException stuck)
        {
            throw new InvalidOperationException(
                $"Making a base build took longer than {BuildTimeout} and was stopped. Command: "
                + $"{child.CommandLine}.",
                stuck);
        }
    }

    // The build's own error lines, each once: the console logger prints an error where it happened and again
    // in its summary.
    private static string ErrorsIn(Printed printed)
    {
        var errors = (printed.StandardOutput + Environment.NewLine + printed.StandardError)
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Contains(": error ", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (errors.Length == 0)
        {
            return $"none it named as errors. It printed on {printed.OnBothStreams}.";
        }

        var carried = string.Join(Environment.NewLine, errors.Take(MostErrorLinesCarried));
        return errors.Length <= MostErrorLinesCarried
            ? carried
            : $"{carried}{Environment.NewLine}and {errors.Length - MostErrorLinesCarried} more errors.";
    }
}
