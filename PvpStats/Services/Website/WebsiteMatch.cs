using PvpStats.Types.Match;
using PvpStats.Types.Match.Timeline;
using PvpStats.Types.Player;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PvpStats.Services.Website;

/// <summary>
/// A match as the website takes it: the final scoreboard and, for players who
/// agreed to it, the Advanced columns, the 2D replay and what the other tabs show. Account and content
/// IDs and chat are never part of it.
/// </summary>
internal static class WebsiteMatch {
    private const int TeamSize = 5;

    /// <summary>Whether a match can be shared: ranked and finished. The game's scoreboard is missing whoever left.</summary>
    public static bool IsShareable(CrystallineConflictMatch match) =>
        match.MatchType == CrystallineConflictMatchType.Ranked
        && match.IsCompleted && !match.IsDeleted && !match.IsSpectated
        && match.Arena != null && match.MatchEndTime != null && match.LocalPlayer is not null
        && match.PostMatch is { } post
        && post.Teams.ContainsKey(CrystallineConflictTeamName.Astra) && post.Teams.ContainsKey(CrystallineConflictTeamName.Umbra)
        && post.Teams.Values.All(x => x.PlayerStats.Count is > 0 and <= TeamSize)
        && post.Teams.Values.All(x => x.PlayerStats.All(y => y.Player is not null && y.Job != null && y.Team != null));

    /// <param name="timeline">Null to send only the game's own scoreboard.</param>
    /// <param name="events">Whether what the Timeline, Graphs and Actions tabs show goes along.</param>
    public static object Create(CrystallineConflictMatch match, CrystallineConflictMatchTimeline? timeline, bool events) {
        var post = match.PostMatch!;
        var rows = post.Teams.Values.SelectMany(x => x.PlayerStats).ToList();
        var left = Left(match);
        var after = post.RankAfter;
        List<PlayerAlias> everyone = [.. rows.Select(x => x.Player!), .. left.Select(x => x.Player.Alias)];
        return new {
            clientId = match.Id.ToString(),
            map = match.Arena.ToString(),
            matchType = "Ranked",
            dataCenter = match.DataCenter,
            gameVersion = match.GameVersion,
            //the website keeps the details recorded by the newest version
            pluginVersion = match.PluginVersion,
            endedAt = match.MatchEndTime!.Value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
            durationS = Seconds(post.MatchDuration),
            winner = TeamName(post.MatchWinner) ?? TeamName(match.MatchWinner),
            progress = new {
                Astra = post.Teams[CrystallineConflictTeamName.Astra].Progress,
                Umbra = post.Teams[CrystallineConflictTeamName.Umbra].Progress,
            },
            uploader = new {
                name = match.LocalPlayer!.Name,
                world = match.LocalPlayer.HomeWorld,
                rankAfter = after == null ? null : new {
                    tier = (int)after.Tier,
                    riser = after.Riser,
                    stars = after.Stars,
                    credit = after.Credit,
                },
            },
            replay = WebsiteDetails.Replay(match, timeline, everyone),
            timeline = events ? WebsiteTimeline.Create(match, timeline, everyone) : null,
            players = rows.Select(x => new {
                name = x.Player!.Name,
                world = x.Player.HomeWorld,
                team = TeamName(x.Team),
                job = x.Job.ToString(),
                tier = (int)(x.PlayerRank?.Tier ?? ArenaTier.None),
                riser = x.PlayerRank?.Riser,
                kills = x.Kills,
                deaths = x.Deaths,
                assists = x.Assists,
                damageDealt = x.DamageDealt,
                damageTaken = x.DamageTaken,
                hpRestored = x.HPRestored,
                crystalS = Seconds(x.TimeOnCrystal),
                advanced = WebsiteDetails.Advanced(match, timeline, x.Player),
            }).ToArray(),
            left = left.Select(x => new {
                name = x.Player.Alias.Name,
                world = x.Player.Alias.HomeWorld,
                team = TeamName(x.Team),
                job = x.Player.Job.ToString(),
                tier = (int)(x.Player.Rank?.Tier ?? ArenaTier.None),
                riser = x.Player.Rank?.Riser,
            }).ToArray(),
        };
    }

    /// <summary>Who was seen at the start and is not on the scoreboard, up to the places it leaves open.</summary>
    private static List<(CrystallineConflictTeamName Team, CrystallineConflictPlayer Player)> Left(CrystallineConflictMatch match) {
        var stayed = match.PostMatch!.Teams.Values.SelectMany(x => x.PlayerStats).Select(x => x.Player!).ToList();
        return match.PostMatch.Teams.SelectMany(x => (match.Teams.GetValueOrDefault(x.Key)?.Players ?? [])
            .Where(y => y.Job != null && !string.IsNullOrEmpty(y.Alias.HomeWorld) && !stayed.Any(z => z.Equals(y.Alias)))
            .DistinctBy(y => y.Alias.FullName).Take(TeamSize - x.Value.PlayerStats.Count).Select(y => (x.Key, y))).ToList();
    }

    private static int Seconds(TimeSpan time) => (int)Math.Round(time.TotalSeconds);

    private static string? TeamName(CrystallineConflictTeamName? team) =>
        team is CrystallineConflictTeamName.Astra or CrystallineConflictTeamName.Umbra ? team.ToString() : null;
}
