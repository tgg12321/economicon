// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The library answers the same bits everywhere only because it is built from IEEE 754 addition, subtraction,
/// multiplication, division and comparison, exact conversions and bit reinterpretation, and nothing else: no
/// fused multiply-add, no hardware function, no vector instruction, no native call. The compiler bans
/// <c>Math</c> and <c>MathF</c> in a simulation assembly, but not <c>double.FusedMultiplyAdd</c>, an
/// intrinsic or a platform call, so this reads the sources and names every operation they perform. The one
/// hardware function on the list is the square root, which IEEE 754 requires to be correctly rounded, so
/// every machine returns the same bits for it.
/// </summary>
public partial class LibrarySourceTests
{
    private static readonly string[] TheLibrarysFiles = [
        "FMath.cs",
        "FMath.Logarithms.cs",
        "FMath.Power.cs",
        "FMath.Trigonometry.cs",
        "FMath.InverseTrigonometry.cs",
        "FMath.Single.cs",
    ];

    private static readonly string[] TheFixturesFiles = ["FMath.cs", "FMath.Fused.cs"];

    /// <summary>Folders the build writes into, which hold generated code the library is not written from.</summary>
    private static readonly string[] TheBuildsOwnFolders = ["bin", "obj"];

    private static readonly string TheLibrarysFolder =
        Path.Combine(WorktreeRoot(), "src", "Economicon.FloatMath");

    /// <summary>
    /// Every <c>something.member</c> the sources name. Reinterpreting bits and asking what a double is are
    /// exact; the arithmetic itself is the language's operators, which the scan cannot mistake for a call.
    /// </summary>
    private static readonly string[] AllowedOperations =
    [
        "BitConverter.DoubleToInt64Bits",
        "BitConverter.Int64BitsToDouble",
        "double.IsInfinity",
        "double.IsNaN",
        "double.IsNegative",
        "double.IsPositiveInfinity",
        "double.NaN",
        "double.NegativeInfinity",
        "double.PositiveInfinity",
        "double.Sqrt",
        "float.IsNaN",
        "float.NaN",
        "series.Length",
    ];

    [Test]
    public void EveryOperationTheLibraryNames_IsOneOfTheAllowedOnes()
    {
        Assert.That(OperationsNamedUnder(TheLibrarysFolder), Is.SubsetOf(AllowedOperations));
    }

    // Without this, the test above would pass on a search of the project that found no source at all.
    [Test]
    public void LibrarySources_AreEveryFileTheLibraryIsBuiltFrom()
    {
        Assert.That(LibrarySources().Select(Path.GetFileName), Is.EquivalentTo(TheLibrarysFiles));
    }

    [Test]
    public void TheScan_CatchesTheOperationsThatWouldChangeTheAnswerFromMachineToMachine()
    {
        Assert.That(OperationsIn("        return double.FusedMultiplyAdd(a, b, c);"),
            Does.Contain("double.FusedMultiplyAdd"));
        Assert.That(OperationsIn("        return Vector256.Create(x);"), Does.Contain("Vector256.Create"));
        Assert.That(OperationsIn("        return Sse2.LoadVector128(p);"), Does.Contain("Sse2.LoadVector128"));
        Assert.That(OperationsIn("        return Unsafe.BitCast<long, double>(b);"),
            Does.Contain("Unsafe.BitCast"));
        Assert.That(OperationsIn("        return NativeExponential.Of(x);"),
            Does.Contain("NativeExponential.Of"));
    }

    [Test]
    public void TheScan_LeavesWhatIsAllowedAndWhatIsOnlyWrittenAboutAlone()
    {
        Assert.That(OperationsIn("        var factor = 1.0 + (high + (tail - low));"), Is.Empty);
        Assert.That(OperationsIn("    // The source is work/m2-decimal-math/goal.md, section 4.2."), Is.Empty);
        Assert.That(OperationsIn("    /// <summary>What <see cref=\"Ln2High\"/> leaves out.</summary>"), Is.Empty);
        Assert.That(OperationsIn("namespace Economicon.FloatMath;"), Is.Empty);
        Assert.That(OperationsIn("        return double.NaN;"), Does.Contain("double.NaN"));
    }

    /// <summary>
    /// The scan and the file list both reach a file in a subfolder. They read the top folder alone until
    /// 2026-12-17, so a library file one folder down could call a hardware fused multiply-add with every
    /// source test green; this runs the same two over a fixture tree that has exactly that file.
    /// </summary>
    [Test]
    public void TheScanAndTheFileList_ReachAFileInASubfolder()
    {
        var tree = AFixtureLibraryWithAFusedMultiplyAddInASubfolder();
        try
        {
            Assert.Multiple(() =>
            {
                Assert.That(OperationsNamedUnder(tree), Does.Contain("double.FusedMultiplyAdd"));
                Assert.That(OperationsNamedUnder(tree), Is.Not.SubsetOf(AllowedOperations));
                Assert.That(SourcesUnder(tree).Select(Path.GetFileName), Is.EquivalentTo(TheFixturesFiles));
            });
        }
        finally
        {
            Directory.Delete(tree, recursive: true);
        }
    }

    /// <summary>
    /// The operations <paramref name="source"/> names, leaving out what is written rather than run: a comment
    /// cites a file or a section, and a namespace or using line names a type without calling anything.
    /// </summary>
    private static IEnumerable<string> OperationsIn(string source) =>
        source.Split('\n')
            .Select(line => line.TrimStart())
            .Where(line => !line.StartsWith("//", StringComparison.Ordinal)
                           && !line.StartsWith("namespace ", StringComparison.Ordinal)
                           && !line.StartsWith("using ", StringComparison.Ordinal))
            .SelectMany(line => QualifiedMember().Matches(line))
            .Select(match => $"{match.Groups["holder"].Value}.{match.Groups["member"].Value}");

    /// <summary>The operations every source under <paramref name="folder"/> names, each one once.</summary>
    private static IEnumerable<string> OperationsNamedUnder(string folder) =>
        SourcesUnder(folder)
            .SelectMany(source => OperationsIn(File.ReadAllText(source)))
            .Distinct(StringComparer.Ordinal);

    /// <summary>
    /// Every source of the library, so a file added later is scanned without anyone remembering to list it.
    /// </summary>
    private static IEnumerable<string> LibrarySources() => SourcesUnder(TheLibrarysFolder);

    /// <summary>
    /// Every C# file under <paramref name="folder"/>, whatever folder it sits in, minus the build's own
    /// output, which the SDK's source glob leaves out too. tests/Economicon.Quality.Tests/EngineSources.cs
    /// reads an engine project the same way.
    /// </summary>
    private static IEnumerable<string> SourcesUnder(string folder) =>
        Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
            .Where(source => !TheBuildsOwnFolders.Contains(FolderHolding(source, folder), StringComparer.Ordinal))
            .Order(StringComparer.Ordinal);

    /// <summary>The folder directly under <paramref name="root"/> a file sits in, or the file itself.</summary>
    private static string FolderHolding(string source, string root) =>
        Path.GetRelativePath(root, source).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];

    /// <summary>
    /// A library tree shaped like the real one with one folder more, holding the file the adversary's probe
    /// added. It lives under the repo's git-ignored tmp/, so nothing is written outside the worktree.
    /// </summary>
    private static string AFixtureLibraryWithAFusedMultiplyAddInASubfolder()
    {
        var tree = Path.Combine(WorktreeRoot(), "tmp", "float-math-sources", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(tree, "Kernels"));
        File.WriteAllText(Path.Combine(tree, "FMath.cs"), "    public static double Twice(double x) => x + x;\n");
        File.WriteAllText(
            Path.Combine(tree, "Kernels", "FMath.Fused.cs"),
            "    public static double Fused(double a, double b, double c)\n"
            + "        => double.FusedMultiplyAdd(a, b, c);\n");

        return tree;
    }

    private static string WorktreeRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Economicon.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
               ?? throw new InvalidOperationException("The solution's own folder is not above the build output.");
    }

    /// <summary>A member reached through a type or a value: the only shape a call out of the library takes.</summary>
    [GeneratedRegex(@"(?<holder>[A-Za-z_][A-Za-z0-9_]*)\s*\.\s*(?<member>[A-Za-z_][A-Za-z0-9_]*)",
        RegexOptions.None, 1000)]
    private static partial Regex QualifiedMember();
}
