// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>
/// The def type the <c>modifier-load</c> scenario's pack is written in, and the one line its author owes the
/// compiler so nothing is collected by reflection at run time.
/// </summary>
[JsonSerializable(typeof(ModifierLoadDef))]
public sealed partial class ModifierLoadDefs : JsonSerializerContext;
