// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Sim;

/// <summary>
/// A call was refused because the world faulted: a tick of it failed, so what it holds is half of a tick that
/// did not happen and nothing may run it on. It derives from <see cref="InvalidOperationException"/>, which a
/// host that already guards against calls a world cannot take will catch, and carries the fault and the
/// failure itself, so the only way on is to restore the world from a save or a snapshot.
/// </summary>
/// <param name="message">Which call was refused and how the world broke.</param>
/// <param name="innerException">What the failed tick threw.</param>
public sealed class WorldFaultedException(string message, Exception? innerException = null)
    : InvalidOperationException(message, innerException)
{
    internal WorldFaultedException(WorldFault fault, string refusedCall)
        : this(
            string.Create(
                CultureInfo.InvariantCulture,
                $"{refusedCall} was refused: this world faulted on tick {fault.Tick}, where '{fault.Source}' "
                + $"of module '{fault.Module}' failed with {fault.ErrorType}: "
                + $"{fault.ErrorMessage} Restore the world from a save or snapshot to run it on."),
            fault.Cause)
    {
        Fault = fault;
        RefusedCall = refusedCall;
    }

    /// <summary>
    /// How the world broke: the same fault the world itself reads out, so a host that caught this never has
    /// to go back to the world for the tick, the system or the wording. Only a refusal the engine threw has
    /// one.
    /// </summary>
    public WorldFault? Fault { get; }

    /// <summary>The name of the call that was refused, for example <c>Advance</c>.</summary>
    public string RefusedCall { get; } = "";
}
