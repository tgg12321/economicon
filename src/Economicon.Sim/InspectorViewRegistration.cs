// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One inspector view as the world being built holds it: what a reader is told about it together with what
/// writes its rows, and the module that registered it, which is the module a load error or a refused answer
/// about the view names.
/// </summary>
internal readonly struct InspectorViewRegistration(InspectorView view, NamespacedId module)
{
    internal InspectorView View { get; } = view;

    internal NamespacedId Module { get; } = module;
}
