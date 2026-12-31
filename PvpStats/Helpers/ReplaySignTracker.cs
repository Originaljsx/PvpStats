using PvpStats.Types.Match.Timeline;
using System.Collections.Generic;
using System.Linq;

namespace PvpStats.Helpers;

//collects who has which target mark
public class ReplaySignTracker {
    public const int Count = 17;

    private readonly List<ReplaySign> _signs = [];
    private readonly ReplaySign?[] _active = new ReplaySign?[Count];
    //also has players who are too far away to be loaded
    private readonly Dictionary<uint, string> _players = [];

    public void SeePlayer(uint entityId, string alias) => _players[entityId] = alias;

    //marked entity id by sign, 0 or 0xE0000000 if unused
    public void See(float time, IReadOnlyList<uint> marked) {
        for(int i = 0; i < Count; i++) {
            string? player = i < marked.Count ? _players.GetValueOrDefault(marked[i]) : null;
            if(player == null) {
                _active[i] = null;
                continue;
            }
            if(_active[i]?.Player != player) {
                _active[i] = new() { Player = player, Sign = i, Start = time };
                _signs.Add(_active[i]!);
            }
            _active[i]!.End = time;
        }
    }

    public List<ReplaySign> Copy() => [.. _signs.Select(x => new ReplaySign { Player = x.Player, Sign = x.Sign, Start = x.Start, End = x.End })];
}
