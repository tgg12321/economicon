// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The source-generated metadata of the engine's theme, style, language and text def types. Whoever loads
/// content declares it, because a presentation assembly holds no static field of its own and a serializer
/// context is made of them; a game's own host writes these same four lines.
/// </summary>
[JsonSerializable(typeof(ThemeDef))]
[JsonSerializable(typeof(StyleDef))]
[JsonSerializable(typeof(LanguageDef))]
[JsonSerializable(typeof(TextDef))]
public sealed partial class PresentationDefs : JsonSerializerContext;
