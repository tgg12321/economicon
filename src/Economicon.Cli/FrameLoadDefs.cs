// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Platform;
using Economicon.Render;

namespace Economicon.Cli;

/// <summary>
/// The source-generated metadata of the def types the combined frame's content is read with, declared here
/// because whoever loads content declares it (<see cref="InputFrameDefs"/>). A game's own host writes these
/// same two attributes.
/// </summary>
[JsonSerializable(typeof(MaterialDef))]
[JsonSerializable(typeof(InputBindingDef))]
internal sealed partial class FrameLoadDefs : JsonSerializerContext;
