using PvpStats.Helpers;
using PvpStats.Services.Website;
using PvpStats.Types.Action;
using PvpStats.Types.Event;
using PvpStats.Types.Event.CrystallineConflict;
using PvpStats.Types.Match;
using PvpStats.Types.Match.Timeline;
using PvpStats.Types.Player;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace PvpStats.Tests.Website;

//checks the upload payload after a round trip through JSON
public class WebsiteUploadTests {
    private const uint ToxikonStatus = 3113, Galvanize = 3087, Guard = 3054, SkyShatter = 29498, SkyShatter2 = 29499, Cure = 29224;

    private static DateTime At(double seconds) => SampleMatch.Start.AddSeconds(seconds);
    private static BattleCharaSnapshot Snapshot(uint hp) => new(60_000, hp, 10_000, 5_000, 12, [new(Guard, 0, 3), new(0, 0, 0), new(360, 1, 0)]);

    private static byte[] Track(params ReplayCodec.PlayerSample[] samples) {
        using MemoryStream stream = new();
        using(BinaryWriter writer = new(stream)) {
            foreach(var sample in samples) ReplayCodec.Write(writer, sample);
        }
        return stream.ToArray();
    }

    private static byte[] CrystalTrack(params ReplayCodec.CrystalSample[] samples) {
        using MemoryStream stream = new();
        using(BinaryWriter writer = new(stream)) {
            foreach(var sample in samples) ReplayCodec.Write(writer, sample);
        }
        return stream.ToArray();
    }

    private static byte[] Uses(params ReplayCodec.UseSample[] samples) {
        using MemoryStream stream = new();
        using(BinaryWriter writer = new(stream)) {
            foreach(var sample in samples) ReplayCodec.Write(writer, sample);
        }
        return stream.ToArray();
    }

    //recording starts 10s before the gates open
    internal static CrystallineConflictMatchTimeline Timeline() {
        string me = SampleMatch.Name(0), healer = SampleMatch.Name(1), enemy = SampleMatch.Name(5);
        return new() {
            CrystalPosition = [new(At(20), 150), new(At(10), 100)],
            TeamProgress = new() { [CrystallineConflictTeamName.Astra] = [new(At(10), 0), new(At(30), 250)] },
            TeamMidProgress = new() { [CrystallineConflictTeamName.Umbra] = [new(At(40), 500)] },
            MapEvents = [new(At(90), CrystallineConflictMatchEvent.SpecialEvent), new(At(1), CrystallineConflictMatchEvent.CrystalUnchained)],
            ArenaEvents = [
                new(At(100)) { Kind = ArenaEventKind.Turbulence, Players = [enemy, "Not Here Siren"] },
                new(At(-5)) { Kind = ArenaEventKind.Feathers },
            ],
            Kills = [
                new(At(60.25), SampleMatch.Alias(5)) {
                    CreditedKiller = SampleMatch.Alias(0), VictimLastAliveMP = 2_500, VictimLastGuard = At(50.25),
                    VictimSnapshot = Snapshot(0), CreditedKillerSnapshot = Snapshot(30_000),
                },
                new(At(30), SampleMatch.Alias(1)) { KillerNameId = 11351 },
                new(At(31), new("Not Here", "Siren")),
            ],
            LimitBreakCasts = [new(At(50), SkyShatter, SampleMatch.Alias(2)) { X = -12.34f, Z = 5 }, new(At(52), SkyShatter2, SampleMatch.Alias(2))],
            LimitBreakEffects = [
                new(At(51), SkyShatter, SampleMatch.Alias(2)) { PlayerTargets = [SampleMatch.Alias(5)], Snapshots = new() { [enemy] = Snapshot(9_000) } },
                new(At(52), SkyShatter2, SampleMatch.Alias(2)) { PlayerTargets = [SampleMatch.Alias(5), SampleMatch.Alias(6)] },
            ],
            KeyActions = [new(At(15)) { ActionId = 29066, Kind = KeyActionKind.Defensive, Actor = me, Targets = [healer] }],
            PlayerTargetedActionAnalytics = new() { [healer] = new() { [Cure] = new() { Casts = 2, Targets = 2, PlayerAnalytics = new() { [me] = new() { Impacts = 2, Heal = 24_000 } } } } },
            NameIdTargetedStatusAnalytics = new() { [11351] = new() { [ToxikonStatus] = new() { Targets = 1, PlayerAnalytics = new() { [me] = new() { Damage = 70 } } } } },
            PlayerMedkitAnalytics = new() { [me] = new() { Impacts = 1, Heal = 15_000 } },
            PlayerShieldAnalytics = new() { [healer] = new() { Given = 10_500.4, Effective = 6_000.6, Absorbed = 0, Blocked = 12, Statuses = new() { [Galvanize] = new() { Given = 10_500.4, Effective = 6_000.6, Applications = 1 } } } },
            PlayerMitigationAnalytics = new() { [me] = new() { Mitigated = 5_000, Statuses = new() { [Guard] = 4_999.8, [ToxikonStatus] = 0.2 } } },
            PlayerAmplificationAnalytics = new() { [me] = new() { Amplified = 800, Statuses = new() { [ToxikonStatus] = 800 } } },
            PlayerHealingAnalytics = new() { [healer] = new() { Healed = 24_000, Sources = new() { [Cure] = 24_000 }, EffectiveSources = new() { [Cure] = 20_000 }, ReducedStatuses = new() { [3090] = 1_500 } } },
            Replay = new() {
                Start = At(-10),
                Players = new() {
                    [me] = Track(new(0, 0, 0, 0, 60_000, 10_000, 0), new(0.1f, 0.2f, 0, 0, 60_000, 10_000, 0), new(0.5f, 1, -2, MathF.PI, 50, 900, 10), new(0.6f, 1, -2, 0, 0, 0, 0), new(1, 1, -2, 0, 0, 0, 0)),
                    ["Not Here Siren"] = Track(new ReplayCodec.PlayerSample(0, 0, 0, 0, 1, 1, 0)),
                },
                MaxHp = new() { [me] = 60_000 },
                LimitGauge = new() { [me] = [0, 0, 5, 20, 0, 9] },
                Crystal = CrystalTrack(new(0, 0, 0), new(2, 3, -4)),
                Pickups = [new() { Time = 45, Player = me, X = 14, Z = -17 }],
                Markers = [
                    new() { Kind = ReplayMarkerKind.Tornado, Start = 1, End = 3, X = 1, Z = 2, Path = [1, 1, 2, 3, 4, 5] },
                    new() { Kind = ReplayMarkerKind.Cast, Id = 32365, Start = 1, End = 3, X = 1, Z = 2 },
                    new() { Kind = ReplayMarkerKind.LimitCircle, Id = 29266, Start = 1, End = 3, X = 1, Z = 2, Player = enemy },
                    new() { Kind = ReplayMarkerKind.Gold, Start = 1, End = 3, X = 1, Z = 2, Player = enemy },
                    new() { Kind = ReplayMarkerKind.Gold, Start = 1, End = 3, X = 1, Z = 2 },
                ],
                Guards = [new() { Player = me, Start = 20, Cracked = 21, End = 23 }, new() { Player = enemy, Start = 30, End = 34 }],
                Statuses = [new() { Player = enemy, Id = 1343, Start = 21, End = 22, Until = 23 }, new() { Player = enemy, Id = 3053, Start = 24, End = 29, Until = 30, Stacks = 2 }, new() { Player = "Not Here Siren", Id = 1343, Start = 1, End = 2, Until = 3 }],
                Elixirs = [new() { Player = me, Start = 40, End = 44 }],
                Uses = new() { [me] = Uses(new(1, 29056), new(2.5f, 41658)) },
                Signs = [new() { Player = enemy, Sign = 0, Start = 5, End = 25.2f }, new() { Player = "Not Here Siren", Sign = 1, Start = 1, End = 2 }],
            },
        };
    }

    private static JsonElement Send(CrystallineConflictMatch match, CrystallineConflictMatchTimeline? timeline = null, bool events = false) =>
        JsonSerializer.SerializeToElement(WebsiteMatch.Create(match, timeline, events));

    private static JsonElement Unpack(JsonElement packed) {
        using GZipStream gzip = new(new MemoryStream(packed.GetBytesFromBase64()), CompressionMode.Decompress);
        return JsonDocument.Parse(gzip).RootElement;
    }

    private static void Same(string expected, JsonElement actual) => Assert.Equal(expected.Replace(" ", ""), actual.GetRawText());

    [Fact]
    public void Takes_only_ranked_matches_that_were_played_to_the_end() {
        Assert.True(WebsiteMatch.IsShareable(SampleMatch.Create()));
        Action<CrystallineConflictMatch>[] reasons = [
            x => x.MatchType = CrystallineConflictMatchType.Casual,
            x => x.MatchType = CrystallineConflictMatchType.Custom,
            x => x.IsCompleted = false,
            x => x.IsDeleted = true,
            x => x.LocalPlayer = new("Only Watching", "Siren"),
            x => x.LocalPlayer = null,
            x => x.Arena = null,
            x => x.MatchEndTime = null,
            x => x.PostMatch = null,
            x => x.PostMatch!.Teams.Remove(CrystallineConflictTeamName.Umbra),
            x => x.PostMatch!.Teams[CrystallineConflictTeamName.Umbra].PlayerStats.Clear(),
            x => x.PostMatch!.Teams[CrystallineConflictTeamName.Umbra].PlayerStats[0].Job = null,
        ];
        for(int i = 0; i < reasons.Length; i++) {
            var match = SampleMatch.Create();
            reasons[i](match);
            Assert.False(WebsiteMatch.IsShareable(match), $"reason {i}");
        }
    }

    [Fact]
    public void Sends_the_scoreboard() {
        var match = SampleMatch.Create();
        var sent = Send(match);
        Assert.Equal(["clientId", "map", "matchType", "dataCenter", "gameVersion", "pluginVersion", "endedAt", "durationS", "winner", "progress", "uploader", "replay", "signs", "timeline", "players", "left"],
            sent.EnumerateObject().Select(x => x.Name));
        Assert.Equal(match.Id.ToString(), sent.GetProperty("clientId").GetString());
        Same("\"CloudNine\"", sent.GetProperty("map"));
        Same("\"Ranked\"", sent.GetProperty("matchType"));
        Same("\"2026-12-01T12:04:00.000Z\"", sent.GetProperty("endedAt"));
        Same("240", sent.GetProperty("durationS"));
        Same("\"Astra\"", sent.GetProperty("winner"));
        Same("""{"Astra":100,"Umbra":43.7}""", sent.GetProperty("progress"));
        Assert.Equal("""{"name":"Test Alfa","world":"Siren","rankAfter":{"tier":6,"riser":null,"stars":null,"credit":1234},"rankBefore":{"tier":5,"riser":1,"stars":2,"credit":0}}""", sent.GetProperty("uploader").GetRawText());
        Assert.Equal(10, sent.GetProperty("players").GetArrayLength());
        Assert.Equal("""{"name":"Test Bravo","world":"Siren","team":"Astra","job":"WHM","tier":5,"riser":2,"kills":1,"deaths":1,"assists":5,"damageDealt":500001,"damageTaken":400001,"hpRestored":300001,"crystalS":11,"advanced":null}""",
            sent.GetProperty("players")[1].GetRawText());
        Same("[]", sent.GetProperty("left"));
    }

    [Fact]
    public void Sends_the_rank_before_an_uploaded_match() {
        var match = SampleMatch.Create();
        Assert.Equal("""{"map":"CloudNine","endedAt":"2026-12-01T12:04:00.000Z","durationS":240,"damageDealt":500000,"damageTaken":400000,"hpRestored":300000,"rankBefore":{"tier":5,"riser":1,"stars":2,"credit":0}}""",
            JsonSerializer.Serialize(WebsiteMatch.RankBefore(match)));
        match.PostMatch!.RankBefore = null;
        Assert.Null(WebsiteMatch.RankBefore(match));
        Assert.Equal(JsonValueKind.Null, Send(match).GetProperty("uploader").GetProperty("rankBefore").ValueKind);
    }

    [Fact]
    public void Sends_the_end_in_UTC_whatever_the_PC_is_set_to() {
        var match = SampleMatch.Create();
        match.MatchEndTime = SampleMatch.End.ToLocalTime();
        Same("\"2026-12-01T12:04:00.000Z\"", Send(match).GetProperty("endedAt"));
    }

    [Theory]
    [InlineData("fi-FI")] //12.04.00
    [InlineData("da-DK")]
    [InlineData("th-TH")] //year 2569
    public void Sends_the_same_date_from_any_Windows_region(string region) {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(region);
        try {
            Same("\"2026-12-01T12:04:00.000Z\"", Send(SampleMatch.Create()).GetProperty("endedAt"));
        } finally {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Never_sends_account_or_content_IDs() {
        var match = SampleMatch.Create();
        var sent = Send(match, Timeline(), true);
        foreach(var text in new[] { sent.GetRawText(), Unpack(sent.GetProperty("replay")).GetRawText(), Unpack(sent.GetProperty("timeline")).GetRawText() }) {
            Assert.DoesNotContain("987654321", text);
            Assert.DoesNotContain("123456789", text);
            Assert.DoesNotContain("accountId", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("contentId", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Sends_only_the_scoreboard_unless_the_player_agreed_to_more() {
        var plain = Send(SampleMatch.Create());
        Assert.Equal(JsonValueKind.Null, plain.GetProperty("replay").ValueKind);
        Assert.Equal(JsonValueKind.Null, plain.GetProperty("timeline").ValueKind);
        var details = Send(SampleMatch.Create(), Timeline(), events: false);
        Assert.Equal(JsonValueKind.String, details.GetProperty("replay").ValueKind);
        Assert.Equal(JsonValueKind.Null, details.GetProperty("timeline").ValueKind);
    }

    [Fact]
    public void Lists_who_left_apart_from_the_scoreboard() {
        var match = SampleMatch.Create();
        match.PostMatch!.Teams[CrystallineConflictTeamName.Umbra].PlayerStats.RemoveAt(4);
        var sent = Send(match);
        Assert.Equal(9, sent.GetProperty("players").GetArrayLength());
        Assert.Equal("""[{"name":"Test Juliett","world":"Siren","team":"Umbra","job":"PCT","tier":5,"riser":2}]""", sent.GetProperty("left").GetRawText());
    }

    [Fact]
    public void Never_lists_more_than_five_a_team() {
        var match = SampleMatch.Create();
        //replacement joined, so 6 players on one team
        match.Teams[CrystallineConflictTeamName.Umbra].Players.Add(new(new("Came Later", "Siren"), Job.SAM));
        Same("[]", Send(match).GetProperty("left"));
    }

    [Fact]
    public void Sends_the_Advanced_columns() {
        var players = Send(SampleMatch.Create(), Timeline()).GetProperty("players");
        Same("""
            {"shield":{"given":10500,"effective":6001,"absorbed":0,"blocked":12,"statuses":{"3087":[10500,6001,1]}},"mitigation":{"total":0,"statuses":{}},"amplification":{"total":0,"statuses":{}},"healing":{"healed":24000,"sources":{"29224":24000},"effective":{"29224":20000},"reduced":{"3090":1500}}}
            """.Trim(), players[1].GetProperty("advanced"));
        //values that round to 0 are dropped
        Same("""{"total":5000,"statuses":{"3054":5000}}""", players[0].GetProperty("advanced").GetProperty("mitigation"));
        Same("""{"total":800,"statuses":{"3113":800}}""", players[0].GetProperty("advanced").GetProperty("amplification"));
    }

    [Fact]
    public void Leaves_out_columns_that_go_by_fixed_values_after_a_game_patch() {
        var match = SampleMatch.Create();
        match.Flags = CCValidationFlag.UnvalidatedGameVersion;
        var advanced = Send(match, Timeline()).GetProperty("players")[1].GetProperty("advanced");
        foreach(var name in new[] { "shield", "mitigation", "amplification" }) Assert.Equal(JsonValueKind.Null, advanced.GetProperty(name).ValueKind);
        Same("24000", advanced.GetProperty("healing").GetProperty("healed"));
        Assert.Equal(JsonValueKind.Null, advanced.GetProperty("healing").GetProperty("reduced").ValueKind);
    }

    [Fact]
    public void Sends_no_details_that_cannot_be_trusted() {
        var match = SampleMatch.Create();
        match.Flags = CCValidationFlag.InvalidDirector;
        var sent = Send(match, Timeline(), true);
        Assert.Equal(JsonValueKind.Null, sent.GetProperty("replay").ValueKind);
        Assert.Equal(JsonValueKind.Null, sent.GetProperty("timeline").ValueKind);
        Assert.All(sent.GetProperty("players").EnumerateArray(), x => Assert.Equal(JsonValueKind.Null, x.GetProperty("advanced").ValueKind));
    }

    [Fact]
    public void Packs_the_replay() {
        var replay = Unpack(Send(SampleMatch.Create(), Timeline()).GetProperty("replay"));
        Same("100", replay.GetProperty("start"));
        Same("2500", replay.GetProperty("end"));
        //players not in the match are dropped. so is the 0.1s sample, too close to the previous one
        var me = Assert.Single(replay.GetProperty("players").EnumerateArray());
        Same("0", me.GetProperty("p"));
        Same("60000", me.GetProperty("hp"));
        Same("[0,5,1,4]", me.GetProperty("t"));
        Same("[0,10,0,0]", me.GetProperty("x"));
        Same("[0,-20,0,0]", me.GetProperty("z"));
        //1 HP must not round down to dead
        Same("[600,-599,-1,0]", me.GetProperty("h"));
        Same("[0,20]", me.GetProperty("lt"));
        Same("[5,4]", me.GetProperty("lv"));
        Same("[10,15]", me.GetProperty("ut"));
        Same("[29056,41658]", me.GetProperty("ua"));
        Same("""{"t":[0,20],"x":[0,30],"z":[0,-40]}""", replay.GetProperty("crystal"));
        Same("""{"t":[200,100],"v":[100,50]}""", replay.GetProperty("position"));
        Same("""{"t":[200,200],"v":[0,250]}""", replay.GetProperty("astra"));
        Same("[[400,1,-1],[702,5,0]]", replay.GetProperty("kills"));
        Same("[[450,0,140,-170]]", replay.GetProperty("kits"));
        Same("[[3,10,30,10,20,10,10,20,30,40,50],[11,10,30,10,20,32365],[15,10,30,10,20,29266,5],[7,10,30,10,20,5],[7,10,30,10,20]]", replay.GetProperty("marks"));
        Same("[[0,200,210,230],[5,300,-1,340]]", replay.GetProperty("guards"));
        Same("[[5,1343,210,220,230],[5,3053,240,290,300,2]]", replay.GetProperty("statuses"));
        Same("[[0,400,440]]", replay.GetProperty("elixirs"));
        Same("[[1100,5]]", replay.GetProperty("caught"));
    }

    [Fact]
    public void Sends_target_marks_from_when_the_gates_open() {
        Same("[[5,0,-50,152]]", Send(SampleMatch.Create(), Timeline()).GetProperty("signs"));
        var older = Timeline();
        older.Replay!.Signs = null;
        Same("null", Send(SampleMatch.Create(), older).GetProperty("signs"));
    }

    [Fact]
    public void Packs_the_timeline() {
        var timeline = Unpack(Send(SampleMatch.Create(), Timeline(), true).GetProperty("timeline"));
        Same("24000", timeline.GetProperty("end"));
        Same("false", timeline.GetProperty("late"));
        Same("""{"t":[1000,1000],"v":[100,50]}""", timeline.GetProperty("crystal"));
        Same("""{"t":[4000],"v":[500]}""", timeline.GetProperty("umbraMid"));
        Same("[9000]", timeline.GetProperty("special"));

        //sorted, and without players who aren't in the match
        var kills = timeline.GetProperty("kills");
        Assert.Equal(2, kills.GetArrayLength());
        Same("""{"t":3000,"v":1,"k":-1,"npc":11351,"mp":null,"guard":null,"vs":null,"ks":null}""", kills[0]);
        Same("""{"t":6025,"v":5,"k":0,"npc":null,"mp":2500,"guard":1000,"vs":[60000,0,10000,5000,12,[[3054,0]]],"ks":[60000,30000,10000,5000,12,[[3054,0]]]}""", kills[1]);

        //both Sky Shatter hits count as one use
        var limit = Assert.Single(timeline.GetProperty("limits").EnumerateArray());
        Same("""{"t":5000,"hit":5100,"a":2,"id":29498,"on":-1,"all":[5,6],"cs":null,"es":{"5":[60000,9000,10000,5000,12,[[3054,0]]]},"at":[-123,50]}""", limit);

        Same("[[10000,3,0,5]]", timeline.GetProperty("arena"));
        Same("[[1500,0,29066,0,0,1]]", timeline.GetProperty("keys"));
        Same("[[1,0,29224,2,2,[[0,2,0,0,0,0,24000,0,0,0]]],[-11352,1,3113,0,1,[[0,0,0,0,70,0,0,0,0,0]]]]", timeline.GetProperty("actions"));
        Same("[[0,1,15000]]", timeline.GetProperty("kits"));
    }

    [Fact]
    public void Says_when_the_beginning_is_missing() {
        var match = SampleMatch.Create();
        match.MatchStartTime = match.DutyStartTime;
        Same("true", Unpack(Send(match, Timeline(), true).GetProperty("timeline")).GetProperty("late"));
    }
}
