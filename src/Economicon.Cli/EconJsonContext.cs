// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>
/// The JSON shapes <c>econ</c> writes, serialized by code generated at build time (design principle 8: no
/// reflection-based serializers). Every type a verb prints with <c>--json</c> is listed here.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(EngineDescription))]
[JsonSerializable(typeof(ScenarioJson))]
[JsonSerializable(typeof(DiagRun))]
[JsonSerializable(typeof(BenchReport))]
[JsonSerializable(typeof(ScenesReport))]
[JsonSerializable(typeof(SceneResult))]
[JsonSerializable(typeof(ComparisonReport))]
[JsonSerializable(typeof(PictureComparison))]
[JsonSerializable(typeof(ContentReport))]
[JsonSerializable(typeof(TrailSummary))]
[JsonSerializable(typeof(RuleSamplesReport))]
[JsonSerializable(typeof(HelpReport))]
[JsonSerializable(typeof(SnapshotReport))]
[JsonSerializable(typeof(WorldFaultReport))]
[JsonSerializable(typeof(ReplayRefusal))]
[JsonSerializable(typeof(ReplayReloadRefusal))]
[JsonSerializable(typeof(ReplaySummary))]
[JsonSerializable(typeof(RunRefusal))]
[JsonSerializable(typeof(SaveRefusal))]
[JsonSerializable(typeof(ReproducedFailure))]
[JsonSerializable(typeof(RunSummary))]
[JsonSerializable(typeof(MethodListing))]
[JsonSerializable(typeof(PeeredRunSummary))]
[JsonSerializable(typeof(PeersRefused))]
[JsonSerializable(typeof(SweepSummary))]
[JsonSerializable(typeof(ReportListing))]
[JsonSerializable(typeof(ReportInFull))]
[JsonSerializable(typeof(SettingListing))]
[JsonSerializable(typeof(SettingAnswer))]
[JsonSerializable(typeof(GameWritten))]
[JsonSerializable(typeof(GpuStartReport))]
internal sealed partial class EconJsonContext : JsonSerializerContext;
