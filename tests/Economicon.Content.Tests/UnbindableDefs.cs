// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Content.Tests;

/// <summary>The metadata of the records in <see cref="Unbindable"/>, so the registry refuses them on their
/// own merits and not for want of a declaration.</summary>
[JsonSerializable(typeof(Unbindable.BagDef))]
[JsonSerializable(typeof(Unbindable.WholeNumberDef))]
[JsonSerializable(typeof(Unbindable.MaybeCountDef))]
[JsonSerializable(typeof(Unbindable.HolderDef))]
[JsonSerializable(typeof(Unbindable.SelfDef))]
[JsonSerializable(typeof(Unbindable.LooseDef))]
[JsonSerializable(typeof(Unbindable.TypeNameDef))]
[JsonSerializable(typeof(Unbindable.IdNameDef))]
[JsonSerializable(typeof(Unbindable.ParentNameDef))]
[JsonSerializable(typeof(Unbindable.AddNameDef))]
[JsonSerializable(typeof(Unbindable.ReplaceNameDef))]
[JsonSerializable(typeof(Unbindable.PatchNameDef))]
[JsonSerializable(typeof(Unbindable.RemoveNameDef))]
[JsonSerializable(typeof(Unbindable.TargetValueDef))]
internal sealed partial class UnbindableDefs : JsonSerializerContext;
