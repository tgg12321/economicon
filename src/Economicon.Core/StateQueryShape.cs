// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>What a <see cref="StateQuery"/> names, which is what answering it reads.</summary>
public enum StateQueryShape
{
    /// <summary>Every row of one store, a page at a time.</summary>
    Store,

    /// <summary>One row of a store, named by its index or by the entity whose component it is.</summary>
    Row,

    /// <summary>One field of one row, which is the one shape that names a single value.</summary>
    Field,

    /// <summary>One entity, in every component it is in.</summary>
    Entity,

    /// <summary>One metric series, over the ticks that were sampled.</summary>
    Series,

    /// <summary>One def of the content the world was built from, with every field it holds.</summary>
    Def,

    /// <summary>The whole ID table: every dense ID of the run against the <c>pack:name</c> it stands for.</summary>
    Ids,

    /// <summary>Every inspector view the world's modules registered, with the title of each.</summary>
    Views,

    /// <summary>One inspector view's rows, as the module that registered it writes them.</summary>
    View,

    /// <summary>Every metric series the world holds, with how much history each of them holds.</summary>
    Metrics,

    /// <summary>
    /// Every system the world runs, grouped by the module that brought it, each with what its ticks cost.
    /// </summary>
    Systems,
}
