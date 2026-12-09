// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// Why a world could not be built: a module missing, a dependency cycle, two parts sharing an ID, or a module
/// that threw while it registered. One type, thrown only by <see cref="WorldBuilder.Build"/>, so a host
/// catches every load failure where it loads, and the message names the modules and parts involved (the
/// moddability rule: a bad mod fails loudly at load, naming its pack).
/// </summary>
/// <param name="message">What was wrong, naming every ID involved.</param>
/// <param name="innerException">What a module threw, when the failure was a module's own.</param>
public sealed class WorldLoadException(string message, Exception? innerException = null)
    : Exception(message, innerException);
