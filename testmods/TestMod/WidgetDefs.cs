// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace TestMod;

/// <summary>
/// The whole of what this mod's def types ask of their author beyond the records themselves: the types this
/// assembly brings, so the compiler writes their metadata and nothing is collected by reflection at run time.
/// This is the same one line per def type the engine's own sample content writes.
/// </summary>
[JsonSerializable(typeof(WidgetDef))]
public sealed partial class WidgetDefs : JsonSerializerContext;
