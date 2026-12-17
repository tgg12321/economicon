// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// Brings one store's saved values up from one version to the next
/// (<see cref="ModuleBuilder.MigrateStore"/>). It is handed a table holding the values as they were saved,
/// of the shape the saved bytes themselves name, and gives back a table of the next version's shape holding
/// what that version's store should hold. Whatever it gives back is handed straight to the next step, so a
/// save several versions behind costs no byte form between steps; the last step's table is the bytes the
/// world's own store reads, which is where a shape that is not the store's own is refused.
/// </summary>
public delegate TableStore StoreMigration(TableStore from);
