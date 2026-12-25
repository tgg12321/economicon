// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Audio;

namespace Economicon.Cli;

// A def type is read with a reader a source generator writes, and such a reader keeps what it reads with in
// statics of its own. A presentation assembly keeps no statics (Economicon.Quality.Tests,
// PresentationArchitectureTests), so Economicon.Audio declares no context: whoever loads the sound and bus
// def types declares one, and here that is econ. A game's own program does the same with these two types.
[JsonSerializable(typeof(SoundDef))]
[JsonSerializable(typeof(BusDef))]
[JsonSerializable(typeof(MusicDef))]
internal sealed partial class SoundDefJson : JsonSerializerContext;
