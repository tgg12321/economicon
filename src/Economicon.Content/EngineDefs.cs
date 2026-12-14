// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Content;

/// <summary>
/// The metadata for the def types the engine itself brings, written by the compiler so that nothing about
/// them is collected by reflection at run time. A game's or a mod's own def types are declared the same way,
/// one line per type, in the assembly that holds the record.
/// </summary>
/// <remarks>
/// The engine's def records and this metadata live beside the registry that reads them, not in
/// Economicon.Sim: the compiler writes a context as static fields, and the simulation assembly holds no
/// static state at all (work/m3-world-content/progress.md, T4). Economicon.Sim reads the records through the
/// friend access it already has, and brings the def type through EngineDefsModule.
/// </remarks>
[JsonSerializable(typeof(WorldSettingsDef))]
[JsonSerializable(typeof(TunableDefaultWholeDef))]
[JsonSerializable(typeof(TunableDefaultFixedDef))]
internal sealed partial class EngineDefs : JsonSerializerContext;
