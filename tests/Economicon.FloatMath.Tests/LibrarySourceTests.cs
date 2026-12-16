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
        var named = LibrarySources().SelectMany(source => OperationsIn(File.ReadAllText(source)));

        Assert.That(named.Distinct(StringComparer.Ordinal), Is.SubsetOf(AllowedOperations));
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

    /// <summary>
    /// Every source of the library, so a file added later is scanned without anyone remembering to list it.
    /// </summary>
    private static IEnumerable<string> LibrarySources() =>
        Directory.EnumerateFiles(Path.Combine(WorktreeRoot(), "src", "Economicon.FloatMath"), "*.cs")
            .Order(StringComparer.Ordinal);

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
