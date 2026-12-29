using PvpStats.Helpers;
using PvpStats.Types.Event.CrystallineConflict;
using PvpStats.Types.Match;
using PvpStats.Types.Match.Timeline;
using PvpStats.Types.Player;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace PvpStats.Services.Website;

/// <summary>
/// What the plugin adds to a match beyond the game's scoreboard, as the website
/// takes it: the Advanced columns per player, and the 2D replay.
/// </summary>
internal static class WebsiteDetails {
    //samples closer together than this are left out: the replay moves smoothly between the rest
    private const int ReplayStep = 4;
    private const float JumpDistance = 30f;

    /// <summary>One player's Advanced columns with where they came from, or null when none were recorded.</summary>
    public static object? Advanced(CrystallineConflictMatch match, CrystallineConflictMatchTimeline? timeline, PlayerAlias player) {
        if(timeline == null || match.Flags.HasFlag(CCValidationFlag.InvalidDirector)) return null;
        //these go by fixed values per status, which a game patch can change
        bool validated = !match.Flags.HasFlag(CCValidationFlag.UnvalidatedGameVersion);
        var shield = validated ? timeline.PlayerShieldAnalytics?.GetValueOrDefault(player) ?? (timeline.PlayerShieldAnalytics != null ? new() : null) : null;
        var mitigation = validated ? timeline.PlayerMitigationAnalytics?.GetValueOrDefault(player) ?? (timeline.PlayerMitigationAnalytics != null ? new() : null) : null;
        var amplification = validated ? timeline.PlayerAmplificationAnalytics?.GetValueOrDefault(player) ?? (timeline.PlayerAmplificationAnalytics != null ? new() : null) : null;
        var healing = timeline.PlayerHealingAnalytics?.GetValueOrDefault(player) ?? (timeline.PlayerHealingAnalytics != null ? new() : null);
        if(shield == null && mitigation == null && amplification == null && healing == null) return null;
        return new {
            shield = shield == null ? null : new {
                given = Whole(shield.Given),
                effective = Whole(shield.Effective),
                absorbed = Whole(shield.Absorbed),
                blocked = shield.Blocked is { } blocked ? Whole(blocked) : (int?)null,
                statuses = shield.Statuses.ToDictionary(x => x.Key.ToString(), x => new[] { Whole(x.Value.Given), Whole(x.Value.Effective), x.Value.Applications }),
            },
            mitigation = mitigation == null ? null : new { total = Whole(mitigation.Mitigated), statuses = Rounded(mitigation.Statuses) },
            amplification = amplification == null ? null : new { total = Whole(amplification.Amplified), statuses = Rounded(amplification.Statuses) },
            healing = healing == null ? null : new {
                healed = Whole(healing.Healed),
                sources = Rounded(healing.Sources),
                effective = Rounded(healing.EffectiveSources),
                reduced = validated ? Rounded(healing.ReducedStatuses) : null,
            },
        };
    }

    /// <summary>
    /// The replay as compressed JSON, or null when there is none. Everything is
    /// whole numbers, and series hold the change from one to the next, which
    /// packs a match into about a fifth of what it takes here. Times are tenths
    /// of a second since recording began, positions tenths of a yalm.
    /// </summary>
    /// <param name="players">In the order they are sent, which is how the replay refers to them.</param>
    public static byte[]? Replay(CrystallineConflictMatch match, CrystallineConflictMatchTimeline? timeline, IReadOnlyList<PlayerAlias> players) {
        if(timeline?.Replay is not { } replay || match.MatchStartTime == null || match.MatchEndTime == null
            || match.Flags.HasFlag(CCValidationFlag.InvalidDirector)) return null;
        int Time(DateTime at) => Math.Clamp((int)Math.Round((at - replay.Start).TotalSeconds * 10), 0, 65535);
        int IndexOf(string? alias) => alias == null ? -1 : players.ToList().FindIndex(x => x.Equals(alias));

        List<object> tracks = [];
        foreach(var (alias, data) in replay.Players) {
            int index = IndexOf(alias);
            //anyone who is not in the match was only passing by before it began
            if(index < 0) continue;
            var samples = Thin(ReplayCodec.ReadPlayer(data));
            if(samples.Count == 0) continue;
            var gauge = LimitGaugeTrack.Read(replay.LimitGauge?.GetValueOrDefault(alias));
            tracks.Add(new {
                p = index,
                hp = replay.MaxHp.GetValueOrDefault(alias),
                t = Steps(samples.Select(x => Tenths(x.Time))),
                x = Steps(samples.Select(x => Tenths(x.X))),
                z = Steps(samples.Select(x => Tenths(x.Z))),
                r = Steps(samples.Select(x => (int)MathF.Round(x.Rotation / MathF.PI * 32f))),
                h = Steps(samples.Select(x => x.Hp == 0 ? 0 : Math.Max(1, (int)(x.Hp / 100)))),
                m = Steps(samples.Select(x => (int)(x.Mp / 100))),
                s = Steps(samples.Select(x => (int)x.Shield)),
                lt = Steps(gauge.Select(x => Tenths(x.Time))),
                lv = Steps(gauge.Select(x => (int)x.Percent)),
            });
        }
        if(tracks.Count == 0) return null;

        var crystal = ReplayCodec.ReadCrystal(replay.Crystal);
        object Progress(IEnumerable<ProgressEvent>? events) {
            var list = (events ?? []).OrderBy(x => x.Timestamp).ToList();
            return new { t = Steps(list.Select(x => Time(x.Timestamp))), v = Steps(list.Select(x => x.Points)) };
        }
        var content = new {
            v = 1,
            start = Time(match.MatchStartTime.Value),
            end = Time(match.MatchEndTime.Value),
            players = tracks,
            crystal = new { t = Steps(crystal.Select(x => Tenths(x.Time))), x = Steps(crystal.Select(x => Tenths(x.X))), z = Steps(crystal.Select(x => Tenths(x.Z))) },
            position = Progress(timeline.CrystalPosition),
            astra = Progress(timeline.TeamProgress?.GetValueOrDefault(CrystallineConflictTeamName.Astra)),
            umbra = Progress(timeline.TeamProgress?.GetValueOrDefault(CrystallineConflictTeamName.Umbra)),
            kills = (timeline.Kills ?? []).OrderBy(x => x.Timestamp)
                .Select(x => new[] { Time(x.Timestamp), IndexOf(x.Victim is { } victim ? victim.FullName : null), IndexOf(x.CreditedKiller is { } killer ? killer.FullName : null) }).Where(x => x[1] >= 0).ToArray(),
            kits = replay.Pickups?.OrderBy(x => x.Time).Select(x => new[] { Tenths(x.Time), IndexOf(x.Player), Tenths(x.X), Tenths(x.Z) })
                .Where(x => x[1] >= 0).ToArray(),
            //a cast has no path, so its action goes there, and for a limit break's circle who used it as well
            marks = (replay.Markers ?? []).Select(x => new[] { (int)x.Kind, Tenths(x.Start), Tenths(x.End), Tenths(x.X), Tenths(x.Z) }
                .Concat(x.Kind switch {
                    ReplayMarkerKind.Cast => [(int)x.Id],
                    ReplayMarkerKind.LimitCircle => [(int)x.Id, IndexOf(x.Player)],
                    _ => (x.Path ?? []).Select(Tenths),
                }).ToArray()).ToArray(),
            //who, when it began, when it was halved or -1, and when it ended
            guards = replay.Guards?.Select(x => new[] { IndexOf(x.Player), Tenths(x.Start), x.Cracked is { } cracked ? Tenths(cracked) : -1, Tenths(x.End) })
                .Where(x => x[0] >= 0).ToArray(),
            //who, and when they began and stopped casting Standard-issue Elixir
            elixirs = replay.Elixirs?.Select(x => new[] { IndexOf(x.Player), Tenths(x.Start), Tenths(x.End) }).Where(x => x[0] >= 0 && x[1] >= 0).ToArray(),
            //who each launch gave the feather boost to
            caught = (timeline.ArenaEvents ?? []).Where(x => x.Kind == ArenaEventKind.Turbulence)
                .Select(x => new[] { Time(x.Timestamp) }.Concat(x.Players.Select(IndexOf).Where(i => i >= 0)).ToArray()).ToArray(),
            heat = (timeline.ArenaEvents ?? []).Where(x => x.Kind == ArenaEventKind.HeatWave).Select(x => Time(x.Timestamp)).ToArray(),
        };
        using var packed = new MemoryStream();
        using(var gzip = new GZipStream(packed, CompressionLevel.SmallestSize)) {
            JsonSerializer.Serialize(gzip, content);
        }
        return packed.ToArray();
    }

    private static List<ReplayCodec.PlayerSample> Thin(List<ReplayCodec.PlayerSample> samples) {
        List<ReplayCodec.PlayerSample> kept = [];
        for(int i = 0; i < samples.Count; i++) {
            var sample = samples[i];
            if(kept.Count > 0 && i < samples.Count - 1) {
                var last = kept[^1];
                bool died = (sample.Hp == 0) != (last.Hp == 0);
                bool jumped = MathF.Abs(sample.X - last.X) + MathF.Abs(sample.Z - last.Z) > JumpDistance;
                //before standing still, the place someone stopped at has to be right
                bool stopped = samples[i + 1].Time - sample.Time > 0.5f;
                if(Tenths(sample.Time) - Tenths(last.Time) < ReplayStep && !died && !jumped && !stopped) continue;
            }
            kept.Add(sample);
        }
        return kept;
    }

    private static int Tenths(float value) => (int)MathF.Round(value * 10f);

    private static int Whole(double value) => (int)Math.Clamp(Math.Round(value), 0, 100_000_000);

    private static Dictionary<string, int>? Rounded(Dictionary<uint, double>? values) =>
        values?.Where(x => x.Value >= 0.5).ToDictionary(x => x.Key.ToString(), x => Whole(x.Value));

    //the first value, then the change to each next one
    internal static int[] Steps(IEnumerable<int> values) {
        int last = 0;
        return values.Select(x => {
            int step = x - last;
            last = x;
            return step;
        }).ToArray();
    }
}
