// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace SampleBasePack;

/// <summary>
/// The whole of what this pack's def types ask of their author beyond the records themselves: the types this
/// assembly brings, so the compiler writes their metadata and nothing is collected by reflection at run time.
/// A mod writes the same one line per def type it brings.
/// </summary>
[JsonSerializable(typeof(ThingDef))]
[JsonSerializable(typeof(GroupDef))]
public sealed partial class SampleDefs : JsonSerializerContext;
