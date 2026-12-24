// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Render;

namespace IdleGame.Presentation;

/// <summary>
/// The reader the look of the game's workshops is read with, written by a source generator so reading one
/// needs no reflection and the program keeps working in the build games ship as.
/// </summary>
[JsonSerializable(typeof(MaterialDef))]
internal sealed partial class IdleLookJson : JsonSerializerContext;
