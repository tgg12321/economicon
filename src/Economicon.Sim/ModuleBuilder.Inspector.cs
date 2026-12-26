// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

public sealed partial class ModuleBuilder
{
    /// <summary>
    /// Registers one of the module's inspector views under <paramref name="id"/>: a listing of the module's
    /// own state that the tools show and the control API answers, beside the engine's own views and read the
    /// same way (work/m5-inspector-profiler/goal.md, <i>Moddability</i>).
    /// </summary>
    /// <param name="id">The view's stable identity, <c>pack:name</c>, which a query names it by.</param>
    /// <param name="title">What the view is called, in one line, as a reader sees it.</param>
    /// <param name="writes">
    /// What writes its rows: it is called between two ticks, so it may read the world's stores, and whatever
    /// it throws is the answer's refusal rather than the run's end (<see cref="InspectorRowWriter"/>).
    /// </param>
    /// <exception cref="WorldLoadException">
    /// Another module of the world registered the same ID, which fails the load once every module has
    /// registered, naming both.
    /// </exception>
    public void AddInspectorView(NamespacedId id, string title, InspectorRowWriter writes)
    {
        ArgumentException.ThrowIfNullOrEmpty(title);
        ArgumentNullException.ThrowIfNull(writes);
        _inspectorViews.Add(
            new InspectorViewRegistration(new InspectorView(id, title, writes), Module));
    }
}
