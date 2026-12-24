// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// One place in the engine hands the runtime bytes to run: src/Economicon.Mods
/// (work/m6-mod-loader/goal.md, Done when, "One place loads code"). A second project loading an assembly
/// would be a second set of rules for a mod's code - its own engine copy, its own refusals, its own trimming
/// and native-build holes - and the sandboxing note in docs/design section 7.1 would stop being true of the
/// whole engine. The scan is textual because the rule is about which project may name these members at all,
/// which is what a reader of the source checks too.
/// </summary>
public class AssemblyLoadingStaysInTheLoaderTests
{
    private const string TheLoader = "Economicon.Mods";

    // Every way the runtime turns a file or a block of bytes into code this process can call. Both forms of
    // each context member are listed because the loader calls its own inherited ones with no receiver.
    private static readonly string[] TheRuntimesAssemblyLoading =
    [
        "AssemblyLoadContext",
        "Assembly.Load",
        "Assembly.ReflectionOnlyLoad",
        "Assembly.UnsafeLoadFrom",
        // The current domain's own two ways of running code, and not the domain itself: the crash guard
        // reaches it for the unhandled-error event, which hands the runtime nothing to run
        // (src/Economicon.Reports/CrashGuard.cs).
        "AppDomain.CurrentDomain.Load",
        "AppDomain.CurrentDomain.ExecuteAssembly",
        "LoadFromStream(",
        "LoadFromAssemblyPath(",
        "LoadFromAssemblyName(",
        "LoadFromNativeImagePath(",
        "LoadUnmanagedDllFromPath(",
    ];

    [Test]
    public void EngineSources_OfEveryProjectButTheLoader_NameNoneOfTheRuntimesAssemblyLoading()
    {
        Assert.That(LinesLoadingAssembliesIn(EveryEngineProjectBut(TheLoader)), Is.Empty);
    }

    // Without this, the test above would pass on a search that matched nothing at all: a scan pointed at the
    // wrong folder, or one whose tokens no longer name what the runtime calls these members.
    [Test]
    public void TheLoadersOwnSources_NameTheRuntimesAssemblyLoading()
    {
        Assert.That(LinesLoadingAssembliesIn([TheLoader]), Is.Not.Empty);
    }

    private static string[] EveryEngineProjectBut(string project) =>
        [.. Directory.EnumerateDirectories(Path.Combine(Worktree.Root, "src"))
            .Select(Path.GetFileName)
            .OfType<string>()
            .Where(name => !string.Equals(name, project, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)];

    // Every source line of those projects that names one of the members, each with its file and line in
    // front so a failure says where to look.
    private static string[] LinesLoadingAssembliesIn(string[] projects) =>
        [.. projects
            .SelectMany(EngineSources.Of)
            .SelectMany(path => EngineSources.Text(path).ReplaceLineEndings("\n").Split('\n')
                .Select((line, index) => (Line: line, Number: index + 1))
                .Where(line => TheRuntimesAssemblyLoading
                    .Any(member => line.Line.Contains(member, StringComparison.Ordinal)))
                .Select(line => $"{path}:{line.Number}: {line.Line.Trim()}"))];
}
