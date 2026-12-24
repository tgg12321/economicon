// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace TestMod.Presentation;

/// <summary>
/// The source-generated metadata of the def types this mod declares, which is how a def type reaches a load:
/// nothing is collected by reflection, so the mod's own assembly carries the metadata of its own records
/// exactly as the engine's host carries the engine's. Internal, because only the mod's own module hands it
/// to the registry (<see cref="ScreenModule"/>).
/// </summary>
[JsonSerializable(typeof(WarmthBarDef))]
internal sealed partial class PresentationDefs : JsonSerializerContext;
