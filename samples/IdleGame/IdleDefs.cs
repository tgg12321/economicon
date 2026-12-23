// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace IdleGame;

/// <summary>
/// The def types this assembly brings, so the compiler writes their metadata and the load reads them without
/// reflection. A mod that brings a def type of its own writes the same one line per type.
/// </summary>
[JsonSerializable(typeof(GoodDef))]
[JsonSerializable(typeof(RecipeDef))]
[JsonSerializable(typeof(WorkshopKindDef))]
[JsonSerializable(typeof(UpgradeDef))]
[JsonSerializable(typeof(RestartDef))]
public sealed partial class IdleDefs : JsonSerializerContext;
