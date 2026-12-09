// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// Compiles one throwaway source before any test runs. The first compilation in a process costs about a
/// second, all of it the compiler being loaded and jitted, and every one after it a few milliseconds; paid
/// here, that cost belongs to the harness rather than to whichever test happened to run first.
/// </summary>
[SetUpFixture]
public class CompilerWarmUp
{
    private const string Nothing = """
        namespace WarmUp;

        internal static class Empty;
        """;

    // Stamped, so the engine's metadata is read here too and not in the first test that needs a tier.
    [OneTimeSetUp]
    public void CompileOnce() => StampedCompilation.Of(Nothing, tier: "L");
}
