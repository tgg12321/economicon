// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Host;

/// <summary>PlaySession.Submit returns the scheduled tick.</summary>
public delegate long SubmitOrder(int slot, NamespacedId type, ReadOnlySpan<byte> payload);
