// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// The reference, and the arguments put through the library, are only worth measuring with if they owe
/// nothing to the runtime's own mathematics, which is the very thing under test. This reads their sources and
/// says so.
/// </summary>
public partial class ReferenceSourceTests
{
    private static readonly string[] TheFilesScanned =
    [
        "Arguments.cs",
        "SingleArguments.cs",
        "Real.cs",
        "AccuracyReference.cs",
        "AccuracyReference.Series.cs",
        "KnownValues.cs",
    ];

    [TestCaseSource(nameof(ReferenceSources))]
    public void EveryFileTheTestsMeasureWith_CallsNothingOfTheRuntimesOwnMathematics(string source)
    {
        Assert.That(RuntimeMathematics().IsMatch(File.ReadAllText(source)), Is.False);
    }

    [Test]
    public void ReferenceSources_AreEveryFileTheTestsMeasureWith()
    {
        Assert.That(ReferenceSources().Select(Path.GetFileName), Is.EquivalentTo(TheFilesScanned));
    }

    [Test]
    public void TheScan_CatchesACallAndLeavesTheProjectsOwnNamesAlone()
    {
        Assert.That(RuntimeMathematics().IsMatch("var y = Math.Sin(x);"), Is.True);
        Assert.That(RuntimeMathematics().IsMatch("return MathF.Cos(x);"), Is.True);
        Assert.That(RuntimeMathematics().IsMatch("const double Pi = System.Math.PI;"), Is.True);
        Assert.That(RuntimeMathematics().IsMatch("namespace Economicon.FloatMath.Tests;"), Is.False);
        Assert.That(RuntimeMathematics().IsMatch("return DMath.Sin(x);"), Is.False);
    }

    /// <summary>
    /// Every source of this project that is not itself a test, so a file added later is scanned without
    /// anyone remembering to list it.
    /// </summary>
    private static IEnumerable<string> ReferenceSources() =>
        Directory.EnumerateFiles(ProjectDirectory(), "*.cs")
            .Where(file => !file.EndsWith("Tests.cs", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

    private static string ProjectDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null
               && !File.Exists(Path.Combine(directory.FullName, "Economicon.FloatMath.Tests.csproj")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
               ?? throw new InvalidOperationException("The test project's own folder is not above the build output.");
    }

    /// <summary>
    /// A call into <c>Math</c> or <c>MathF</c>. The word boundary is what keeps the project's own
    /// <c>FloatMath</c> namespace and the engine's <c>DMath</c> out of it.
    /// </summary>
    [GeneratedRegex(@"\bMath\s*\.|\bMathF\s*\.|System\s*\.\s*Math", RegexOptions.None, 1000)]
    private static partial Regex RuntimeMathematics();
}
