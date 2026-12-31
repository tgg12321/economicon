// SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;

namespace Mercator.Quality.Tests;

/// <summary>
/// The packages this checkout ships, packed into a folder that is a NuGet feed: a project outside the
/// repository restores the engine from it with no network and no path into the checkout. One pack serves
/// every fixture that needs the packages, because it builds the whole solution from cold.
/// </summary>
/// <remarks>
/// The pack runs on a copy of the worktree, not in it: the determinism analyzer is the one project whose
/// output the shared settings pin to the checkout's own artifacts folder, whatever else a build redirects, so
/// packing here would rewrite the analyzer other fixtures are compiling against.
/// </remarks>
internal sealed class PackedFeed : IDisposable
{
    // Packing the solution builds all of it from cold in the copy: about two minutes on the owner's PC, so
    // ten means something is stuck.
    private static readonly TimeSpan PackTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(10));

    // The fixtures that read the packages run in parallel, and whichever asks first does the pack.
    private static readonly Lazy<Task<PackedFeed>> OnePack = new(PackAsync);

    private readonly RepoCopy _copy;

    private PackedFeed(
        RepoCopy copy, string folder, string dependencyFolder, Dictionary<string, string> packages)
    {
        _copy = copy;
        Folder = folder;
        DependencyFolder = dependencyFolder;
        Packages = packages;
    }

    /// <summary>The feed folder, holding one <c>.nupkg</c> per shipped package.</summary>
    public string Folder { get; }

    /// <summary>
    /// A second feed folder, holding the packages the engine itself depends on, so that a restore from
    /// <see cref="Folder"/> needs nothing else.
    /// </summary>
    public string DependencyFolder { get; }

    /// <summary>Every shipped package by ID, each as the path of its <c>.nupkg</c>.</summary>
    public IReadOnlyDictionary<string, string> Packages { get; }

    /// <summary>The copy of the worktree the pack ran in.</summary>
    public string PackedIn => _copy.Root;

    /// <summary>
    /// The one pack of this run, made on the first call. The task is shared, so a second fixture asking
    /// while the pack is running waits for it rather than starting another.
    /// </summary>
    public static Task<PackedFeed> OfThisCheckoutAsync() => OnePack.Value;

    /// <summary>Removes the pack at the end of the run; nothing at all if no fixture asked for one.</summary>
    public static void Release()
    {
        if (OnePack is { IsValueCreated: true, Value.IsCompletedSuccessfully: true })
        {
            OnePack.Value.Result.Dispose();
        }
    }

    /// <summary>What a package's own metadata says under <paramref name="field"/>.</summary>
    public static string Metadata(string package, string field)
    {
        using var archive = ZipFile.OpenRead(package);
        var nuspec = archive.Entries.Single(entry => entry.FullName.EndsWith(".nuspec", StringComparison.Ordinal));
        using var content = nuspec.Open();
        return XDocument
            .Load(content)
            .Descendants()
            .Single(element => string.Equals(element.Name.LocalName, field, StringComparison.Ordinal))
            .Value;
    }

    public void Dispose() => _copy.Dispose();

    private static async Task<PackedFeed> PackAsync()
    {
        var copy = await RepoCopy.CreateAsync();
        var folder = Path.Combine(copy.Root, "packages");
        using var turn = await BuildTurns.ForALongRun.TakeAsync();
        var pack = await Command.RunAsync(
            copy.Root,
            PackTimeout,
            "dotnet",
            "pack",
            copy.PathOf("Mercator.slnx"),
            DotnetBuild.AtMostTheHelpersAllowed,
            "--nologo",
            "--configuration",
            ConfigurationTheseTestsWereBuiltIn,
            "--output",
            folder);

        if (pack.ExitCode != 0)
        {
            copy.Dispose();
            throw new InvalidOperationException($"The pack of the shipped packages failed:\n{pack.Output}");
        }

        var dependencies = Path.Combine(copy.Root, "dependencies");
        CopyTheEnginesDependencies(copy, dependencies);

        return new PackedFeed(
            copy,
            folder,
            dependencies,
            Directory
                .EnumerateFiles(folder, "*.nupkg")
                .ToDictionary(package => Metadata(package, "id"), package => package, StringComparer.Ordinal));
    }

    /// <summary>
    /// Fills <see cref="DependencyFolder"/> with the packages the engine's own restore resolved, copied out
    /// of this machine's package folders.
    /// </summary>
    /// <remarks>
    /// A build outside the repository must not be allowed to fall back on the machine's package cache: it
    /// can hold a pack of the same version from an earlier run, and NuGet reads a fallback folder before any
    /// source, so the stale copy would shadow the feed without a word. The feed therefore carries everything,
    /// and what it has to carry is read from the restore the engine's own build resolved, where a list
    /// written by hand would drift.
    /// </remarks>
    private static void CopyTheEnginesDependencies(RepoCopy copy, string folder)
    {
        Directory.CreateDirectory(folder);
        using var assets = JsonDocument.Parse(
            // Mercator.Mods, because the kit's reference graph runs from there: it brings the simulation
            // half through Mercator.Sim and the presentation half through Mercator.UI, so one restore
            // names every package a mod of either kind resolves (work/m7-idle-mods/progress.md, T8).
            File.ReadAllText(copy.PathOf("src/Mercator.Mods/obj/project.assets.json")));

        var packageFolders = assets
            .RootElement.GetProperty("packageFolders")
            .EnumerateObject()
            .Select(packageFolder => packageFolder.Name)
            .ToArray();

        foreach (var library in assets.RootElement.GetProperty("libraries").EnumerateObject())
        {
            if (library.Value.GetProperty("type").GetString() is not "package")
            {
                continue;
            }

            // The identifier and version the package is installed under, in NuGet's own lower case.
            var installed = library.Value.GetProperty("path").GetString()!;
            var package = packageFolders
                .Select(packageFolder => Path.Combine(packageFolder, installed))
                .Where(Directory.Exists)
                .SelectMany(installation => Directory.EnumerateFiles(installation, "*.nupkg"))
                .FirstOrDefault();

            if (package is not null)
            {
                File.Copy(package, Path.Combine(folder, Path.GetFileName(package)));
            }
        }
    }

    // Debug while a developer iterates, Release in the full check: packing in the configuration the test host
    // was built in keeps a pack off work the gate's own build has already done.
    private static string ConfigurationTheseTestsWereBuiltIn =>
        new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
}
