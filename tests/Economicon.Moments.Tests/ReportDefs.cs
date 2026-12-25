// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Platform;
using Economicon.UI;

namespace Economicon.Moments.Tests;

/// <summary>
/// The source-generated metadata of the def types the report's pack is written in, which whoever loads
/// content declares: a presentation assembly holds no static field of its own and a serializer context is
/// made of them. A game's host declares the same one, with a context of its own.
/// </summary>
[JsonSerializable(typeof(InputBindingDef))]
[JsonSerializable(typeof(ThemeDef))]
[JsonSerializable(typeof(StyleDef))]
[JsonSerializable(typeof(ScreenDef))]
[JsonSerializable(typeof(WidgetDef))]
[JsonSerializable(typeof(ViewDef))]
internal sealed partial class ReportDefs : JsonSerializerContext;
