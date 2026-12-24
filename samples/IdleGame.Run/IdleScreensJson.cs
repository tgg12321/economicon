// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.UI;

namespace IdleGame.Run;

/// <summary>
/// The reader the game's screens, their look and their wording are read with, written by a source generator
/// so reading one needs no reflection and the program keeps working in the build games ship as.
/// </summary>
[JsonSerializable(typeof(ThemeDef))]
[JsonSerializable(typeof(StyleDef))]
[JsonSerializable(typeof(LanguageDef))]
[JsonSerializable(typeof(TextDef))]
[JsonSerializable(typeof(ScreenDef))]
[JsonSerializable(typeof(WidgetDef))]
[JsonSerializable(typeof(ViewDef))]
internal sealed partial class IdleScreensJson : JsonSerializerContext;
