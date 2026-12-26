// SPDX-License-Identifier: AGPL-3.0-only

namespace IdleGame.Presentation;

/// <summary>
/// What content says about one upgrade that no tick changes: the name its def calls it and what buying it
/// costs. A publication of the upgrades carries only whether each is bought, so these two are handed to the
/// readings once at the start of a run and written into every row from there.
/// </summary>
/// <param name="Name">The label the upgrade's def gives it, which a screen names the row by.</param>
/// <param name="Cost">What buying it costs, which its def says.</param>
public readonly record struct ShownUpgrade(string Name, long Cost);
