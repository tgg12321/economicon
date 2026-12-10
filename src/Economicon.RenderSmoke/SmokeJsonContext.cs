// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.RenderSmoke;

/// <summary>
/// The report's JSON, serialized by code generated at build time (design principle 8: no reflection-based
/// serializers). Indented: a person opens the report from a build server's artifacts.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(SmokeReport))]
internal sealed partial class SmokeJsonContext : JsonSerializerContext;
