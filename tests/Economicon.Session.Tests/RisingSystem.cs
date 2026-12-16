// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Session.Tests;

/// <summary>Raises the tide by a fraction of a metre each tick, so the store holds a decimal number.</summary>
internal sealed class RisingSystem(TableStore heights) : ISystem
{
    private const double RisesBy = 0.25;

    public void Run(in SystemContext context) => heights.Write<double>(TideModule.Column)[0] += RisesBy;
}
