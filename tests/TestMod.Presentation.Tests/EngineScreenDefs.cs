// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.UI;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The source-generated metadata of the engine's two def types, which whoever loads content declares: a
/// presentation assembly holds no static field of its own and a serializer context is made of them.
/// </summary>
[JsonSerializable(typeof(ScreenDef))]
[JsonSerializable(typeof(Economicon.UI.WidgetDef))]
internal sealed partial class EngineScreenDefs : JsonSerializerContext;
