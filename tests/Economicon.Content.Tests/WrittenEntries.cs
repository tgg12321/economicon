// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Reads one entry out of a committed def file, as the file's own bytes, so what a test asks of a schema is
/// what a pack really writes and not a copy of it made beside the test.
/// </summary>
internal static class WrittenEntries
{
    // A def file may hold comments that explain it, and the committed ones do.
    private static readonly JsonDocumentOptions AsADefFileIsRead =
        new() { CommentHandling = JsonCommentHandling.Skip };

    internal static JsonObject In(string folder, string file, string id)
    {
        var entries = JsonNode.Parse(
            File.ReadAllText(Path.Combine(folder, file)), documentOptions: AsADefFileIsRead)!.AsArray();
        var found = entries.Select(static entry => entry!.AsObject())
            .SingleOrDefault(entry => string.Equals(
                (string?)entry[ReservedFieldNames.Id], id, StringComparison.Ordinal));

        Assert.That(found, Is.Not.Null, $"'{file}' holds no entry about '{id}'");
        return found!;
    }
}
