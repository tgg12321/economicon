// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Content.Tests;

[JsonSerializable(typeof(CollectionFieldDef<HashSet<string>>))]
[JsonSerializable(typeof(CollectionFieldDef<SortedSet<string>>))]
[JsonSerializable(typeof(CollectionFieldDef<ISet<string>>))]
[JsonSerializable(typeof(CollectionFieldDef<IReadOnlySet<string>>))]
[JsonSerializable(typeof(CollectionFieldDef<string[]>))]
[JsonSerializable(typeof(CollectionFieldDef<List<string>>))]
[JsonSerializable(typeof(CollectionFieldDef<IList<string>>))]
[JsonSerializable(typeof(CollectionFieldDef<IReadOnlyList<string>>))]
[JsonSerializable(typeof(CollectionFieldDef<IReadOnlyCollection<string>>))]
[JsonSerializable(typeof(CollectionFieldDef<IEnumerable<string>>))]
internal sealed partial class CollectionFieldDefs : JsonSerializerContext;
