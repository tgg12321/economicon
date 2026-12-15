// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// One store of the saved world, with the version its module declares it at: a save outlives an update
/// through the migrations of the stores whose version has moved, so each store's version travels with it
/// rather than one number standing for the whole file (design section 6).
/// </summary>
public readonly record struct SavedStoreVersion(NamespacedId Id, int Version);
