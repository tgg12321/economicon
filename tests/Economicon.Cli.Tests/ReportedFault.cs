// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Cli.Tests;

/// <summary>
/// One fault as <c>econ content validate --json</c> reports it, read out of the verb's own output so that
/// what a test compares is what a modder would see (.claude/rules/visibility.md).
/// </summary>
internal sealed record ReportedFault(
    string Kind, string Stage, string Pack, string Path, int Line, int Column, string Message, string[] Ids)
{
    public static ReportedFault Of(JsonElement fault) => new(
        fault.GetProperty("kind").GetString()!,
        fault.GetProperty("stage").GetString()!,
        fault.GetProperty("pack").GetString()!,
        fault.GetProperty("path").GetString()!,
        fault.GetProperty("line").GetInt32(),
        fault.GetProperty("column").GetInt32(),
        fault.GetProperty("message").GetString()!,
        IdsOf(fault));

    /// <summary>
    /// What this fault's line and column point at in the file it was found in. The column itself cannot be
    /// compared between two def types - it moves with the length of a field's name - but what it lands on is
    /// the value both files wrote, character for character.
    /// </summary>
    public string WhatTheColumnPointsAt(string file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return file.Split('\n')[Line - 1][(Column - 1)..].TrimEnd('\r');
    }

    // A fault about no def at all - a file nobody can parse - names no IDs, and the verb leaves the array
    // out rather than writing an empty one.
    private static string[] IdsOf(JsonElement fault) =>
        fault.TryGetProperty("ids", out var ids)
            ? [.. ids.EnumerateArray().Select(id => id.GetString()!)]
            : [];
}
