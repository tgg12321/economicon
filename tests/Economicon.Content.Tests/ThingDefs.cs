// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Content.Tests;

/// <summary>
/// The whole of what registering a def type asks of its author beyond the record itself: the types this
/// assembly brings, so the compiler writes their metadata and nothing is collected by reflection at run time.
/// </summary>
[JsonSerializable(typeof(ThingDef))]
[JsonSerializable(typeof(ValueDef))]
[JsonSerializable(typeof(RuleDef))]
[JsonSerializable(typeof(CrateDef))]
internal sealed partial class ThingDefs : JsonSerializerContext;
