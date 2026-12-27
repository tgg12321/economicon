// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Platform;

/// <summary>The platform library (SDL) failed; the message carries its own error text.</summary>
public sealed class PlatformException(string message) : Exception(message);
