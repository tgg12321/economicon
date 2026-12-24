// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.UI;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The source-generated metadata of the presentation def types the tools' pack is written in, which whoever
/// loads content declares: a presentation assembly holds no static field of its own and a serializer context
/// is made of them. A game's host declares the same five, with a context of its own.
/// </summary>
[JsonSerializable(typeof(ThemeDef))]
[JsonSerializable(typeof(StyleDef))]
[JsonSerializable(typeof(ScreenDef))]
[JsonSerializable(typeof(WidgetDef))]
[JsonSerializable(typeof(ViewDef))]
internal sealed partial class ToolsDefs : JsonSerializerContext;
