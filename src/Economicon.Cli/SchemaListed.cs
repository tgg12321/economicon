// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>One def type's schema, as the verb that wrote it reports it.</summary>
/// <param name="Type">The def type's ID, which a def file names in its <c>type</c> field.</param>
/// <param name="File">The file its schema was written to, named inside the folder and nowhere else.</param>
internal sealed record SchemaListed(string Type, string File);
