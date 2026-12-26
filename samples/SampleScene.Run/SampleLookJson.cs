// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Audio;
using Economicon.Platform;
using Economicon.Render;

namespace SampleScene.Run;

/// <summary>
/// The reader the look and the sound settings of the scene are read with, written by a source generator so
/// reading one needs no reflection and the program keeps working in the build games ship as.
/// </summary>
[JsonSerializable(typeof(MaterialDef))]
[JsonSerializable(typeof(InputBindingDef))]
[JsonSerializable(typeof(SoundDef))]
[JsonSerializable(typeof(MusicDef))]
[JsonSerializable(typeof(BusDef))]
internal sealed partial class SampleLookJson : JsonSerializerContext;
