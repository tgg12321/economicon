// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Platform;
using Economicon.UI;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The source-generated metadata of the def types the engine's report pack is written in, which whoever
/// loads content declares: a presentation assembly holds no static field of its own and a serializer context
/// is made of them.
/// </summary>
[JsonSerializable(typeof(InputBindingDef))]
[JsonSerializable(typeof(ThemeDef))]
[JsonSerializable(typeof(StyleDef))]
[JsonSerializable(typeof(ScreenDef))]
[JsonSerializable(typeof(Economicon.UI.WidgetDef))]
[JsonSerializable(typeof(ViewDef))]
internal sealed partial class ReportPackDefs : JsonSerializerContext;
