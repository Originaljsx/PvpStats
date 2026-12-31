using PvpStats.Types.Match.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PvpStats.Helpers;

//collects the statuses in ReplayStatusData from samples of each player's status list
public class ReplayStatusTracker {
    //a status lasting this much longer than before was applied again
    private const float RefreshSeconds = 0.5f;
    private static readonly HashSet<uint> Recorded = [.. ReplayStatusData.Statuses.Select(x => x.Id), ReplayStatusData.SwiftSprint, ReplayStatusData.Hardcore, ReplayStatusData.RadiantAegis];

    private readonly List<ReplayStatus> _statuses = [];
    private readonly Dictionary<(string Player, uint Id), ReplayStatus> _active = [];

    //remaining is negative until the countdown starts
    public void See(string alias, float time, IEnumerable<(uint Id, float Remaining)> statuses) {
        HashSet<uint> seen = [];
        foreach(var (id, remaining) in statuses) {
            if(!Recorded.Contains(id)) continue;
            seen.Add(id);
            float until = time + Math.Abs(remaining);
            if(!_active.TryGetValue((alias, id), out var status) || until > status.Until + RefreshSeconds) {
                status = new() { Player = alias, Id = id, Start = time, Until = until };
                _active[(alias, id)] = status;
                _statuses.Add(status);
            }
            status.Until = Math.Max(status.Until, until);
            status.End = time;
        }
        foreach(var key in _active.Keys.Where(x => x.Player == alias && !seen.Contains(x.Id)).ToList()) {
            _active.Remove(key);
        }
    }

    public List<ReplayStatus> Copy() => [.. _statuses.Select(x => new ReplayStatus { Player = x.Player, Id = x.Id, Start = x.Start, End = x.End, Until = x.Until })];
}
