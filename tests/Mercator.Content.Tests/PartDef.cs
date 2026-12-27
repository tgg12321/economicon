// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Content.Tests;

/// <summary>A nested record inside a def, made of the same field kinds.</summary>
internal sealed record PartDef
{
    public required Fixed64 Weight { get; init; }

    public required long Limit { get; init; }
}
