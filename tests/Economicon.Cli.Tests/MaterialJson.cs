// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Render;

namespace Economicon.Cli.Tests;

[JsonSerializable(typeof(MaterialDef))]
internal sealed partial class MaterialJson : JsonSerializerContext;
