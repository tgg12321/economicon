// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>
/// The settings block of a scenario file. Every field may be left out, and then the engine's default stands
/// (<see cref="ScenarioSettings"/>).
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record ScenarioSettingsJson
{
    public int? CheckpointInterval { get; init; }

    public int? CheckInterval { get; init; }

    public int? BundleLogLines { get; init; }

    public int? HitchBudgetMicroseconds { get; init; }

    public int? HitchLimit { get; init; }

    public int? PageSize { get; init; }

    public int? MaximumEntities { get; init; }

    public int? WorkerThreads { get; init; }
}
