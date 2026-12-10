// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Analyzers.Tests;

/// <summary>What the log generator makes of one C# source.</summary>
internal static class GeneratedByLogMessages
{
    /// <summary>
    /// Runs the generator over <paramref name="source"/> compiled as a <paramref name="tier"/> assembly (null
    /// for a project that sets no tier). The source need not compile on its own: a declaration the generator
    /// refuses leaves a partial method with no implementation, which is a compile error in itself.
    /// </summary>
    public static GeneratorRun Over(string source, string? tier = null) =>
        GeneratorRun.Of(new LogMessageGenerator(), source, tier);
}
