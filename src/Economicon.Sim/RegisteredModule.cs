// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A module a world was built from, as the world remembers it: the identity and version it reported when it
/// registered. Taken as a value, so what the world says it is built from cannot change under it afterwards,
/// whatever a module's own properties return on a later call.
/// </summary>
internal readonly record struct RegisteredModule(NamespacedId Id, ModuleVersion Version);
