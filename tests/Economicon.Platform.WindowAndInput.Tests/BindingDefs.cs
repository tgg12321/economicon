// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// The source-generated metadata of the engine's binding def type, declared the way whoever loads content
/// declares it: the def record is the engine's and public, and the assembly that registers it says so with
/// one attribute (progress.md, T7).
/// </summary>
[JsonSerializable(typeof(InputBindingDef))]
[JsonSerializable(typeof(OtherDef))]
internal sealed partial class BindingDefs : JsonSerializerContext;
