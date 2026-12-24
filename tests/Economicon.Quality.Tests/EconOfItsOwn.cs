// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.Loader;

namespace Economicon.Quality.Tests;

/// <summary>
/// The built econ, loaded into a load context of its own and run in this process. What a verb pulls in is a
/// fact about a process, so a test that reads it needs a process, or a context, whose loads are that verb's
/// own doing: in a whole run of this assembly, other fixtures have the engine's presentation assemblies in
/// the default context long before this one runs (work/m5-layout-files/progress.md, T12). Every engine
/// assembly the verb reaches is loaded here instead, so <see cref="Loaded"/> names what this run of the verb
/// loaded and nothing another fixture did.
/// </summary>
internal sealed class EconOfItsOwn : AssemblyLoadContext
{
    // The econ this project's build left beside these tests, in the same configuration, which is the one
    // EconProcessTests starts as a process.
    private static readonly string TheAssembly = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private readonly AssemblyDependencyResolver _asEconIsBuilt = new(TheAssembly);

    private readonly MethodInfo _run;

    /// <summary>
    /// Loads that econ and finds its entry point. Trimming is declared rather than suppressed: a trimmed
    /// build could not load an assembly nothing references, and no test in this project is trimmed.
    /// </summary>
    [RequiresUnreferencedCode("Loads the built econ beside these tests and reflects over its entry point.")]
    public EconOfItsOwn()
        : base("econ of its own", isCollectible: false)
    {
        _run = LoadFromAssemblyPath(TheAssembly).GetType("Economicon.Cli.Program", throwOnError: true)!
            .GetMethod("Run", [typeof(string[]), typeof(TextWriter), typeof(TextWriter)])!;
    }

    /// <summary>The assemblies this context has loaded, by simple name.</summary>
    public IReadOnlyList<string> Loaded =>
        [.. Assemblies.Select(assembly => assembly.GetName().Name ?? string.Empty)];

    /// <summary>Runs one command line, as <c>econ</c> runs it, and returns its exit code.</summary>
    [RequiresUnreferencedCode("Calls the entry point of the econ this context loaded.")]
    public int Run(string[] arguments, TextWriter output, TextWriter error) =>
        (int)_run.Invoke(null, [arguments, output, error])!;

    // The engine's own assemblies are the ones econ.deps.json names, so each is loaded here from the folder
    // econ was built into. The framework's are not in that file, resolve to null and come from the default
    // context, which is what keeps TextWriter and string[] one type each across the call above.
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026:RequiresUnreferencedCode",
        Justification = "A context's own resolution cannot be declared: AssemblyLoadContext.Load carries no "
            + "such annotation, so an override may not either. The callers that reach it are declared "
            + "instead (the constructor and Run above), and no test of this project is trimmed.")]
    protected override Assembly? Load(AssemblyName assemblyName) =>
        _asEconIsBuilt.ResolveAssemblyToPath(assemblyName) is { } path ? LoadFromAssemblyPath(path) : null;
}
