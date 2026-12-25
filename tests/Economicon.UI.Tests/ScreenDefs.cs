// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.UI.Tests;

/// <summary>
/// The source-generated metadata of the engine's screen and widget def types, declared here because whoever
/// loads content declares it: a presentation assembly holds no static field of its own, and a serializer
/// context is made of them. A game's host writes these same attributes.
/// </summary>
[JsonSerializable(typeof(ScreenDef))]
[JsonSerializable(typeof(WidgetDef))]
[JsonSerializable(typeof(ViewDef))]
internal sealed partial class ScreenDefs : JsonSerializerContext;
