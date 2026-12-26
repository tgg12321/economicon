// SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;
using Economicon.Content;
using Economicon.Content.Tests;

namespace Economicon.Mods.Tests;

/// <summary>
/// Pack folders built out of the stand-in mods for a test to load. The assemblies are built by the solution
/// and copied into pack folders beside the tests, never referenced, so a test reads their bytes the way any
/// other file's and never knows one of their types at compile time.
/// </summary>
internal static class StandInPacks
{
    public const string Lockstep = "TestMod";

    public const string Authority = "TestMod.Authority";

    public const string NoDeclaration = "TestMod.NoDeclaration";

    public const string BadDeclaration = "TestMod.BadDeclaration";

    public const string Presentation = "TestMod.Presentation";

    /// <summary>A presentation assembly whose declaration names a type that cannot be a pack's screens.</summary>
    public const string BadScreens = "TestMod.BadScreens";

    /// <summary>A presentation assembly whose screens throw where they are made.</summary>
    public const string ScreensThatThrow = "TestMod.ScreensThrow";

    public const string Shelf = "TestMod.Shelf";

    public const string WideShelf = "TestMod.WideShelf";

    public const string NeedsLibrary = "TestMod.NeedsLibrary";

    /// <summary>
    /// A mod whose private library nothing touches until its module registers into a world, which is long
    /// after the modules were made and the packs were closed.
    /// </summary>
    public const string LateLibrary = "TestMod.LateLibrary";

    /// <summary>A mod whose one module throws when it is made.</summary>
    public const string ThrowsWhenMade = "TestMod.Throws";

    /// <summary>
    /// A mod built against a member only the first build of the stand-in library has, so a pack shipping the
    /// second build hands it a library without the member its code asks for.
    /// </summary>
    public const string NeedsWithdrawn = "TestMod.NeedsWithdrawn";

    /// <summary>The file name both builds of the stand-in private library carry.</summary>
    public const string LibraryFile = "TestLibrary.dll";

    /// <summary>
    /// The stand-in mod that is built twice under one assembly name, declaring one module at one version in
    /// both builds: the modder who rebuilt a mod without touching its version.
    /// </summary>
    public const string Rebuilt = "TestMod.Rebuilt";

    /// <summary>A pack folder carrying one stand-in mod, which the manifest says runs in the simulation.</summary>
    public static string CodePackAt(TestFolder folder, string id, string mod, string? dependencies = null) =>
        CodePackAt(folder, id, [(mod, PackAssemblyRuns.Simulation)], dependencies);

    /// <summary>A pack folder carrying each of <paramref name="mods"/>, in the order the manifest names them.</summary>
    public static string CodePackAt(
        TestFolder folder,
        string id,
        (string Mod, PackAssemblyRuns Runs)[] mods,
        string? dependencies = null)
    {
        foreach (var (mod, _) in mods)
        {
            folder.WriteBytes($"{id}/{FileOf(mod)}", File.ReadAllBytes(TheStandInMod(mod)));
        }

        folder.Write($"{id}/{PackManifest.FileName}", Manifest(id, mods, dependencies));
        return folder.PathOf(id);
    }

    /// <summary>
    /// A pack folder carrying one build of <see cref="Rebuilt"/>, under the file name both builds share, so
    /// two such packs differ in nothing a manifest or a module says.
    /// </summary>
    /// <param name="folder">The folder the pack is built in.</param>
    /// <param name="id">The pack's ID, which both packs of a pair may as well share.</param>
    /// <param name="build">Which build to put in the pack: <c>one</c> or <c>two</c>.</param>
    public static string RebuiltCodePackAt(TestFolder folder, string id, string build)
    {
        folder.WriteBytes($"{id}/{FileOf(Rebuilt)}", File.ReadAllBytes(TheRebuild(build)));
        folder.Write($"{id}/{PackManifest.FileName}", Manifest(id, [(Rebuilt, PackAssemblyRuns.Simulation)], null));
        return folder.PathOf(id);
    }

    /// <summary>A pack folder with a manifest and nothing else: a pack that says it carries no code.</summary>
    public static string ContentPackAt(TestFolder folder, string id, string? dependencies = null)
    {
        folder.Write($"{id}/{PackManifest.FileName}", Manifest(id, [], dependencies));
        return folder.PathOf(id);
    }

    /// <summary>
    /// Puts one build of the stand-in private library inside a pack folder, beside the mod that was
    /// built against it. The manifest never names it: a private library is not an assembly a run starts,
    /// it is one the pack's own code asks for.
    /// </summary>
    public static void LibraryInPackAt(TestFolder folder, string id, string build) =>
        folder.WriteBytes($"{id}/code/{LibraryFile}", File.ReadAllBytes(TheStandInLibrary(build)));

    /// <summary>
    /// The pack folder of this ID zipped up beside it, which a run must load exactly as it loads the folder.
    /// A zip pack holds its files open only while the pack is, so it is the shape that shows whether the
    /// loader took what it needed while it still could.
    /// </summary>
    public static string ZippedUp(TestFolder folder, string id)
    {
        var zipped = folder.PathOf($"{id}.zip");
        ZipFile.CreateFromDirectory(folder.PathOf(id), zipped);
        return zipped;
    }

    /// <summary>Where a stand-in mod sits inside its pack: the path its manifest carries.</summary>
    public static string FileOf(string mod) => $"code/{mod}.dll";

    /// <summary>The file a test deletes to show the loader never opened it.</summary>
    public static string PathInsidePackOf(TestFolder folder, string id, string mod) =>
        folder.PathOf($"{id}/{FileOf(mod)}");

    private static string TheStandInMod(string mod) =>
        Path.Combine(AppContext.BaseDirectory, "packs", mod, "code", $"{mod}.dll");

    private static string TheRebuild(string build) =>
        Path.Combine(AppContext.BaseDirectory, "rebuilds", build, $"{Rebuilt}.dll");

    private static string TheStandInLibrary(string build) =>
        Path.Combine(AppContext.BaseDirectory, "libraries", build, LibraryFile);

    private static string Manifest(string id, (string Mod, PackAssemblyRuns Runs)[] mods, string? dependencies)
    {
        var named = mods.Select(assembly =>
            $$"""{ "path": "{{FileOf(assembly.Mod)}}", "runs": "{{NameOf(assembly.Runs)}}" }""");
        return $$"""
        {
          "id": "{{id}}",
          "version": "1.0.0",
          "gameVersions": "(,)",
          "dependencies": [{{(dependencies is null ? string.Empty : $"\"{dependencies}\"")}}],
          "carriesCode": {{(mods.Length == 0 ? "false" : "true")}},
          "assemblies": [{{string.Join(", ", named)}}]
        }
        """;
    }

    private static string NameOf(PackAssemblyRuns runs) =>
        runs == PackAssemblyRuns.Presentation ? "presentation" : "simulation";
}
