// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The source-generated metadata of the engine's screen and widget def types. Whoever loads content declares
/// it, because a presentation assembly holds no static field of its own and a serializer context is made of
/// them; a game's own host writes these same two lines.
/// </summary>
[JsonSerializable(typeof(ScreenDef))]
[JsonSerializable(typeof(WidgetDef))]
public sealed partial class ScreenDefs : JsonSerializerContext;
