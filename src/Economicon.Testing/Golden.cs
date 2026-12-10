// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Economicon.Testing;

/// <summary>
/// Compares text a test produced with a committed golden file, <c>&lt;name&gt;.verified.txt</c> beside the
/// test's source file, so a format that must stay the same on every machine is frozen in the repo.
/// </summary>
public static class Golden
{
    /// <summary>
    /// Fails the test unless <paramref name="actual"/> is exactly the text of the golden file. On a
    /// difference, or with no golden file, what the test produced is left in <c>&lt;name&gt;.received.txt</c>
    /// beside it; the golden file itself is never written.
    /// </summary>
    /// <param name="actual">The text the test produced, with <c>\n</c> line ends.</param>
    /// <param name="name">The golden file's name without <c>.verified.txt</c>.</param>
    /// <param name="testFile">The test's source file; the compiler fills it in.</param>
    /// <exception cref="AssertionException">The text differs from the golden file, or there is none.</exception>
    public static void Verify(string actual, string name, [CallerFilePath] string testFile = "")
    {
        ArgumentNullException.ThrowIfNull(actual);
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentException.ThrowIfNullOrEmpty(testFile);

        var folder = Path.GetDirectoryName(testFile)
            ?? throw new ArgumentException($"'{testFile}' has no folder to look for a golden file in.", nameof(testFile));
        var verifiedFile = Path.Combine(folder, name + ".verified.txt");
        var receivedFile = Path.Combine(folder, name + ".received.txt");

        if (!File.Exists(verifiedFile))
        {
            File.WriteAllText(receivedFile, actual);
            throw new AssertionException(
                $"There is no golden file {verifiedFile}. What the test produced is in {receivedFile}: check it "
                + "by hand and commit it under the golden file's name.");
        }

        var verified = File.ReadAllText(verifiedFile);
        if (string.Equals(verified, actual, StringComparison.Ordinal))
        {
            return;
        }

        File.WriteAllText(receivedFile, actual);
        throw new AssertionException(
            $"{DescribeFirstDifference(verified, actual)} in golden file {verifiedFile}. What the test produced "
            + $"is in {receivedFile}. A golden file freezes a format: change it only when the change is meant.");
    }

    private static string DescribeFirstDifference(string verified, string actual)
    {
        var verifiedLines = verified.Split('\n');
        var actualLines = actual.Split('\n');
        var line = 0;
        while (line < verifiedLines.Length
            && line < actualLines.Length
            && string.Equals(verifiedLines[line], actualLines[line], StringComparison.Ordinal))
        {
            line++;
        }

        return FormattableString.Invariant(
            $"Line {line + 1} is {QuoteLine(verifiedLines, line)} but the test produced {QuoteLine(actualLines, line)}");
    }

    private static string QuoteLine(string[] lines, int line) =>
        line < lines.Length ? $"'{lines[line]}'" : "no such line";
}
