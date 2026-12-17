// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The starting value one def of the loaded content gives one tunable: the value as the
/// <see cref="long"/> bits the tunables store holds, which kind of value it is, and the def it came from,
/// which is what a refusal names.
/// </summary>
internal readonly record struct TunableDefault(long Value, TunableValueType Type, NamespacedId Def);
