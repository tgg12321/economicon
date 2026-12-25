// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Platform;

namespace SampleScreen.Run;

/// <summary>
/// The reader the keys the screen answers are read with, written by a source generator so reading one needs
/// no reflection and the program keeps working in the build games ship as. Apart from the presentation def
/// types (<see cref="ScreenDefs"/>) because a binding def is the platform library's, not the interface
/// library's.
/// </summary>
[JsonSerializable(typeof(InputBindingDef))]
internal sealed partial class KeyDefs : JsonSerializerContext;
