// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One module of a run as a fingerprint holds it: which module, and the version it promises. A host hands
/// these in because the catalog it builds them from knows an id and a version before it builds anything.
/// </summary>
public readonly record struct FingerprintedModule(NamespacedId Id, ModuleVersion Version);
