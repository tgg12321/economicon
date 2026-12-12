// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One column a publication copies: a table store of the world and which of that store's columns. Named by
/// ID, so a mod's publication names the engine's stores and the engine's names a mod's
/// (<see cref="PublicationDeclaration"/>).
/// </summary>
/// <param name="Store">The ID of the table store the column is in.</param>
/// <param name="Column">The column's number in that store, as it was registered.</param>
public readonly record struct PublishedColumn(NamespacedId Store, int Column);
