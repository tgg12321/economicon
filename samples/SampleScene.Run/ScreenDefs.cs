// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.UI;

namespace SampleScene.Run;

/// <summary>
/// The reader the screens and themes of this program's packs are read with, written by a source generator so
/// reading one needs no reflection and the program keeps working in the build games ship as. Every build has
/// it: a release build of the sample draws the moment report's own box, if not the development tools.
/// </summary>
[JsonSerializable(typeof(ThemeDef))]
[JsonSerializable(typeof(StyleDef))]
[JsonSerializable(typeof(ScreenDef))]
[JsonSerializable(typeof(WidgetDef))]
[JsonSerializable(typeof(ViewDef))]
[JsonSerializable(typeof(LanguageDef))]
[JsonSerializable(typeof(TextDef))]
internal sealed partial class ScreenDefs : JsonSerializerContext;
