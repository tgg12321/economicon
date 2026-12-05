// SPDX-License-Identifier: AGPL-3.0-only

namespace TradeGame.Engine.Core;

/// <summary>Identity of the engine build. Placeholder until the first real subsystem lands.</summary>
public static class EngineInfo
{
    public const string Name = "TradeGame Engine";

    /// <summary>Version of the data contract the engine exposes to games (bumped on breaking changes).</summary>
    public const int ContractVersion = 0;
}
