// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.UI;

namespace SampleScreen.Run;

/// <summary>
/// The source-generated metadata of the engine's presentation def types this program reads out of its packs.
/// Whoever loads content declares it, because a presentation assembly holds no static field of its own and a
/// serializer context is made of them; this is the game-side half the engine's command line writes for itself.
/// </summary>
[JsonSerializable(typeof(ViewDef))]
[JsonSerializable(typeof(ScreenDef))]
[JsonSerializable(typeof(WidgetDef))]
[JsonSerializable(typeof(ThemeDef))]
[JsonSerializable(typeof(StyleDef))]
internal sealed partial class ScreenDefs : JsonSerializerContext;
