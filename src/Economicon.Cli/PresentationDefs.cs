// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Platform;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The source-generated metadata of the engine's presentation def types: the look and wording of a game and
/// the screens that are drawn in them. Whoever loads content declares it, because a presentation assembly
/// holds no static field of its own and a serializer context is made of them; a game's own host writes these
/// same seven lines.
/// </summary>
[JsonSerializable(typeof(ThemeDef))]
[JsonSerializable(typeof(StyleDef))]
[JsonSerializable(typeof(LanguageDef))]
[JsonSerializable(typeof(TextDef))]
[JsonSerializable(typeof(ScreenDef))]
[JsonSerializable(typeof(WidgetDef))]
[JsonSerializable(typeof(ViewDef))]
[JsonSerializable(typeof(InputBindingDef))]
public sealed partial class PresentationDefs : JsonSerializerContext;
