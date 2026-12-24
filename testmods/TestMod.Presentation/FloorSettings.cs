// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;
using Economicon.Platform;

namespace TestMod.Presentation;

/// <summary>
/// The player settings the mod declares for itself: how many of the floor's rows its ledger lists, and which
/// of the floor's readings the cells show. Declared on the mod's presentation side, which is the only side
/// that may name the registry at all - the mod's simulation module
/// (<see cref="Economicon.Sim.IModule"/>) never sees a player's choices, because the world a sim ticks may
/// not depend on them (work/window-settings/goal.md, *Never in the simulation*).
/// </summary>
/// <remarks>
/// This is the engine's own <see cref="EngineSettings"/> written by a mod: the same two declarations, the
/// same IDs under the mod's own pack, and the same readings, so a mod's settings are listed, read, changed,
/// saved and reset by exactly the path the engine's go through (goal.md, *Moddability*).
/// </remarks>
public sealed class FloorSettings
{
    private readonly WholeSetting _rowsShown;
    private readonly ChoiceSetting _column;

    /// <summary>
    /// Declares the mod's settings in <paramref name="settings"/>, the run's registry. A mod does this as its
    /// presentation side is built, which is after the file has been read, so the game calls
    /// <see cref="SettingsFile.ReadWhatIsNowDeclared"/> once its mods are in.
    /// </summary>
    /// <exception cref="ArgumentException">Something has already declared one of these IDs.</exception>
    public FloorSettings(PlayerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        // The readings as the saved file and every command name them, in the order a screen shows them. A
        // local rather than a static, because a presentation assembly keeps no state of its own
        // (PresentationArchitectureTests); whoever shows a screen reads them from the listing.
        ImmutableArray<string> columns = ["warmth", "trend"];

        _rowsShown = settings.DeclareWhole(RowsShownId, 1, FloorModule.Height, FloorModule.Height);

        // The ledger lays its table out once, against one reading, so a change to which reading it shows
        // reaches the player at the next start and the set says so.
        _column = settings.DeclareChoice(ColumnId, columns, columns[0], SettingEffect.AtTheNextStart);
    }

    /// <summary>How many of the floor's rows the ledger lists.</summary>
    public static NamespacedId RowsShownId => new("testmod:floor-rows-shown");

    /// <summary>Which reading of the floor the ledger's cells show.</summary>
    public static NamespacedId ColumnId => new("testmod:floor-column");

    /// <summary>How many rows the player wants listed. Reading it costs nothing on a frame.</summary>
    public int RowsShown => (int)_rowsShown.Value;

    /// <summary>The reading the player wants shown. Reading it costs nothing on a frame.</summary>
    public string Column => _column.Chosen;
}
