// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.UI.Tests;

/// <summary>
/// The source-generated metadata of the engine's theme, style, language and text def types, declared here
/// because whoever loads content declares it: a presentation assembly holds no static field of its own, and a
/// serializer context is made of them. A game's host writes these same attributes.
/// </summary>
[JsonSerializable(typeof(ThemeDef))]
[JsonSerializable(typeof(StyleDef))]
[JsonSerializable(typeof(LanguageDef))]
[JsonSerializable(typeof(TextDef))]
internal sealed partial class ThemeDefs : JsonSerializerContext;
