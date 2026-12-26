// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One inspector view of a world: a listing a module offers of its own state, under a stable
/// <c>pack:name</c>, with the title a reader sees and the code that writes its rows. An engine view and a
/// mod's are the same thing registered the same way (<see cref="ModuleBuilder.AddInspectorView"/>).
/// </summary>
/// <param name="Id">The view's stable identity, <c>pack:name</c>, which a query names it by.</param>
/// <param name="Title">What the view is called, in one line, as the tools and the control API show it.</param>
/// <param name="Writes">What writes its rows, when a reader asks for them.</param>
public readonly record struct InspectorView(NamespacedId Id, string Title, InspectorRowWriter Writes);
