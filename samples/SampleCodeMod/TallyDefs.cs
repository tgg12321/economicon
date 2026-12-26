// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace SampleCodeMod;

/// <summary>
/// The whole of what this mod's def types ask of their author beyond the records themselves: the types this
/// assembly brings, written once, so the compiler writes their metadata and nothing is collected by
/// reflection at run time. A mod writes one line per def type it brings.
/// </summary>
[JsonSerializable(typeof(PartDef))]
public sealed partial class TallyDefs : JsonSerializerContext;
