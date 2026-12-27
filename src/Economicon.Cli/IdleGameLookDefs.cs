// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Render;

namespace Economicon.Cli;

/// <summary>
/// The source-generated metadata of the def type the idle game's look pack is read with, declared here
/// because whoever loads content declares it (<see cref="FrameLoadDefs"/>). The game's own program writes
/// this same attribute for its own load (<c>IdleGame.Run.IdleLookJson</c>).
/// </summary>
[JsonSerializable(typeof(MaterialDef))]
internal sealed partial class IdleGameLookDefs : JsonSerializerContext;
