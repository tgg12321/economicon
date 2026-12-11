// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>The JSON lines a log wrote to a stream, one string each, for a test to read.</summary>
internal static class LoggedLines
{
    public static string[] Of(MemoryStream written) =>
        new StreamReader(new MemoryStream(written.ToArray())).ReadToEnd()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
