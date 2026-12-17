// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>A one-file project, written to a scratch folder for a test to build.</summary>
internal static class FixtureProject
{
    /// <summary>A fixture build takes about 2 s; a minute means something is stuck.</summary>
    public static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(1));

    /// <summary>
    /// The framework the engine's shared settings target, and so the folder the output lands in. Kept in step
    /// with <c>TargetFramework</c> in quality/Economicon.props by hand: when that moves, a test looking for a
    /// built file fails saying the file is not there, which is not the reason.
    /// </summary>
    public const string TargetFramework = "net10.0";

    private const string ProjectName = "Fixture";

    /// <summary>
    /// The determinism rules and the log generator, as the assembly the gate's own build left in this
    /// checkout. Named here for the same reason Economicon.Core.dll is: a fixture build never builds into
    /// src/, and dozens of them run at once, in a process each. quality/Economicon.props gives a project that
    /// names this file the rules without building them (EconomiconAnalyzersAssembly).
    /// </summary>
    public static string RulesAssembly
    {
        get
        {
            var assembly = Path.Combine(Worktree.Root, "artifacts", "Economicon.Analyzers.dll");

            return File.Exists(assembly)
                ? assembly
                : throw new InvalidOperationException(
                    $"The determinism rules are not built: nothing is at {assembly}. Build the solution "
                    + "first; the gate does, and a fixture build is given the built file rather than the "
                    + "project.");
        }
    }

    /// <summary>
    /// Writes the project and returns its path. <paramref name="simTier"/> null means no tier;
    /// <paramref name="executable"/> makes it a program, which is what gets a runtimeconfig.json.
    /// </summary>
    public static string Write(
        ScratchFolder folder,
        string? simTier,
        string source,
        bool referencesCore = true,
        bool executable = false,
        bool referencesFloatMath = false)
    {
        folder.Write($"{ProjectName}.cs", source);
        var tier = simTier is null ? "" : $"<EconomiconSimTier>{simTier}</EconomiconSimTier>";
        var rules = $"<EconomiconAnalyzersAssembly>{RulesAssembly}</EconomiconAnalyzersAssembly>";
        var outputType = executable ? "<OutputType>Exe</OutputType>" : "";

        // The tier stamp needs Economicon.Core. It is referenced as the built file beside these tests, so a
        // fixture build never builds into src/. Core's public API uses the logging package's types, which a
        // project reference would bring along, so that assembly is referenced the same way.
        var core = Path.Combine(AppContext.BaseDirectory, "Economicon.Core.dll");
        var logging = Path.Combine(AppContext.BaseDirectory, "Microsoft.Extensions.Logging.Abstractions.dll");
        // The float math library, for a fixture that calls it. Referenced as the built file beside these
        // tests for the same reason Economicon.Core is.
        var library = Path.Combine(AppContext.BaseDirectory, "Economicon.FloatMath.dll");
        var floatMath = referencesFloatMath
            ? $"""<Reference Include="Economicon.FloatMath" HintPath="{library}" />"""
            : "";
        var reference = referencesCore
            ? $"""
                <Reference Include="Economicon.Core" HintPath="{core}" />
                <Reference Include="Microsoft.Extensions.Logging.Abstractions" HintPath="{logging}" />
                """
            : "";
        return folder.Write($"{ProjectName}.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                {outputType}
                {tier}
                {rules}
              </PropertyGroup>
              <ItemGroup>
                {reference}
                {floatMath}
              </ItemGroup>
            </Project>
            """);
    }

    /// <summary>
    /// The runtime settings the SDK wrote for the built program, in <c>dotnet build</c>'s default
    /// configuration. Only a project that produces one of these carries a runtime setting out to the runtime.
    /// </summary>
    public static string RuntimeConfigPath(ScratchFolder folder) => BuiltFile(folder, ".runtimeconfig.json");

    /// <summary>
    /// The assembly the SDK built, which is what a program of it is started as: <c>dotnet &lt;this&gt;</c>
    /// runs it under the <c>dotnet</c> on the path, while the launcher built beside it looks for a globally
    /// installed runtime (EconProcessTests).
    /// </summary>
    public static string BuiltProgramPath(ScratchFolder folder) => BuiltFile(folder, ".dll");

    private static string BuiltFile(ScratchFolder folder, string suffix) =>
        Path.Combine(folder.Root, "bin", "Debug", TargetFramework, ProjectName + suffix);
}
