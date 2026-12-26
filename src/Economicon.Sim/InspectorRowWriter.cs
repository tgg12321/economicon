// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// What writing one inspector view's rows does: it adds every row the view has to
/// <paramref name="rows"/>, in the order a reader should see them.
/// </summary>
/// <remarks>
/// Called on the thread that owns the world, between two ticks, so it may read the world's stores - and
/// never inside a tick. It reads and never writes: a view says what the world holds, and anything that
/// changes it is a command. Whatever it throws is the answer's refusal, naming the view and the module that
/// registered it, so a broken mod costs the run nothing else.
/// </remarks>
/// <param name="rows">What to write the rows into.</param>
public delegate void InspectorRowWriter(InspectorRows rows);
