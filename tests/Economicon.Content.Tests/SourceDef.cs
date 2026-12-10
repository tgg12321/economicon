// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content.Tests;

/// <summary>A nested record holding a reference, so a reference can be reached through a record.</summary>
internal sealed record SourceDef
{
    public required NamespacedId From { get; init; }
}
