// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Audio.Tests;

// A presentation assembly holds no static field of its own, and a serializer context is made of them, so
// whoever loads the sound and bus def types declares the context; here that is the test.
[JsonSerializable(typeof(SoundDef))]
[JsonSerializable(typeof(BusDef))]
[JsonSerializable(typeof(MusicDef))]
internal sealed partial class SoundJson : JsonSerializerContext;
