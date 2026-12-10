// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>A nested record inside a def, as the sample base pack's defs hold one.</summary>
public sealed record ContentReadMeasure
{
    public required Fixed64 Weight { get; init; }

    public required long Limit { get; init; }
}
