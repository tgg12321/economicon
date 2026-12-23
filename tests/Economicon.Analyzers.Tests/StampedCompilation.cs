// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// One C# source compiled in memory, carrying the tier the way a real build gives it: as the
/// <c>[SimAssembly]</c> stamp quality/Economicon.props writes into the generated assembly info.
/// </summary>
internal static class StampedCompilation
{
    /// <summary>
    /// <paramref name="source"/> compiled as a <paramref name="tier"/> assembly, or with no stamp at all when
    /// <paramref name="tier"/> is null, also referencing <paramref name="alsoReferencing"/>, for a source
    /// that names a type another assembly compiled. A compile error throws: nothing can be read from source
    /// the compiler never understood.
    /// </summary>
    public static Compilation Of(string source, string? tier, params MetadataReference[] alsoReferencing)
    {
        var compilation = EvenIfItDoesNotCompile(source, tier, alsoReferencing);
        var broken = compilation.GetDiagnostics().Where(IsError).ToArray();

        return broken.Length == 0
            ? compilation
            : throw new InvalidOperationException(
                $"The source does not compile, so nothing can be read from it: {string.Join("; ", broken)}");
    }

    /// <summary>
    /// The same compilation without that check, for the generator's tests: a declaration the generator
    /// refuses leaves a partial method with no implementation, so the source it refuses cannot compile, and
    /// what the generator reported is exactly what those tests read.
    /// </summary>
    public static Compilation EvenIfItDoesNotCompile(
        string source, string? tier, params MetadataReference[] alsoReferencing)
    {
        // The stamp is its own syntax tree, as it is its own generated file in a real build, so a source that
        // opens with a using directive is compiled exactly as it was written.
        SyntaxTree[] trees = tier is null
            ? [CSharpSyntaxTree.ParseText(source)]
            : [CSharpSyntaxTree.ParseText(source), Stamp(tier)];

        return CSharpCompilation.Create(
            "Scratch",
            trees,
            [.. References, .. alsoReferencing],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    /// <summary>
    /// <paramref name="compilation"/> with the tier's stamp added, for a test that has to read a compilation
    /// something else built, a generator's own output among it, as simulation code.
    /// </summary>
    public static Compilation AsTier(Compilation compilation, string tier) =>
        compilation.AddSyntaxTrees(Stamp(tier));

    private static SyntaxTree Stamp(string tier) =>
        CSharpSyntaxTree.ParseText($"[assembly: Economicon.Core.SimAssembly(Economicon.Core.SimTier.{tier})]");

    private static bool IsError(Diagnostic diagnostic) => diagnostic.Severity == DiagnosticSeverity.Error;

    // What analyzed source may name: the framework, the engine and the logging API the engine's public
    // surface uses. Taken from the assemblies this test host itself runs against, so no reference assembly
    // has to be found on disk, and built once, because creating a reference reads the file. The compiler,
    // the test framework and the other tools beside them are left out: a reference costs time to read and
    // no scratch source names one.
    private static readonly MetadataReference[] References =
        [.. ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "")
            .Split(Path.PathSeparator)
            .Where(IsReferenceable)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];

    private static bool IsReferenceable(string path)
    {
        var file = Path.GetFileName(path);

        return file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            && (file.StartsWith("System.", StringComparison.Ordinal)
                || file.StartsWith("Economicon.", StringComparison.Ordinal)
                || file.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal)
                || file.Equals("netstandard.dll", StringComparison.Ordinal)
                || file.Equals("mscorlib.dll", StringComparison.Ordinal));
    }
}
