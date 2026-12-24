// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a screen costs to read and to open as its widget count grows (goal work/m5-layout-files, T14). A
/// screen of 5,000 widgets is the size the goal's budget is written for, so neither the load's checks nor the
/// build into the tree may cost more per widget on a big screen than on a small one: both are measured at two
/// sizes far apart, and a widget of the large screen may cost only a few times one of the small.
/// </summary>
[Category("Slow")]
public class ScreenScaleTests
{
    /// <summary>The widgets one row of the measured screen holds, side by side.</summary>
    private const int WidgetsPerRow = 20;

    /// <summary>The small screen a widget's cost is compared from.</summary>
    private const int Smaller = 1_250;

    /// <summary>
    /// How many times the widgets of the small screen the large one holds. Far apart rather than a doubling:
    /// a cost per widget that grows with the screen is then this many times higher, where a doubling leaves
    /// only a factor of two between a sound cost and a growing one, and the garbage a larger screen leaves
    /// took enough of that on a busy PC to fail one run in three (adversary round 2).
    /// </summary>
    private const int TimesTheWidgets = 8;

    private const int Larger = TimesTheWidgets * Smaller;

    /// <summary>
    /// How many times a widget of the small screen one of the large may cost to open. It costs two to four times
    /// as much, a large tree reaching further into slower memory, and 8.7 times as much where every
    /// holder looks through the whole screen for its widgets (progress.md, T14).
    /// </summary>
    private const double MostTimesTheOpeningOfAWidget = 6;

    /// <summary>
    /// The same for reading one. It costs about half as much, what a pack costs whatever it holds being
    /// spread over more widgets, and 2.8 times as much where every check looks through the whole screen.
    /// </summary>
    private const double MostTimesTheReadingOfAWidget = 1.5;

    /// <summary>
    /// Each measurement is taken this many times and the shortest is kept: other programs on the machine can
    /// only ever make a pass longer, so the shortest of several is the closest to what the work itself costs
    /// (.claude rules, the owner games on this PC).
    /// </summary>
    private const int Attempts = 10;

    /// <summary>
    /// How many times one attempt opens the screen before the clock is read. An opening of a few milliseconds
    /// is close enough to the clock's own noise that a single one measures the noise as much as the work, so
    /// an attempt times a run of them and keeps what one of them cost.
    /// </summary>
    private const int OpensAnAttempt = 10;

    private const int PixelSize = 13;

    // The pack IDs the two screens are written under, one folder each, so neither load reads the other's file.
    private const string SmallerPack = "testpack.screens";

    [Test]
    public void LoadAndOpen_AScreenOfEightTimesTheWidgets_CostsNoGrowingAmountPerWidget()
    {
        var smaller = Cost(Smaller);
        var larger = Cost(Larger);

        Report(Smaller, smaller);
        Report(Larger, larger);
        Assert.Multiple(() =>
        {
            Assert.That(
                larger.Read.TotalMilliseconds,
                Is.LessThanOrEqualTo(MostTimesTheReadingOfAWidget * TimesTheWidgets * smaller.Read.TotalMilliseconds),
                "reading a widget costs about the same on a large screen as on a small one");
            Assert.That(
                larger.Open.TotalMilliseconds,
                Is.LessThanOrEqualTo(MostTimesTheOpeningOfAWidget * TimesTheWidgets * smaller.Open.TotalMilliseconds),
                "opening a widget costs about the same on a large screen as on a small one");
        });
    }

    [Test]
    public void LoadAndOpen_ScreensOfEverySizeTheGoalNames_HoldEveryWidgetAndSayWhatTheyCost()
    {
        int[] sizes = [1_250, 2_500, 5_000, 10_000];
        var held = new int[sizes.Length];
        for (var at = 0; at < sizes.Length; at++)
        {
            var cost = Cost(sizes[at]);
            held[at] = cost.Widgets;
            Report(sizes[at], cost);
        }

        Assert.That(held, Is.EqualTo(sizes), "every widget each file declared is in the tree");
    }

    // One screen of that many widgets, written as a pack, read and opened Attempts times. The shortest read
    // and the shortest open are what the screen costs; the widgets are counted so a measurement of a screen
    // that failed to load cannot pass as a fast one.
    private static (TimeSpan Read, TimeSpan Open, int Widgets) Cost(int widgets)
    {
        using var folder = TestFolder.Create();
        var defs = Generated(widgets);
        var read = TimeSpan.MaxValue;
        var open = TimeSpan.MaxValue;
        var held = 0;
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
            var tree = new WidgetTree();
            var clock = Stopwatch.StartNew();
            var load = ScreenPacks.Written(screens, folder, (SmallerPack, defs));
            read = Shorter(read, clock.Elapsed);
            Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.Message)));

            var screen = new NamespacedId($"{SmallerPack}:main");
            var face = new FixedAdvanceFontFace();

            // The first opening of a tree grows the arrays it keeps its widgets in, and the garbage of the
            // reading is still about: both are left out of what an opening costs, so the two sizes are
            // measured from the same standing start.
            screens.Open(tree, screen, face, PixelSize);
            SettleTheHeap();
            clock.Restart();
            for (var again = 0; again < OpensAnAttempt; again++)
            {
                screens.Open(tree, screen, face, PixelSize);
            }

            open = Shorter(open, clock.Elapsed / OpensAnAttempt);
            held = tree.Count - 1;
        }

        return (read, open, held);
    }

    private static TimeSpan Shorter(TimeSpan kept, TimeSpan took) => took < kept ? took : kept;

    // Everything the reading left behind, collected, so what an opening costs is not the collecting of what
    // came before it. Asking for the memory with a full collection is how the engine's other measurements
    // settle the heap (TextLoadScaleTests); GC.Collect itself is banned.
    private static void SettleTheHeap() => _ = GC.GetTotalMemory(forceFullCollection: true);

    private static void Report(int widgets, (TimeSpan Read, TimeSpan Open, int Widgets) cost) =>
        TestContext.Out.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "{0} widgets: read in {1:F1} ms ({2:F4} ms a widget), opened in {3:F1} ms ({4:F4} ms a widget).",
            widgets,
            cost.Read.TotalMilliseconds,
            cost.Read.TotalMilliseconds / widgets,
            cost.Open.TotalMilliseconds,
            cost.Open.TotalMilliseconds / widgets));

    // The screen, the column holding it all, and rows of WidgetsPerRow text widgets until that many widgets
    // are declared: the shape the bench scene's pack has, generated here because a screen of thousands of
    // widgets is a measurement's own input and not content anything else loads.
    private static string Generated(int widgets)
    {
        var file = new StringBuilder("[\n  { \"type\": \"engine:screen\", \"id\": \"")
            .Append(SmallerPack)
            .Append(":main\" }");
        Widget(file, "body", "engine:column", null, null);
        var declared = 1;
        var row = 0;
        while (declared < widgets)
        {
            var name = Name("row", row);
            Widget(file, name, "engine:row", "body", null);
            declared++;
            for (var cell = 0; cell < WidgetsPerRow && declared < widgets; cell++)
            {
                Widget(file, Name("cell", (row * WidgetsPerRow) + cell), "engine:text", name, Count(declared));
                declared++;
            }

            row++;
        }

        return file.Append("\n]\n").ToString();
    }

    private static void Widget(StringBuilder file, string name, string kind, string? holder, string? text)
    {
        file.Append(",\n  { \"type\": \"engine:widget\", \"id\": \"")
            .Append(SmallerPack)
            .Append(':')
            .Append(name)
            .Append("\", \"screen\": \"")
            .Append(SmallerPack)
            .Append(":main\", \"kind\": \"")
            .Append(kind)
            .Append('"');
        if (holder is not null)
        {
            file.Append(", \"holder\": \"").Append(SmallerPack).Append(':').Append(holder).Append('"');
        }

        if (text is not null)
        {
            file.Append(", \"text\": \"").Append(text).Append('"');
        }

        file.Append(" }");
    }

    private static string Name(string kind, int at) =>
        string.Create(CultureInfo.InvariantCulture, $"{kind}-{at:00000}");

    private static string Count(int at) => string.Create(CultureInfo.InvariantCulture, $"{at:00000}");
}
