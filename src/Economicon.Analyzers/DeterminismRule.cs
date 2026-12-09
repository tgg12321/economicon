// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;

namespace Economicon.Analyzers;

/// <summary>
/// What the six determinism rules of design section 5 share: the category a build groups them under, and how
/// a rule is described to the compiler. Each rule is an error by its own default severity and on by default,
/// because a simulation assembly that is not the same on every machine is broken rather than untidy.
/// </summary>
internal static class DeterminismRule
{
    /// <summary>The category every rule reports under, so a build output groups them together.</summary>
    public const string Category = "Determinism";

    /// <summary>
    /// A rule with <paramref name="id"/>, the one-line <paramref name="title"/> a build lists it by, and the
    /// <paramref name="message"/> format a report fills in with what it found.
    /// </summary>
    public static DiagnosticDescriptor Describe(string id, string title, string message) =>
        new(id, title, message, Category, DiagnosticSeverity.Error, isEnabledByDefault: true);
}
