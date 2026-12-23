// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Mods;

/// <summary>
/// One module a pack's code brings: which pack it came from, the identity the loaded module reports, and the
/// code that makes one for a world. The maker is called once per world, so the module whose identity was read
/// here is never the one a world registers.
/// </summary>
/// <param name="Pack">The ID of the pack whose assembly declared the module.</param>
/// <param name="Id">The module's own identity, read from a module the loaded code made.</param>
/// <param name="New">Makes one module for a world.</param>
public readonly record struct PackModule(string Pack, NamespacedId Id, Func<IModule> New);
