// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>One overload of a function a rule may call: the types it takes and the type it gives.</summary>
internal readonly record struct RuleFunction(
    string Name, RuleValueType Result, ImmutableArray<RuleValueType> Parameters, RuleOperation Operation);
