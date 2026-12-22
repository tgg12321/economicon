// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Platform;

namespace Economicon.Host.Tests;

[JsonSerializable(typeof(InputBindingDef))]
internal sealed partial class BindingMetadata : JsonSerializerContext;
