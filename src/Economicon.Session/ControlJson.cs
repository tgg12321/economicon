// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Session;

/// <summary>
/// The serializers for what the control API writes as whole JSON documents, generated at build time so the
/// server works in a NativeAOT publish, where no reflection serializer exists (design section 12).
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ConnectionFile))]
internal sealed partial class ControlJson : JsonSerializerContext;
