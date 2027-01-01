// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Mercator.Render;

namespace Mercator.Cli.Tests;

[JsonSerializable(typeof(BrightSceneDef))]
internal sealed partial class BrightSceneJson : JsonSerializerContext;
