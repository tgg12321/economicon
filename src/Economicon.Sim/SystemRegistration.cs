// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One system as the world being built holds it: what its module declared, which module declared it, so every
/// load error about the schedule can name the pack to blame, and whether it is a step a part added rather
/// than a system a module registered, because only a step may take the engine's own phase.
/// </summary>
internal readonly struct SystemRegistration(
    SystemDeclaration declaration, NamespacedId module, bool isEngineStep = false)
{
    internal SystemDeclaration Declaration { get; } = declaration;

    internal NamespacedId Module { get; } = module;

    internal bool IsEngineStep { get; } = isEngineStep;
}
