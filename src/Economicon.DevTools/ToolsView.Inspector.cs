// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.DevTools;

/// <summary>
/// What the tools' inspector shows and what a click on one of its buttons asks the run for. The three tools
/// share one view model, because a screen is written against one (<c>docs/design</c>, section 9), so the
/// inspector's own values and commands are declared here and the work behind them is
/// <see cref="DevTools.Inspector"/>'s.
/// </summary>
internal sealed partial class ToolsView
{
    // The query that names the whole ID table, which is what the inspector asks for what the world holds.
    // Written here rather than built, so the click costs no string.
    private const string TheIdTable = "ids";

    // The query that names every inspector view the world's modules registered, the engine's own and a mod's
    // alike, which is what a reader asks before it asks for the rows of one.
    private const string TheViews = "views";

    // The query that names every metric series the world holds, which is what a reader asks before it types
    // one of those names into the plots.
    private const string TheMetrics = "metrics";

    // What is standing in the inspector's one entry field, read off it before a command is given: a command
    // takes no argument, as the console's does not.
    private readonly char[] _query = new char[ToolsScreen.MostCharactersALineHolds];

    private readonly Inspector _inspector;

    private int _queryLength;

    /// <summary>Which tick boundary the state on show came from.</summary>
    [Bound("inspector-state")]
    public partial string InspectorState { get; set; }

    /// <summary>Which part of the answer is on show, or why the last asking was refused.</summary>
    [Bound("inspector-page")]
    public partial string InspectorPage { get; set; }

    /// <summary>Every store and def the world holds, as the ID table names them.</summary>
    [Bound("inspector-stores")]
    public partial string InspectorStores { get; set; }

    /// <summary>A page of the chosen store's rows.</summary>
    [Bound("inspector-rows")]
    public partial string InspectorRows { get; set; }

    /// <summary>One entity in every component it is in.</summary>
    [Bound("inspector-entity")]
    public partial string InspectorEntity { get; set; }

    /// <summary>One def's fields, each with the pack its value was written in.</summary>
    [Bound("inspector-def")]
    public partial string InspectorDef { get; set; }

    /// <summary>Every metric series the world holds, by the name a plot of it is chosen by.</summary>
    [Bound("inspector-metrics")]
    public partial string InspectorMetrics { get; set; }

    /// <summary>Every inspector view the world's modules registered, each with its title.</summary>
    [Bound("inspector-views")]
    public partial string InspectorViews { get; set; }

    /// <summary>A page of the chosen view's rows, as the module that registered it wrote them.</summary>
    [Bound("inspector-view-rows")]
    public partial string InspectorViewRows { get; set; }

    /// <summary>
    /// Opens whatever is standing in the inspector's field: a store, one of its rows, an entity or a def,
    /// whichever the text names (<c>docs/formats/state-query.md</c>). An empty field asks nothing.
    /// </summary>
    [Bound("inspect")]
    public void Inspect() => _inspector.Ask(_query.AsSpan(0, _queryLength));

    /// <summary>Asks what the world holds, which is the table of every store and def the run gave an ID.</summary>
    [Bound("inspect-ids")]
    public void InspectWhatTheWorldHolds() => _inspector.Ask(TheIdTable);

    /// <summary>Asks which metric series the world holds, the engine's and a module's alike.</summary>
    [Bound("inspect-metrics")]
    public void InspectWhichMetricsTheWorldHas() => _inspector.Ask(TheMetrics);

    /// <summary>Asks which inspector views the world's modules registered, the engine's and a mod's alike.</summary>
    [Bound("inspect-views")]
    public void InspectWhichViewsTheWorldHas() => _inspector.Ask(TheViews);

    /// <summary>Asks for the page after the one on show.</summary>
    [Bound("page-forward")]
    public void PageForward() => _inspector.PageForward();

    /// <summary>Asks for the page before the one on show.</summary>
    [Bound("page-back")]
    public void PageBack() => _inspector.PageBack();

    /// <summary>What is standing in the inspector's field, copied off it before a command is given.</summary>
    internal void TypedAsTheQuery(ReadOnlySpan<char> query) => _queryLength = Copied(query, _query);

    // What the inspector's own widgets say before a developer has asked the run anything, so a pack's
    // layout shows why each of them is empty rather than standing blank.
    private void ShowTheInspectorBeforeAnythingIsAsked()
    {
        InspectorState = _inspector.Showing;
        InspectorPage = _inspector.Page;
        InspectorStores = _inspector.Stores;
        InspectorRows = _inspector.Rows;
        InspectorEntity = _inspector.Entity;
        InspectorDef = _inspector.Def;
        InspectorMetrics = _inspector.Metrics;
        InspectorViews = _inspector.Views;
        InspectorViewRows = _inspector.ViewRows;
    }

    /// <summary>
    /// Takes whatever the run has answered the inspector and writes it into what the inspector shows.
    /// Nothing is written on a frame the run answered nothing in.
    /// </summary>
    internal void ReadWhatTheInspectorWasAnswered()
    {
        _ = _inspector.ReadWhatTheRunAnswered();
        if (!_inspector.Moved)
        {
            return;
        }

        _inspector.TakeWhatMoved();

        // One string per answer, which is as often as a developer clicks: every one of them is a bound value,
        // so a pack may show it wherever it likes and a frame that showed it again costs nothing.
        InspectorState = _inspector.Showing;
        InspectorPage = _inspector.Page;
        InspectorStores = _inspector.Stores;
        InspectorRows = _inspector.Rows;
        InspectorEntity = _inspector.Entity;
        InspectorDef = _inspector.Def;
        InspectorMetrics = _inspector.Metrics;
        InspectorViews = _inspector.Views;
        InspectorViewRows = _inspector.ViewRows;
    }
}
