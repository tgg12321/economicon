// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Mercator.Platform;
using Mercator.UI;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The source-generated metadata of the engine's presentation def types, which whoever loads content
/// declares: a presentation assembly holds no static field of its own and a serializer context is made of
/// them.
/// </summary>
[JsonSerializable(typeof(ScreenDef))]
[JsonSerializable(typeof(Mercator.UI.WidgetDef))]
[JsonSerializable(typeof(ViewDef))]
[JsonSerializable(typeof(ThemeDef))]
[JsonSerializable(typeof(StyleDef))]
[JsonSerializable(typeof(LanguageDef))]
[JsonSerializable(typeof(TextDef))]
[JsonSerializable(typeof(InputBindingDef))]
internal sealed partial class EngineScreenDefs : JsonSerializerContext;
