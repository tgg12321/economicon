// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.UI;

namespace SampleScene.Run;

/// <summary>
/// The reader the development tools' screens and theme are read with, written by a source generator so
/// reading one needs no reflection and the program keeps working in the build games ship as. Compiled only
/// into a development build of the sample, with the tools themselves.
/// </summary>
[JsonSerializable(typeof(ThemeDef))]
[JsonSerializable(typeof(StyleDef))]
[JsonSerializable(typeof(ScreenDef))]
[JsonSerializable(typeof(WidgetDef))]
[JsonSerializable(typeof(ViewDef))]
[JsonSerializable(typeof(LanguageDef))]
[JsonSerializable(typeof(TextDef))]
internal sealed partial class ToolsDefs : JsonSerializerContext;
