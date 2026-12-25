// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Platform;

namespace IdleGame.Run;

/// <summary>
/// The reader the keys the game answers are read with, written by a source generator so reading one needs no
/// reflection and the program keeps working in the build games ship as.
/// </summary>
[JsonSerializable(typeof(InputBindingDef))]
internal sealed partial class IdleKeysJson : JsonSerializerContext;
