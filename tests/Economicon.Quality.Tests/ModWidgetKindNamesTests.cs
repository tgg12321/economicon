// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using TestMod.Presentation;

namespace Economicon.Quality.Tests;

/// <summary>
/// The engine knows nothing of the widget kinds a mod registers (design principle 3, and goal.md of
/// work/m5-layout-files, <i>A C# mod's widget works in a file</i>): the stand-in presentation mod's kinds are
/// a modder's kinds as far as the engine is concerned, so no file the engine ships may name one of them, the
/// def type that carries their properties, or a property only they read. Without this the engine could grow
/// a name for a mod's widget, and a kind the engine had to know about would be a kind only the engine could
/// ship.
/// </summary>
public class ModWidgetKindNamesTests
{
    /// <summary>
    /// The field of the mod's own def type, as its layout file writes it. Read from the record rather than
    /// written here, so renaming the property moves the scan with it.
    /// </summary>
    private static readonly string TheFieldOnlyTheModsKindReads =
        nameof(WarmthBarDef.Warmest).ToLowerInvariant();

    [Test]
    public void NoFileTheEngineShips_NamesTheModsOwnWidgetKindsOrWhatOnlyTheyRead()
    {
        string[] names =
        [
            WarmthBarType.Kind.ToString(),
            WarmthBarType.WidgetDefType.ToString(),
            WarmthBarType.Registrant.ToString(),
            OrderSlipType.Kind.ToString(),
            TheFieldOnlyTheModsKindReads,
        ];

        var found = new List<string>();
        foreach (var file in EngineSource.Files())
        {
            var text = File.ReadAllText(file);
            found.AddRange(names
                .Where(name => text.Contains(name, StringComparison.OrdinalIgnoreCase))
                .Select(name => $"{EngineSource.RepoPathOf(file)} names '{name}'"));
        }

        Assert.That(found, Is.Empty);
    }
}
