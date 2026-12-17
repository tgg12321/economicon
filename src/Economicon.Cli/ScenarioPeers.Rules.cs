// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

internal sealed partial class ScenarioPeers
{
    private readonly List<(int Peer, InvariantFailure Failure)> _brokenRules = [];

    public IReadOnlyList<(int Peer, InvariantFailure Failure)> BrokenRules => _brokenRules;

    private void RecordBrokenRules(long tick, InvariantFailedException broke)
    {
        for (var peer = 0; peer < _worlds.Length; peer++)
        {
            if (_worlds[peer].Tick == tick)
            {
                foreach (var failure in broke.Failures)
                {
                    _brokenRules.Add((peer, failure));
                }

                _logs[peer].Flush();
                return;
            }
        }
    }
}
