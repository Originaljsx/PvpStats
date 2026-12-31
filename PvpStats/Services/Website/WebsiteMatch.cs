using PvpStats.Types.Match;
using PvpStats.Types.Match.Timeline;
using PvpStats.Types.Player;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PvpStats.Services.Website;

//upload format for a match: the scoreboard, plus the Advanced columns, replay and timeline if the player opted in
//never includes account IDs, content IDs or chat
internal static class WebsiteMatch {
    private const int TeamSize = 5;

    //ranked and finished
    public static bool IsShareable(CrystallineConflictMatch match) =>
        match.MatchType == CrystallineConflictMatchType.Ranked
        && match.IsCompleted && !match.IsDeleted && !match.IsSpectated
        && match.Arena != null && match.MatchEndTime != null && match.LocalPlayer is not null
        && match.PostMatch is { } post
        && post.Teams.ContainsKey(CrystallineConflictTeamName.Astra) && post.Teams.ContainsKey(CrystallineConflictTeamName.Umbra)
        && post.Teams.Values.All(x => x.PlayerStats.Count is > 0 and <= TeamSize)
        && post.Teams.Values.All(x => x.PlayerStats.All(y => y.Player is not null && y.Job != null && y.Team != null));

    //timeline is null to send only the scoreboard. events includes the Timeline, Graphs and Actions tabs
    public static object Create(CrystallineConflictMatch match, CrystallineConflictMatchTimeline? timeline, bool events) {
        var post = match.PostMatch!;
        var rows = post.Teams.Values.SelectMany(x => x.PlayerStats).ToList();
        var left = Left(match);
        List<PlayerAlias> everyone = [.. rows.Select(x => x.Player!), .. left.Select(x => x.Player.Alias)];
        return new {
            clientId = match.Id.ToString(),
            map = match.Arena.ToString(),
            matchType = "Ranked",
            dataCenter = match.DataCenter,
            gameVersion = match.GameVersion,
            //the website prefers details from the newest version
            pluginVersion = match.PluginVersion,
            endedAt = EndedAt(match),
            durationS = Seconds(post.MatchDuration),
            winner = TeamName(post.MatchWinner) ?? TeamName(match.MatchWinner),
            progress = new {
                Astra = post.Teams[CrystallineConflictTeamName.Astra].Progress,
                Umbra = post.Teams[CrystallineConflictTeamName.Umbra].Progress,
            },
            uploader = new {
                name = match.LocalPlayer!.Name,
                world = match.LocalPlayer.HomeWorld,
                rankAfter = Rank(post.RankAfter),
                rankBefore = Rank(post.RankBefore),
            },
            replay = WebsiteDetails.Replay(match, timeline, everyone),
            signs = WebsiteDetails.Signs(match, timeline, everyone),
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

    //adds the rank before the match to one that was uploaded without it. the website finds the match by the player's scores
    //null if there's nothing to add
    public static object? RankBefore(CrystallineConflictMatch match) {
        var post = match.PostMatch!;
        var row = post.Teams.Values.SelectMany(x => x.PlayerStats).FirstOrDefault(x => x.Player!.Equals(match.LocalPlayer!));
        if(post.RankBefore == null || row == null) return null;
        return new {
            map = match.Arena.ToString(),
            endedAt = EndedAt(match),
            durationS = Seconds(post.MatchDuration),
            damageDealt = row.DamageDealt,
            damageTaken = row.DamageTaken,
            hpRestored = row.HPRestored,
            rankBefore = Rank(post.RankBefore),
        };
    }

    private static object? Rank(PlayerRank? rank) => rank == null ? null : new {
        tier = (int)rank.Tier,
        riser = rank.Riser,
        stars = rank.Stars,
        credit = rank.Credit,
    };

    private static string EndedAt(CrystallineConflictMatch match) =>
        match.MatchEndTime!.Value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    //leavers aren't on the scoreboard, so fill the open slots with players seen at the start
    internal static List<(CrystallineConflictTeamName Team, CrystallineConflictPlayer Player)> Left(CrystallineConflictMatch match) {
        var stayed = match.PostMatch!.Teams.Values.SelectMany(x => x.PlayerStats).Select(x => x.Player!).ToList();
        return match.PostMatch.Teams.SelectMany(x => (match.Teams.GetValueOrDefault(x.Key)?.Players ?? [])
            .Where(y => y.Job != null && !string.IsNullOrEmpty(y.Alias.HomeWorld) && !stayed.Any(z => z.Equals(y.Alias)))
            .DistinctBy(y => y.Alias.FullName).Take(TeamSize - x.Value.PlayerStats.Count).Select(y => (x.Key, y))).ToList();
    }

    private static int Seconds(TimeSpan time) => (int)Math.Round(time.TotalSeconds);

    private static string? TeamName(CrystallineConflictTeamName? team) =>
        team is CrystallineConflictTeamName.Astra or CrystallineConflictTeamName.Umbra ? team.ToString() : null;
}
