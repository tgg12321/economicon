// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Mercator.Host.Tests;

[JsonSerializable(typeof(RecordingDef))]
internal sealed partial class RecordingJson : JsonSerializerContext;
