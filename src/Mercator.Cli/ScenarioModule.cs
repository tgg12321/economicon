// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Mercator.Core;
using Mercator.Sim;

namespace Mercator.Cli;

/// <summary>One module a scenario names: its ID and the exact version the run needs.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct ScenarioModule(NamespacedId Id, ModuleVersion Version);
