// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Quality.Tests;

/// <summary>
/// A reader of the shape a source generator writes, here so the rule on statics can be read off an assembly
/// that holds both one of these and static fields of its own. What it reads does not matter: what matters is
/// that the generator gives it statics of its own, as it does the sample program's reader of look settings.
/// </summary>
[JsonSerializable(typeof(int))]
internal sealed partial class ANumberJson : JsonSerializerContext;
