// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Platform;

namespace Economicon.Cli;

/// <summary>
/// The source-generated metadata of the engine's binding def type, declared here because whoever loads
/// content declares it: a presentation assembly holds no static field of its own, and a serializer context
/// is made of them (progress.md, T7). A game's host writes this same one attribute.
/// </summary>
[JsonSerializable(typeof(InputBindingDef))]
internal sealed partial class InputFrameDefs : JsonSerializerContext;
