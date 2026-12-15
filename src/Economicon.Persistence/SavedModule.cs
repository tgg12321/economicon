// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// One module the saved world was built from, with the version of it that built the world: a save loads only
/// into a world the same modules build, at the versions it names (design section 6).
/// </summary>
public readonly record struct SavedModule(NamespacedId Id, ModuleVersion Version);
