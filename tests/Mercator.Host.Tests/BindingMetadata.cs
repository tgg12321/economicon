// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Mercator.Platform;

namespace Mercator.Host.Tests;

[JsonSerializable(typeof(InputBindingDef))]
internal sealed partial class BindingMetadata : JsonSerializerContext;
