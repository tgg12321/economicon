// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// One module of the run a replay records, with the version of it the run loaded: a replay plays back only
/// against the modules it names, at the versions it names (design section 6).
/// </summary>
public readonly record struct ReplayModule(NamespacedId Id, ModuleVersion Version);
