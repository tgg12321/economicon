// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// How every verb puts a <c>--json</c> answer on its output: the JSON and then the one byte a line ends
/// with, and never the newline the writer or the platform would choose. CI compares these lines between
/// Windows, Linux, macOS and the native build byte for byte (work/m0-build-guarantees/summary.md).
/// </summary>
internal static class JsonAnswer
{
    private const char LineFeed = '\n';

    public static void Write(TextWriter output, string json)
    {
        output.Write(json);
        output.Write(LineFeed);
    }
}
