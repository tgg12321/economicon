// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>
/// The rows one archetype table left in a publication of entities: which table they are of and how many
/// there were. What the next copy matches its own rows against, so each entity's value from the tick before
/// follows the entity and not the row it happened to be on.
/// </summary>
/// <param name="Table">The number of the table among the world's tables, which is the order they are visited in.</param>
/// <param name="Rows">How many of the publication's rows were that table's.</param>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct PublishedArchetype(int Table, int Rows);
