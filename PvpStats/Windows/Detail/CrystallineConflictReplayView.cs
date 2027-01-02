using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Lumina.Excel.Sheets;
using PvpStats.Helpers;
using PvpStats.Services.Website;
using PvpStats.Types.Action;
using PvpStats.Types.Match;
using PvpStats.Types.Match.Timeline;
using PvpStats.Types.Event;
using PvpStats.Types.Player;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace PvpStats.Windows.Detail;

//"Replay" tab of the match details. top-down playback on the game's map
internal class CrystallineConflictReplayView {
    private const float MapTextureSize = 2048f;
    //images/arenas. yalms along each side
    private const float ArenaImageYalms = 256f;
    //images/models, from above and facing south. width of the picture and longest side of the model in yalms
    private static readonly Dictionary<string, (float Width, float Longest)> Models = new() {
        ["crystal"] = (4.2f, 8.34f),
        ["yojimbo"] = (6.2f, 6.14f),
        ["onmyoji"] = (4.4f, 6.27f),
        ["antlion"] = (13.2f, 13f),
        ["sabotender"] = (3f, 4.04f),
        ["acutender"] = (3.6f, 7.3f),
        ["bomb"] = (5.4f, 4.98f),
        ["bomborb"] = (3f, 3.55f),
        ["feather"] = (6.4f, 6.28f),
        ["tornado"] = (9.2f, 9.06f),
        ["swiftorb"] = (4.6f, 4.4f),
        ["gold"] = (3.8f, 3.42f),
        ["geyser"] = (12.4f, 12.32f),
        ["chocobastion"] = (18f, 18f),
        ["mesotes"] = (10.8f, 10.6f),
        ["doton"] = (10f, 10f),
        ["saltpuddle"] = (10f, 10f),
        ["seraph"] = (1.2f, 1.29f),
        ["bishop"] = (1.2f, 1.12f),
    };
    //zoomed out, they're drawn bigger than they are, up to this many pixels
    private const float ModelPixels = 48f;
    //the crystal is in the way at its real size
    private const float CrystalScale = 0.5f;
    private const float CrystalPixels = 30f;
    //pickups, since there can be many at once
    private const float PickupPixels = 28f;
    private const float FeatherPixels = 38f;
    //radians a second
    private const float TornadoSpin = 6f;
    private static readonly string[] ViewLabels = ["2D", "Simple 2D"];
    private static readonly string[] SpeedLabels = ["0.5x", "1x", "2x", "4x", "8x"];
    private static readonly float[] Speeds = [0.5f, 1f, 2f, 4f, 8f];

    private sealed class Track {
        public PlayerAlias Alias = PlayerAlias.Unknown;
        public Job? Job;
        public bool Friendly;
        public bool Local;
        //null if they stayed
        public float? LeftAt;
        public uint MaxHp;
        public List<ReplayCodec.PlayerSample> Samples = [];
        //empty if not recorded
        public List<LimitGaugeTrack.Sample> LimitGauge = [];
        //shrunk by the Onmyoji
        public List<(float From, float To)> Minis = [];
        //caught a feather
        public List<(float From, float To)> Boosts = [];
        //casting Standard-issue Elixir
        public List<(float From, float To)> Elixirs = [];
        public List<ReplayGuard> Guards = [];
        //null if not recorded
        public List<(float Start, float End)>? GuardCooldowns;
        //also null for other jobs
        public List<(float Start, float End)>? GuardianCooldowns;
        public List<ReplayStatus> Statuses = [];
        public List<ReplaySign> Signs = [];
        //only the ones with an icon
        public List<ReplayCodec.UseSample> Uses = [];
    }

    //pickups closer than this are the same kit. only for arenas missing from MedicineKitData
    private const float KitRadius = 3f;

    private sealed class Kit {
        public Vector2 Position;
        public List<(float Time, string Name, bool Friendly)> Pickups = [];
    }

    private readonly Plugin _plugin;
    private readonly CrystallineConflictMatch _match;
    private readonly CrystallineConflictMatchTimeline _timeline;
    private readonly DateTime _start;
    private readonly List<Track> _tracks = [];
    private readonly List<ReplayCodec.CrystalSample> _crystal;
    private readonly List<(float Time, string Text, bool Friendly)> _knockouts = [];
    private readonly List<Kit> _kits = [];
    private readonly List<ReplayMarker> _markers = [];
    private readonly List<ReplayMarker> _circles = [];
    private readonly List<LimitUse> _limitEffects = [];
    //Target is who it's on. Position is where the pet was placed
    private readonly record struct LimitUse(LimitBreakEffectData.Effect Effect, Track Caster, Track Target, Vector2? Position, float Start, float End);
    //start times
    private readonly List<float> _heatWaves = [];
    //times the feathers spawn
    private readonly List<float> _winds = [];
    //feather -> who caught it
    private readonly Dictionary<ReplayMarker, Track> _catches = [];
    private readonly List<(ReplayMarkerKind Kind, Vector2 Position, float From, float To)> _creatures = [];
    private readonly bool _hasKits;
    //Standard-issue Elixir, also used for medkits
    private readonly uint _kitIcon;
    private readonly uint _heatWaveIcon;
    private readonly uint _windIcon;
    private readonly uint _miniIcon;
    private readonly uint _guardIcon;
    private readonly uint _guardHalvedIcon;
    //the actions', for the cooldowns
    private readonly uint _guardActionIcon;
    private readonly uint _guardianActionIcon;
    //status id -> icon
    private readonly Dictionary<uint, uint> _statusIcons = [];
    //icon -> tooltip
    private readonly Dictionary<uint, (string Name, string Tip)> _iconTips = [];
    private readonly bool _hasStatuses;
    //by sign
    private readonly uint[] _signIcons = new uint[ReplaySignTracker.Count];
    private readonly bool _hasSigns;
    private readonly bool _hasUses;
    //action id -> icon
    private readonly Dictionary<uint, uint> _actionIcons = [];
    private readonly bool _hasAmplification;
    private readonly CrystallineConflictTeamName _leftTeam;
    private readonly CrystallineConflictTeamName _rightTeam;
    private readonly float _matchStart;
    private readonly float _begin;
    private readonly float _end;

    //bounds of all recorded positions. the spawns are at the ends
    private readonly Vector2 _arenaMin;
    private readonly Vector2 _arenaMax;
    private readonly string? _mapPath;
    private readonly float _mapScale = 1f;
    private readonly Vector2 _mapOffset;
    private readonly string? _arenaImage;
    private readonly Vector2 _arenaMiddle;

    //_centre is a world position, null until they move or zoom. zoom is relative to fitting everywhere the players went
    private Vector2? _picked;
    private Vector2 _centre;
    private float _zoom = 1f;
    private bool _dragged;

    private float _time;
    private bool _playing;
    private int _speed = 1;
    private bool _showNames = true;
    private bool _showKits = true;
    private bool _showArena = true;
    private bool _showLimitBreaks = true;
    private bool _showAbilities = true;
    private bool _showStatuses = true;
    private bool _showSigns = true;
    private bool _showUses = true;
    private bool _showAmplification;
    private bool _follow;
    private Track? _selected;
    private readonly ReplayEventList _eventList;

    //rects are x0, y0, x1, y1 on a 1024x512 texture
    private const string GaugeTexture = "ui/uld/PvPMKSGauge_hr1.tex";
    private static readonly Vector4 GaugeFrame = new(2, 6, 424, 52);
    private static readonly Vector4 GaugePlate = new(429, 3, 835, 56);
    private const uint Blue = 0xFFE88F3F;
    private const uint Red = 0xFF3C45E0;
    private const float MatchSeconds = 300f;
    private static readonly Vector2[] TextOutline = [new(-1, -1), new(0, -1), new(1, -1), new(-1, 0), new(1, 0), new(-1, 1), new(0, 1), new(1, 1)];

    public CrystallineConflictReplayView(Plugin plugin, CrystallineConflictMatch match, CrystallineConflictMatchTimeline timeline, Func<MatchEvent, List<ReplayWord>> describe) {
        _plugin = plugin;
        _eventList = new(plugin, describe);
        _match = match;
        _timeline = timeline;
        var replay = timeline.Replay!;
        _start = replay.Start;
        //own team on the left, like in game
        _leftTeam = match.LocalPlayerTeam?.TeamName ?? CrystallineConflictTeamName.Astra;
        _rightTeam = _leftTeam == CrystallineConflictTeamName.Astra ? CrystallineConflictTeamName.Umbra : CrystallineConflictTeamName.Astra;

        var left = match.PostMatch == null || timeline.MissedTheEnd() ? [] : WebsiteMatch.Left(match);
        foreach(var (alias, data) in replay.Players) {
            var player = match.Players?.FirstOrDefault(x => x.Alias.Equals(alias));
            //seen before the match started, but not in it
            if(player == null) continue;
            var samples = ReplayCodec.ReadPlayer(data, (timeline.Kills ?? []).Where(x => x.Victim?.FullName == alias).Select(x => (float)(x.Timestamp - replay.Start).TotalSeconds));
            if(samples.Count == 0) continue;
            _tracks.Add(new() {
                Alias = player.Alias,
                Job = player.Job,
                Friendly = player.Team == _leftTeam,
                Local = match.LocalPlayer is not null && match.LocalPlayer.Equals(player.Alias),
                LeftAt = left.Any(x => x.Player.Alias.Equals(player.Alias)) ? samples[^1].Time : null,
                MaxHp = replay.MaxHp.TryGetValue(alias, out uint maxHp) ? maxHp : 0,
                Samples = samples,
                LimitGauge = LimitGaugeTrack.Read(replay.LimitGauge?.GetValueOrDefault(alias)),
                Elixirs = [.. (replay.Elixirs ?? []).Where(x => x.Player == alias).Select(x => (x.Start, x.End))],
                Guards = [.. (replay.Guards ?? []).Where(x => x.Player == alias)],
                GuardCooldowns = GuardStarts(alias) is { } starts ? ReplayStatusData.Cooldowns(starts, samples) : null,
                GuardianCooldowns = player.Job == Job.PLD && KeyActionStarts(alias, [(uint)Types.Action.KeyAction.Guardian]) is { } guardians ? ReplayStatusData.Cooldowns(guardians, samples) : null,
                Statuses = [.. (replay.Statuses ?? []).Where(x => x.Player == alias)],
                Signs = [.. (replay.Signs ?? []).Where(x => x.Player == alias)],
            });
        }
        _tracks = [.. _tracks.OrderByDescending(x => x.Friendly).ThenBy(x => x.Job)];
        _crystal = ReplayCodec.ReadCrystal(replay.Crystal);

        float last = _tracks.Count > 0 ? _tracks.Max(x => x.Samples[^1].Time) : 0;
        _matchStart = match.MatchStartTime is { } start ? (float)(start - replay.Start).TotalSeconds : 0;
        _begin = Math.Clamp(_matchStart - 3f, 0, last);
        _end = match.MatchEndTime is { } end ? Math.Clamp((float)(end - replay.Start).TotalSeconds + 3f, _begin, last) : last;
        _time = _begin;

        foreach(var kill in timeline.Kills ?? []) {
            float time = (float)(kill.Timestamp - replay.Start).TotalSeconds;
            string by = kill.CreditedKiller is not null ? $" by {kill.CreditedKiller.Name}" : "";
            bool friendly = _tracks.FirstOrDefault(x => x.Alias.Equals(kill.Victim))?.Friendly ?? false;
            _knockouts.Add((time, $"{kill.Victim?.Name} knocked out{by}", friendly));
        }
        _knockouts = [.. _knockouts.OrderBy(x => x.Time)];

        foreach(var marker in (replay.Markers ?? []).OrderBy(x => x.Start)) {
            //drawn from their casts instead
            if(ArenaEventData.IsSandpitCreature(marker.Kind)) continue;
            if(marker.Kind == ReplayMarkerKind.Cast) {
                //also skips bomb casts, the fuse already shows the timer
                if(!ArenaEventData.Casts.TryGetValue(marker.Id, out var cast)) continue;
                //the antlion only comes out once Landslip has landed
                if(ArenaEventData.IsSandpitCreature(cast.Caster) && marker.Id != ArenaEventData.Landslip) {
                    float from = marker.Id == ArenaEventData.Devour ? marker.End - ArenaEventData.DevourAfterLandslipSeconds : marker.Start;
                    _creatures.Add((cast.Caster, new(marker.X, marker.Z), from, marker.End));
                }
            }
            _markers.Add(marker);
        }
        _circles.AddRange(_markers.Where(x => x.Kind == ReplayMarkerKind.LimitCircle && PersistentAreaEffectData.Circles.ContainsKey(x.Id)).OrderByDescending(x => PersistentAreaEffectData.Circles[x.Id].Radius));
        foreach(var cast in timeline.LimitBreakCasts ?? []) {
            if(!LimitBreakEffectData.Effects.TryGetValue(cast.ActionId, out var effects) || _tracks.FirstOrDefault(x => x.Alias.Equals(cast.Actor)) is not { } caster) continue;
            ActionEvent? Next(uint? id, IEnumerable<ActionEvent>? from) => from?.FirstOrDefault(x => x.ActionId == id && cast.Actor.Equals(x.Actor)
                && x.Timestamp >= cast.Timestamp && x.Timestamp - cast.Timestamp <= TimeSpan.FromSeconds(5));
            foreach(var effect in effects) {
                float from = (float)(cast.Timestamp - replay.Start).TotalSeconds + effect.After;
                float until = from + effect.Seconds;
                if(Next((uint?)effect.Until, timeline.LimitBreakCasts) is { } ending) until = MathF.Min(until, (float)(ending.Timestamp - replay.Start).TotalSeconds);
                Vector2? position = null;
                PlayerAlias? target = null;
                if(effect.On == LimitBreakEffectData.Place.Target) {
                    target = cast.PlayerTargets.FirstOrDefault();
                } else if(effect.On == LimitBreakEffectData.Place.Pet) {
                    if(cast.X is { } x && cast.Z is { } z) position = new(x, z);
                    //not in older matches, the first player it hit is the closest there is
                    else target = Next(LimitBreakEffectData.PetActions[cast.ActionId], timeline.LimitBreakEffects)?.PlayerTargets.FirstOrDefault();
                }
                _limitEffects.Add(new(effect, caster, _tracks.FirstOrDefault(x => x.Alias.Equals(target)) ?? caster, position, from, until));
            }
        }
        foreach(var arenaEvent in timeline.ArenaEvents ?? []) {
            if(arenaEvent.Kind == ArenaEventKind.HeatWave) _heatWaves.Add((float)(arenaEvent.Timestamp - replay.Start).TotalSeconds);
            bool mini = arenaEvent.Kind == ArenaEventKind.Onmyojutsu;
            if(mini || arenaEvent.Kind == ArenaEventKind.Turbulence) {
                float from = (float)(arenaEvent.Timestamp - replay.Start).TotalSeconds + (mini ? 0f : ArenaEventData.BlackfeatherDelay);
                foreach(var track in _tracks.Where(x => arenaEvent.Players.Contains(x.Alias.FullName))) {
                    //also ends on death
                    int knockout = track.Samples.FindIndex(x => x.Time > from && x.Hp == 0);
                    float to = from + (mini ? ArenaEventData.MiniSeconds : ArenaEventData.BlackfeatherSeconds);
                    (mini ? track.Minis : track.Boosts).Add((from, knockout < 0 ? to : Math.Min(to, track.Samples[knockout].Time)));
                }
            }
        }
        if(_heatWaves.Count == 0) {
            //starts with the first healing circles
            foreach(var circle in _markers.Where(x => x.Kind == ReplayMarkerKind.GeyserCircle)) {
                if(_heatWaves.Count == 0 || circle.Start > _heatWaves[^1] + ArenaEventData.HeatWaveLength + 5f) _heatWaves.Add(circle.Start);
            }
        }
        foreach(var feather in _markers.Where(x => x.Kind == ReplayMarkerKind.Feather)) {
            if(_winds.Count == 0 || feather.Start > _winds[^1] + 30f) _winds.Add(feather.Start);
            FindCatch(feather);
        }
        uint StatusIcon(uint id) {
            if(_plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Status>().GetRowOrDefault(id) is not { } status) return 0;
            _iconTips[status.Icon] = (status.Name.ExtractText(), ReplayStatusData.Tips.GetValueOrDefault(id) ?? status.Description.ExtractText());
            return status.Icon;
        }
        _windIcon = StatusIcon(ArenaEventData.BlackfeatherBoost);
        _miniIcon = StatusIcon(ArenaEventData.Mini);
        _heatWaveIcon = StatusIcon(ArenaEventData.HeatWave);
        _guardIcon = StatusIcon(MitigationData.Guard);
        _guardHalvedIcon = StatusIcon(MitigationData.GuardHalved);
        foreach(var (id, _) in ReplayStatusData.Statuses) _statusIcons[id] = StatusIcon(id);
        _statusIcons[ReplayStatusData.SwiftSprint] = StatusIcon(ReplayStatusData.SwiftSprint);
        uint hardcore = _statusIcons[ReplayStatusData.Hardcore] = StatusIcon(ReplayStatusData.Hardcore);
        for(uint i = 1; i < ReplayStatusData.HardcoreStacks; i++) _iconTips[hardcore + i] = _iconTips.GetValueOrDefault(hardcore);
        foreach(uint id in ReplayStatusData.Amplification) {
            uint icon = _statusIcons[id] = StatusIcon(id);
            for(uint i = 1; i < ReplayStatusData.MaxStacks.GetValueOrDefault(id, 1); i++) _iconTips[icon + i] = _iconTips.GetValueOrDefault(icon);
        }
        //older matches only have Miracle of Nature
        _hasAmplification = (replay.Statuses ?? []).Exists(x => x.Id != ReplayStatusData.MiracleOfNature && ReplayStatusData.Amplification.Contains(x.Id));
        _hasStatuses = replay.Guards != null || replay.Statuses != null;
        _hasSigns = _tracks.Any(x => x.Signs.Count > 0);
        for(uint i = 0; i < _signIcons.Length; i++) _signIcons[i] = (uint)(_plugin.DataManager.GetExcelSheet<Marker>().GetRowOrDefault(i + 1)?.Icon ?? 0);
        var actions = _plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>();
        foreach(var track in _tracks) {
            foreach(var use in ReplayCodec.ReadUses(replay.Uses?.GetValueOrDefault(track.Alias))) {
                if(!_actionIcons.TryGetValue(use.ActionId, out uint icon)) {
                    icon = actions.GetRowOrDefault(use.ActionId)?.Icon ?? 0;
                    _actionIcons[use.ActionId] = icon;
                }
                if(icon != 0 && icon != NoIcon) track.Uses.Add(use);
            }
        }
        _hasUses = _tracks.Any(x => x.Uses.Count > 0);
        _hasKits = replay.Pickups != null;
        _kitIcon = _plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().GetRowOrDefault((uint)Types.Action.KeyAction.Elixir)?.Icon ?? 0;
        _guardActionIcon = _plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().GetRowOrDefault((uint)Types.Action.KeyAction.Guard)?.Icon ?? 0;
        _guardianActionIcon = _plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().GetRowOrDefault((uint)Types.Action.KeyAction.Guardian)?.Icon ?? 0;
        _iconTips[_kitIcon] = ("Standard-issue Elixir", "Restores your HP and MP to maximum. Casting will be interrupted when damage is taken.");
        var pickups = (replay.Pickups ?? []).OrderBy(x => x.Time).ToList();
        var arena = MatchHelper.GetArena(match.TerritoryId);
        if(arena != null) {
            _arenaImage = Path.Combine(_plugin.PluginInterface.AssemblyLocation.Directory!.FullName, "arenas", $"{arena}.jpg");
            _arenaMiddle = arena is CrystallineConflictMap.BaysideBattleground or CrystallineConflictMap.ArcheiaHarmonias ? new(100) : Vector2.Zero;
        }
        //custom matches can disable kits
        bool kitsOff = match.MatchType == CrystallineConflictMatchType.Custom && pickups.Count == 0;
        if(_hasKits && !kitsOff && arena != null && MedicineKitData.Spots.TryGetValue(arena.Value, out var spots)) {
            _kits.AddRange(spots.Select(x => new Kit { Position = x }));
            var assigned = MedicineKitData.Assign(spots, [.. pickups.Select(x => (x.Time, new Vector2(x.X, x.Z)))]);
            for(int i = 0; i < pickups.Count; i++) {
                if(assigned[i] >= 0) {
                    AddPickup(_kits[assigned[i]], pickups[i]);
                } else {
                    _plugin.Log.Debug($"medicine kit pickup away from every known kit: {arena} {pickups[i].X:0.0}, {pickups[i].Z:0.0}");
                }
            }
        } else {
            GroupPickups(pickups);
        }

        Vector2 min = new(float.MaxValue), max = new(float.MinValue);
        foreach(var sample in _tracks.SelectMany(x => x.Samples)) {
            min = Vector2.Min(min, new(sample.X, sample.Z));
            max = Vector2.Max(max, new(sample.X, sample.Z));
        }
        if(min.X > max.X) {
            min = new(-100);
            max = new(100);
        }
        _arenaMin = min;
        _arenaMax = max;

        var map = _plugin.DataManager.GetExcelSheet<TerritoryType>().GetRowOrDefault(match.TerritoryId)?.Map.ValueNullable;
        if(map != null) {
            string id = map.Value.Id.ToString();
            if(id.Contains('/')) {
                _mapPath = $"ui/map/{id}/{id.Replace("/", "")}_m.tex";
                _mapScale = map.Value.SizeFactor / 100f;
                _mapOffset = new(map.Value.OffsetX, map.Value.OffsetY);
            }
        }
    }

    //older recordings only have Guards in the timeline
    private IEnumerable<float>? GuardStarts(string alias) {
        if(_timeline.Replay?.Guards is { } guards) return guards.Where(x => x.Player == alias).Select(x => x.Start);
        return KeyActionStarts(alias, KeyActionData.GuardActions);
    }

    private IEnumerable<float>? KeyActionStarts(string alias, IReadOnlyCollection<uint> actions) =>
        _timeline.KeyActions?.Where(x => x.Actor == alias && actions.Contains(x.ActionId)).Select(x => (float)(x.Timestamp - _start).TotalSeconds);

    //of the players who got the boost, the one closest to the feather. older recordings don't have feather positions
    private void FindCatch(ReplayMarker feather) {
        if(feather.Path == null || feather.End - feather.Start > ArenaEventData.FeatherCaughtSeconds) return;
        float launch = feather.Start + ArenaEventData.FeatherSeconds;
        var position = MarkerPositionAt(feather, launch);
        var players = _timeline.ArenaEvents?.Where(x => x.Kind == ArenaEventKind.Turbulence)
            .FirstOrDefault(x => Math.Abs((x.Timestamp - _start).TotalSeconds - launch) < 5)?.Players ?? [];
        float Far(Track track) {
            int i = ReplayCodec.IndexAt(track.Samples, launch, x => x.Time);
            if(i < 0 || track.Samples[i].Hp == 0) return float.MaxValue;
            var (x, z, _) = ReplayRecorder.Interpolate(track.Samples, i, launch);
            return Vector2.Distance(position, new(x, z));
        }
        if(_tracks.Where(x => players.Contains(x.Alias.FullName)).MinBy(Far) is { } nearest && Far(nearest) <= 5f) _catches[feather] = nearest;
    }

    private void AddPickup(Kit kit, ReplayPickup pickup) {
        var track = _tracks.FirstOrDefault(x => x.Alias.Equals(pickup.Player));
        kit.Pickups.Add((pickup.Time, track?.Alias.Name ?? ((PlayerAlias)pickup.Player).Name, track?.Friendly ?? false));
    }

    //for arenas missing from MedicineKitData. places a kit at each new pickup position, skipping kits on cooldown
    private void GroupPickups(List<ReplayPickup> pickups) {
        foreach(var pickup in pickups) {
            Vector2 position = new(pickup.X, pickup.Z);
            var kit = _kits.Where(x => Vector2.Distance(x.Position, position) <= KitRadius && pickup.Time - x.Pickups[^1].Time >= MedicineKitData.RespawnSeconds - 1f)
                .OrderBy(x => Vector2.Distance(x.Position, position)).FirstOrDefault();
            if(kit == null) {
                kit = new() { Position = position };
                _kits.Add(kit);
            }
            AddPickup(kit, pickup);
        }
    }

    private string Clock(float time) {
        float seconds = time - _matchStart;
        string sign = seconds < 0 ? "-" : "";
        int whole = (int)MathF.Abs(seconds);
        return $"{sign}{whole / 60}:{whole % 60:00}";
    }

    //last value at or before the current time
    private float ProgressAt<T>(List<T>? events, float divisor) where T : Types.Event.CrystallineConflict.ProgressEvent {
        if(events == null || events.Count == 0) return 0;
        var now = _start.AddSeconds(_time);
        int low = 0, high = events.Count - 1, found = -1;
        while(low <= high) {
            int mid = (low + high) / 2;
            if(events[mid].Timestamp <= now) {
                found = mid;
                low = mid + 1;
            } else {
                high = mid - 1;
            }
        }
        return found < 0 ? 0 : events[found].Points / divisor;
    }

    private (Vector2 Position, float Rotation, ReplayCodec.PlayerSample Sample)? StateOf(Track track) => StateAt(track, _time);

    private static (Vector2 Position, float Rotation, ReplayCodec.PlayerSample Sample)? StateAt(Track track, float time) {
        int index = ReplayCodec.IndexAt(track.Samples, time, x => x.Time);
        if(index < 0) return null;
        var (x, z, rotation) = ReplayRecorder.Interpolate(track.Samples, index, time);
        return (new(x, z), rotation, track.Samples[index]);
    }

    private bool HasLeft(Track track) => _time > track.LeftAt;

    //0-1, null if not recorded
    private float? LimitGaugeOf(Track track) {
        int index = ReplayCodec.IndexAt(track.LimitGauge, _time, x => x.Time);
        return index < 0 ? null : track.LimitGauge[index].Percent / 100f;
    }

    //orange, yellow, orange, from the full gauge in ui/uld/LimitBreak.uld
    private static readonly uint[] FullGauge = [0xFF0D7FFF, 0xFF12D1FF, 0xFF18FFFF, 0xFF12D1FF, 0xFF0D7FFF];

    //2px high, or 3px with a glow once it's full
    private static void DrawLimitGauge(ImDrawListPtr drawList, Vector2 min, float width, float gauge) {
        if(gauge < 1f) {
            drawList.AddRectFilled(min, min + new Vector2(width * gauge, 2f), 0xFF1E8CDC);
            return;
        }
        min.Y -= 0.5f;
        Vector2 max = min + new Vector2(width, 3f);
        for(float spread = 4f; spread >= 1f; spread--) {
            drawList.AddRectFilled(min - new Vector2(spread), max + new Vector2(spread), 0x301EA5FF, spread);
        }
        float part = width / (FullGauge.Length - 1);
        for(int i = 0; i < FullGauge.Length - 1; i++) {
            uint from = FullGauge[i], to = FullGauge[i + 1];
            drawList.AddRectFilledMultiColor(new(min.X + i * part, min.Y), new(min.X + (i + 1) * part, max.Y), from, to, to, from);
        }
    }

    public void Seek(DateTime at) {
        _time = Math.Clamp((float)(at - _start).TotalSeconds, _begin, _end);
        _eventList.Follow();
    }

    public void Draw(List<MatchEvent> events, System.Action drawFilters) {
        if(_tracks.Count == 0) {
            ImGui.TextUnformatted("No replay was recorded for this match.");
            return;
        }
        if(_playing) {
            _time += ImGui.GetIO().DeltaTime * Speeds[_speed];
            if(_time >= _end) {
                _time = _end;
                _playing = false;
            }
        }

        DrawControls();
        DrawTimeline();

        float rosterWidth = 210f * ImGuiHelpers.GlobalScale;
        var available = ImGui.GetContentRegionAvail();
        if(available.X - rosterWidth < 120 || available.Y < 120) return;
        Vector2 canvasSize = new(available.X - rosterWidth - ImGui.GetStyle().ItemSpacing.X, available.Y);
        DrawCanvas(canvasSize);
        ImGui.SameLine();
        using var side = ImRaii.Group();
        float spacing = ImGui.GetStyle().ItemSpacing.Y;
        float rosterHeight = _tracks.Count * (RosterRowHeight * ImGuiHelpers.GlobalScale + spacing);
        float eventsHeight = available.Y - rosterHeight;
        float filtersHeight = ImGui.GetFrameHeightWithSpacing();
        bool showEvents = eventsHeight - filtersHeight >= 60f * ImGuiHelpers.GlobalScale;
        DrawRoster(new(rosterWidth, showEvents ? rosterHeight - spacing : available.Y));
        //a millisecond more, since _time can be rounded to just before the event that was clicked
        if(!showEvents) return;
        drawFilters();
        if(_eventList.Draw(new(rosterWidth, eventsHeight - filtersHeight), events, _start.AddSeconds(_time + 0.001f), x => Clock((float)(x - _start).TotalSeconds)) is { } picked) {
            Seek(picked);
        }
    }

    private void DrawControls() {
        if(ImGui.Button(_playing ? "Pause" : "Play", new Vector2(60f * ImGuiHelpers.GlobalScale, 0))) {
            if(!_playing && _time >= _end) _time = _begin;
            _playing = !_playing;
            if(_playing) _eventList.Follow();
        }
        ImGui.SameLine();
        ImGui.SetNextItemWidth(70f * ImGuiHelpers.GlobalScale);
        ImGui.Combo("##replaySpeed", ref _speed, SpeedLabels, SpeedLabels.Length);
        ImGui.SameLine();
        ImGui.TextUnformatted($"{Clock(_time)} / {Clock(_end)}");
        ImGui.SameLine();
        ImGui.Checkbox("Names", ref _showNames);
        ImGui.SameLine();
        if(_hasStatuses) {
            ImGui.Checkbox("Buffs and CC", ref _showStatuses);
            ImGuiHelper.WrappedTooltip("Guard, Chiten, Snake Scales, Mesotes and Lype from the sage's limit break, the Warden's Paean and Warden's Grace, Resilience from Purify, the paladin's and dark knight's invulnerability, Death Link from the ninja's limit break, and crowd control, with the seconds left.");
            ImGui.SameLine();
        }
        if(_hasSigns) {
            ImGui.Checkbox("Marks", ref _showSigns);
            ImGuiHelper.WrappedTooltip("Target marks, like Attack 1. Only your team's, since the game doesn't show you the enemy's.");
            ImGui.SameLine();
        }
        if(_hasAmplification) {
            ImGui.Checkbox("Amps and vulns", ref _showAmplification);
            ImGuiHelper.WrappedTooltip("Everything that makes a player deal or take more damage, such as Embolden, Celestial River, Chain Stratagem and Kuzushi, with the seconds left.");
            ImGui.SameLine();
        }
        if(_hasUses) {
            ImGui.Checkbox("Last action", ref _showUses);
            ImGuiHelper.WrappedTooltip("The last action each player used, right of their HP bar.");
            ImGui.SameLine();
        }
        if(_limitEffects.Count > 0 || _circles.Any(x => PersistentAreaEffectData.IsLimitBreak(x.Id))) {
            ImGui.Checkbox("LBs", ref _showLimitBreaks);
            ImGuiHelper.WrappedTooltip("The circles of Mesotes and Advent of Chocobastion, with the seconds left. Also the animations of the other limit breaks.");
            ImGui.SameLine();
        }
        if(_circles.Any(x => !PersistentAreaEffectData.IsLimitBreak(x.Id))) {
            ImGui.Checkbox("Abilities", ref _showAbilities);
            ImGuiHelper.WrappedTooltip("The circles of Seraph, Bishop Autoturret, Doton and Salted Earth, with the seconds left.");
            ImGui.SameLine();
        }
        if(_markers.Any(x => x.Kind != ReplayMarkerKind.LimitCircle) || _heatWaves.Count > 0) {
            ImGui.Checkbox("Events", ref _showArena);
            ImGuiHelper.WrappedTooltip("The arena's events: bombs and the orbs they leave, feathers, tornadoes and green orbs, the clockwork yojimbo and onmyoji and Kageyama's gold, geysers and sandpit creatures. A number is the seconds until it goes off.");
            ImGui.SameLine();
        }
        if(_hasKits) {
            ImGui.Checkbox("Kits", ref _showKits);
            ImGuiHelper.WrappedTooltip($"Medicine kits. One shows while it is on the ground, and counts down {MedicineKitData.RespawnSeconds:0}s after someone takes it.");
            ImGui.SameLine();
        }
        ImGui.Checkbox("Follow", ref _follow);
        ImGuiHelper.WrappedTooltip("Keep the selected player in the middle. Click a player on the map or in the list to select them.");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(100f * ImGuiHelpers.GlobalScale);
        int view = _plugin.Configuration.SimpleReplayMapCC ? 1 : 0;
        if(ImGui.Combo("##replayView", ref view, ViewLabels, ViewLabels.Length)) {
            _plugin.Configuration.SimpleReplayMapCC = view == 1;
            _plugin.Configuration.Save();
        }
        ImGuiHelper.WrappedTooltip("2D shows the arena from above. Simple 2D shows the game's map.");
        ImGui.SameLine();
        if(ImGui.Button("Reset view")) {
            _picked = null;
            _zoom = 1f;
            _follow = false;
        }
        ImGuiHelper.WrappedTooltip("Scroll to zoom, drag to move.");
        var lastKnockout = _knockouts.LastOrDefault(x => x.Time <= _time && _time - x.Time < 6f);
        if(lastKnockout.Text != null) {
            ImGui.SameLine();
            ImGui.TextColored(lastKnockout.Friendly ? _plugin.Configuration.Colors.CCPlayerTeam : _plugin.Configuration.Colors.CCEnemyTeam, $"{Clock(lastKnockout.Time)} {lastKnockout.Text}");
        }
    }

    //seek bar with knockout ticks
    private void DrawTimeline() {
        float height = 18f * ImGuiHelpers.GlobalScale;
        var origin = ImGui.GetCursorScreenPos();
        Vector2 size = new(ImGui.GetContentRegionAvail().X, height);
        ImGui.InvisibleButton("##replayTimeline", size);
        float span = MathF.Max(0.1f, _end - _begin);
        if(ImGui.IsItemActive()) {
            _time = Math.Clamp(_begin + (ImGui.GetIO().MousePos.X - origin.X) / size.X * span, _begin, _end);
            _eventList.Follow();
        }
        float X(float time) => origin.X + Math.Clamp((time - _begin) / span, 0, 1) * size.X;
        var drawList = ImGui.GetWindowDrawList();
        drawList.AddRectFilled(origin, origin + size, 0xFF3A3A3A);
        //grey out before the gates open and after the match ends
        drawList.AddRectFilled(origin, new(X(_matchStart), origin.Y + height), 0x90000000);
        if(_match.MatchEndTime is { } end) {
            drawList.AddRectFilled(new(X((float)(end - _start).TotalSeconds), origin.Y), origin + size, 0x90000000);
        }
        drawList.AddRectFilled(origin, new(X(_time), origin.Y + height), 0x30FFFFFF);
        foreach(var knockout in _knockouts) {
            var color = ImGui.GetColorU32(knockout.Friendly ? _plugin.Configuration.Colors.CCPlayerTeam : _plugin.Configuration.Colors.CCEnemyTeam);
            float x = X(knockout.Time);
            drawList.AddRectFilled(new(x - 1f, origin.Y + 3f), new(x + 1f, origin.Y + height - 3f), color);
        }
        drawList.AddRectFilled(new(X(_time) - 1f, origin.Y - 1f), new(X(_time) + 1f, origin.Y + height + 1f), 0xFFFFFFFF);
        if(ImGui.IsItemHovered()) {
            float hovered = _begin + (ImGui.GetIO().MousePos.X - origin.X) / size.X * span;
            var near = _knockouts.Where(x => MathF.Abs(X(x.Time) - ImGui.GetIO().MousePos.X) < 4f).Select(x => $"{Clock(x.Time)} {x.Text}").ToList();
            ImGui.SetTooltip(near.Count > 0 ? string.Join("\n", near) : Clock(hovered));
        }
    }

    private void DrawCanvas(Vector2 size) {
        var origin = ImGui.GetCursorScreenPos();
        ImGui.InvisibleButton("##replayCanvas", size);
        bool hovered = ImGui.IsItemHovered();
        bool active = ImGui.IsItemActive();
        var io = ImGui.GetIO();

        //fit the players between the edges and below the gauge, then apply the zoom
        float scale = ImGuiHelpers.GlobalScale;
        float edge = 24f * scale, above = 84f * scale, below = 34f * scale;
        var world = Vector2.Max(_arenaMax - _arenaMin, Vector2.One);
        float fit = MathF.Min(MathF.Max(50f, size.X - 2f * edge) / world.X, MathF.Max(50f, size.Y - above - below) / world.Y);
        float zoom = fit * _zoom;
        _centre = _picked ?? (_arenaMin + _arenaMax) / 2f - new Vector2(0, (above - below) / 2f / fit);

        if(_follow && _selected != null && StateOf(_selected) is { } followed) {
            _picked = _centre = Vector2.Lerp(_centre, followed.Position, 0.2f);
        }
        if(hovered && io.MouseWheel != 0) {
            //zoom towards the cursor
            Vector2 cursorWorld = _centre + (io.MousePos - origin - size / 2f) / zoom;
            _zoom = Math.Clamp(_zoom * MathF.Pow(1.2f, io.MouseWheel), 0.5f, 12f);
            zoom = fit * _zoom;
            _picked = _centre = cursorWorld - (io.MousePos - origin - size / 2f) / zoom;
        }
        if(ImGui.IsItemActivated()) _dragged = false;
        if(active && io.MouseDelta != Vector2.Zero) {
            if(io.MouseDragMaxDistanceSqr[0] > 9f) _dragged = true;
            if(_dragged) {
                _picked = _centre -= io.MouseDelta / zoom;
                _follow = false;
            }
        }

        Vector2 ToScreen(Vector2 position) => origin + size / 2f + (position - _centre) * zoom;
        var drawList = ImGui.GetWindowDrawList();
        drawList.PushClipRect(origin, origin + size, true);
        drawList.AddRectFilled(origin, origin + size, 0xFF14110F);

        var image = _arenaImage == null || _plugin.Configuration.SimpleReplayMapCC ? null : _plugin.TextureProvider.GetFromFile(_arenaImage).GetWrapOrDefault();
        if(image != null) {
            var half = new Vector2(ArenaImageYalms / 2f);
            drawList.AddImage(image.Handle, ToScreen(_arenaMiddle - half), ToScreen(_arenaMiddle + half));
        } else if(_mapPath != null) {
            //visible part of the map texture
            Vector2 worldMin = _centre - size / 2f / zoom;
            Vector2 worldMax = _centre + size / 2f / zoom;
            Vector2 uvMin = ((worldMin + _mapOffset) * _mapScale + new Vector2(MapTextureSize / 2f)) / MapTextureSize;
            Vector2 uvMax = ((worldMax + _mapOffset) * _mapScale + new Vector2(MapTextureSize / 2f)) / MapTextureSize;
            drawList.AddImage(_plugin.WindowManager.GetTextureHandle(_mapPath), origin, origin + size, uvMin, uvMax, 0xFF9A9A9A);
        }

        //crystal
        int crystalIndex = ReplayCodec.IndexAt(_crystal, _time, x => x.Time);
        if(_crystal.Count > 0) {
            var a = _crystal[Math.Max(crystalIndex, 0)];
            Vector2 position = new(a.X, a.Z);
            if(crystalIndex >= 0 && crystalIndex + 1 < _crystal.Count) {
                var b = _crystal[crystalIndex + 1];
                float k = Math.Clamp((_time - a.Time) / Math.Max(0.01f, b.Time - a.Time), 0, 1);
                position = Vector2.Lerp(position, new(b.X, b.Z), b.Time - a.Time > 2f ? 0 : k);
            }
            var point = ToScreen(position);
            float r = MathF.Max(8f, zoom * 1.8f);
            drawList.AddCircle(point, zoom * 5f, 0x80FFE97F, 48, 1.5f);
            if(!DrawModel(drawList, "crystal", point, CrystalHeading(crystalIndex, position), zoom)) {
                drawList.AddQuadFilled(point + new Vector2(0, -r), point + new Vector2(r * 0.7f, 0), point + new Vector2(0, r), point + new Vector2(-r * 0.7f, 0), 0xFFFFE97F);
                drawList.AddQuad(point + new Vector2(0, -r), point + new Vector2(r * 0.7f, 0), point + new Vector2(0, r), point + new Vector2(-r * 0.7f, 0), 0xFFFFFFFF, 1.5f);
            }
        }

        List<System.Action> onTop = [];
        DrawArena(drawList, ToScreen, zoom, hovered, onTop);
        if(_showKits) DrawKits(drawList, ToScreen, zoom, hovered);
        foreach(var draw in onTop) draw();

        float radius = Math.Clamp(zoom * 1.3f, 10f, 18f) * ImGuiHelpers.GlobalScale;
        float iconHeight = Math.Clamp(radius * 1.152f, 14.4f * ImGuiHelpers.GlobalScale, 20.4f * ImGuiHelpers.GlobalScale);
        Track? clicked = null;
        float clickedDistance = radius + 6f;
        //draw the selected player on top, and those who left below the rest
        foreach(var track in _tracks.OrderBy(x => x == _selected).ThenByDescending(HasLeft)) {
            if(StateOf(track) is not { } state) continue;
            var point = ToScreen(state.Position);
            var sample = state.Sample;
            bool gone = HasLeft(track);
            bool dead = gone || sample.Hp == 0;
            float distance = Vector2.Distance(point, io.MousePos);
            if(distance < clickedDistance) {
                clicked = track;
                clickedDistance = distance;
            }
            var teamColor = track.Friendly ? _plugin.Configuration.Colors.CCPlayerTeam : _plugin.Configuration.Colors.CCEnemyTeam;
            if(dead) teamColor = new(0.3f, 0.3f, 0.3f, 0.7f);
            uint color = ImGui.GetColorU32(teamColor);
            uint highlight = ImGui.GetColorU32(_plugin.Configuration.Colors.CCLocalPlayer);

            if(!dead) {
                //0 is south, pi/2 is east
                Vector2 facing = new(MathF.Sin(state.Rotation), MathF.Cos(state.Rotation));
                Vector2 side = new(facing.Y, -facing.X);
                drawList.AddTriangleFilled(point + facing * (radius + 7f), point + facing * radius * 0.6f + side * radius * 0.6f, point + facing * radius * 0.6f - side * radius * 0.6f, color);
            }
            drawList.AddCircleFilled(point, radius, color, 24);
            if(track.Job != null && TextureHelper.JobIcons.TryGetValue((Job)track.Job, out uint icon)) {
                Vector2 half = new(radius * 0.95f);
                drawList.AddImage(_plugin.WindowManager.GetTextureHandle(icon), point - half, point + half, Vector2.Zero, Vector2.One, dead ? 0x80FFFFFF : 0xFFFFFFFF);
            }
            bool marked = track.Local || track == _selected;
            drawList.AddCircle(point, radius, marked ? highlight : 0xFF000000, 24, marked ? 2.5f : 1.5f);
            if(track == _selected) drawList.AddCircle(point, radius + 4f, highlight, 24, 1.5f);

            if(gone) {
                float fontSize = NameFontSize * ImGuiHelpers.GlobalScale;
                var textSize = ImGui.CalcTextSize("Left") * (fontSize / ImGui.GetFontSize());
                Vector2 textPosition = point - textSize / 2f;
                foreach(var offset in TextOutline) drawList.AddText(ImGui.GetFont(), fontSize, textPosition + offset, 0xFF000000, "Left");
                drawList.AddText(ImGui.GetFont(), fontSize, textPosition, 0xFFFFFFFF, "Left");
            } else if(!dead && track.MaxHp > 0) {
                //HP and shield, MP, limit gauge
                var gauge = LimitGaugeOf(track);
                float gaugeHeight = gauge != null ? 3f : 0;
                float width = radius * 2.6f;
                Vector2 barMin = point + new Vector2(-width / 2f, -radius - 9f - gaugeHeight);
                drawList.AddRectFilled(barMin - new Vector2(1), barMin + new Vector2(width + 1, 8f + gaugeHeight), 0xD0000000);
                if(gauge is { } filled) {
                    DrawLimitGauge(drawList, barMin + new Vector2(0, 8f), width, filled);
                }
                float hp = Math.Clamp(sample.Hp / (float)track.MaxHp, 0, 1);
                drawList.AddRectFilled(barMin, barMin + new Vector2(width * hp, 4.5f), color);
                if(sample.Shield > 0) {
                    drawList.AddRectFilled(barMin, barMin + new Vector2(width * Math.Clamp(sample.Shield / 100f, 0, 1), 2f), 0xFF7FE9FF);
                }
                drawList.AddRectFilled(barMin + new Vector2(0, 5f), barMin + new Vector2(width * Math.Clamp(sample.Mp / 10000f, 0, 1), 7f), MpColor(sample.Mp));
                //above the bar, from its left edge
                float signs = _showSigns ? DrawSigns(drawList, track, barMin - new Vector2(1f, 2f), iconHeight) : 0;
                DrawIconRow(drawList, barMin + new Vector2(signs - 1f, -2f), iconHeight, MathF.Max(8f, 0.65f * iconHeight / ImGuiHelpers.GlobalScale), IconsOver(track, ReplayStatusData.Amplification));
                //right of the bar, below the row above it
                int use = _showUses ? ReplayCodec.IndexAt(track.Uses, _time, x => x.Time) : -1;
                if(use >= 0) {
                    Vector2 useMin = barMin + new Vector2(width + 3f, -1f);
                    drawList.AddImage(_plugin.WindowManager.GetTextureHandle(_actionIcons[track.Uses[use].ActionId]), useMin, useMin + new Vector2(iconHeight * UseScale));
                }
            } else if(dead && LimitGaugeOf(track) is { } kept) {
                //limit gauge is kept on death
                float width = radius * 2.6f;
                Vector2 barMin = point + new Vector2(-width / 2f, -radius - 6f);
                drawList.AddRectFilled(barMin - new Vector2(1), barMin + new Vector2(width + 1, 3f), 0xD0000000);
                DrawLimitGauge(drawList, barMin, width, kept);
            }
            if(_showNames || marked) {
                string name = dead && !gone ? $"{track.Alias.ShortName} (KO)" : track.Alias.ShortName;
                float fontSize = NameFontSize * ImGuiHelpers.GlobalScale;
                var textSize = ImGui.CalcTextSize(name) * (fontSize / ImGui.GetFontSize());
                Vector2 textPosition = point + new Vector2(-textSize.X / 2f, radius + 2f);
                drawList.AddText(ImGui.GetFont(), fontSize, textPosition + new Vector2(1), 0xFF000000, name);
                drawList.AddText(ImGui.GetFont(), fontSize, textPosition, marked ? highlight : 0xFFFFFFFF, name);
            }
        }
        if(hovered && ImGui.IsMouseReleased(ImGuiMouseButton.Left) && !_dragged) {
            _selected = clicked;
        }

        DrawGauge(drawList, origin, size);
        if(_showArena) DrawArenaTimer(drawList, origin, size, hovered);
        drawList.PopClipRect();
    }

    //false in Simple 2D or if the picture isn't loaded. heading 0 is south, pi/2 is east
    private bool DrawModel(ImDrawListPtr drawList, string name, Vector2 point, float heading, float zoom, float opacity = 1f) {
        if(_plugin.Configuration.SimpleReplayMapCC) return false;
        var path = Path.Combine(_plugin.PluginInterface.AssemblyLocation.Directory!.FullName, "models", $"{name}.png");
        if(_plugin.TextureProvider.GetFromFile(path).GetWrapOrDefault() is not { } image) return false;
        var (width, longest) = Models[name];
        var (least, pixels) = name switch {
            "crystal" => (CrystalScale, CrystalPixels),
            "bomborb" or "swiftorb" or "gold" => (1f, PickupPixels),
            "feather" => (1f, FeatherPixels),
            //never bigger than their picture
            "seraph" or "bishop" => (1f, 0f),
            _ => (1f, ModelPixels),
        };
        float half = width / 2f * MathF.Max(least * zoom, pixels * ImGuiHelpers.GlobalScale / longest);
        Vector2 down = new Vector2(MathF.Sin(heading), MathF.Cos(heading)) * half;
        Vector2 right = new(down.Y, -down.X);
        drawList.AddImageQuad(image.Handle, point - right - down, point + right - down, point + right + down, point - right + down, Vector2.Zero, Vector2.UnitX, Vector2.One, Vector2.UnitY, White(opacity));
        return true;
    }

    //false like DrawModel
    private bool DrawEffect(ImDrawListPtr drawList, LimitBreakEffectData.Effect effect, float time, Vector2 point, float heading, float zoom) =>
        DrawFrame(drawList, effect, effect.FrameNumber(time), point, heading, zoom, 1f);

    private static uint White(float opacity) => ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, opacity));

    private bool DrawFrame(ImDrawListPtr drawList, LimitBreakEffectData.Effect effect, int frame, Vector2 point, float heading, float zoom, float opacity) {
        if(_plugin.Configuration.SimpleReplayMapCC) return false;
        var path = Path.Combine(_plugin.PluginInterface.AssemblyLocation.Directory!.FullName, "models", $"{effect.Image}.png");
        if(_plugin.TextureProvider.GetFromFile(path).GetWrapOrDefault() is not { } image) return false;
        Vector2 down = new Vector2(MathF.Sin(heading), MathF.Cos(heading)) * effect.Width / 2f * zoom;
        Vector2 right = new(down.Y, -down.X);
        var (min, max) = effect.Frame(frame);
        drawList.AddImageQuad(image.Handle, point - right - down, point + right - down, point + right + down, point - right + down, min, new Vector2(max.X, min.Y), max, new Vector2(min.X, max.Y), White(opacity));
        return true;
    }

    //neither the crystal's nor the robots' heading is recorded, so this is the way they last moved
    private static float? Heading(Vector2 from, Vector2 to) => Vector2.Distance(from, to) > 0.3f ? MathF.Atan2(to.X - from.X, to.Y - from.Y) : null;

    private float CrystalHeading(int index, Vector2 position) {
        for(int i = index; i >= 0; i--) {
            if(Heading(new(_crystal[i].X, _crystal[i].Z), position) is { } heading) return heading;
        }
        return 0;
    }

    private float MarkerHeading(ReplayMarker marker) {
        var position = MarkerPosition(marker);
        for(int i = (marker.Path?.Count ?? 0) - 3; i >= 0; i -= 3) {
            if(marker.Path![i] <= _time && Heading(new(marker.Path[i + 1], marker.Path[i + 2]), position) is { } heading) return heading;
        }
        return 0;
    }

    private Vector2 MarkerPosition(ReplayMarker marker) => MarkerPositionAt(marker, _time);

    //position along the saved path
    private static Vector2 MarkerPositionAt(ReplayMarker marker, float _time) {
        var path = marker.Path;
        if(path == null || path.Count < 3) return new(marker.X, marker.Z);
        int last = path.Count - 3;
        for(int i = 0; i + 3 < path.Count; i += 3) {
            if(_time < path[i + 3]) {
                last = i;
                break;
            }
        }
        Vector2 a = new(path[last + 1], path[last + 2]);
        if(last + 3 >= path.Count) return a;
        Vector2 b = new(path[last + 4], path[last + 5]);
        float span = path[last + 3] - path[last];
        //long gaps are waiting, big jumps are teleports
        if(span > 3f || Vector2.Distance(a, b) > 30f) return _time >= path[last + 3] ? b : a;
        return Vector2.Lerp(a, b, Math.Clamp((_time - path[last]) / MathF.Max(0.01f, span), 0, 1));
    }

    //onTop is for what goes over the kits
    private void DrawArena(ImDrawListPtr drawList, Func<Vector2, Vector2> toScreen, float zoom, bool canvasHovered, List<System.Action> onTop) {
        float scale = ImGuiHelpers.GlobalScale;
        float small = Math.Clamp(zoom * 0.8f, 5f, 9f) * scale;
        float big = Math.Clamp(zoom * 1.2f, 8f, 13f) * scale;
        var mouse = ImGui.GetIO().MousePos;
        void Label(Vector2 point, string text, uint color = 0xFFFFFFFF, float? size = null) {
            float fontSize = size ?? ImGui.GetFontSize();
            var textSize = ImGui.CalcTextSize(text) * (fontSize / ImGui.GetFontSize());
            drawList.AddText(ImGui.GetFont(), fontSize, point - textSize / 2f + new Vector2(1), 0xFF000000, text);
            drawList.AddText(ImGui.GetFont(), fontSize, point - textSize / 2f, color, text);
        }
        void Dot(Vector2 point, float r, uint fill, string? text, string tip) {
            drawList.AddCircleFilled(point, r, fill, 20);
            drawList.AddCircle(point, r, 0xFF000000, 20, 1.5f);
            if(text != null) Label(point, text);
            if(canvasHovered && Vector2.Distance(mouse, point) <= r + 2f) ImGui.SetTooltip(ImGuiHelper.WrappedString(tip, 400f));
        }

        //dot if there's no picture, otherwise only the text
        void Thing(ReplayMarkerKind kind, Vector2 point, float r, uint fill, string? text, string tip, float heading = 0) {
            if(!DrawModel(drawList, kind.ToString().ToLowerInvariant(), point, heading, zoom)) {
                Dot(point, r, fill, text, tip);
                return;
            }
            if(text != null) Label(point, text);
            if(canvasHovered && Vector2.Distance(mouse, point) <= MathF.Max(r, 2f * zoom)) ImGui.SetTooltip(ImGuiHelper.WrappedString(tip, 400f));
        }

        void Creature(ReplayMarkerKind kind, Vector2 point, float heading, string text, string tip) {
            if(!DrawModel(drawList, kind.ToString().ToLowerInvariant(), point, heading, zoom)) {
                Dot(point, big, 0xFF804080, text, tip);
            } else if(canvasHovered && Vector2.Distance(mouse, point) <= MathF.Max(big, 3f * zoom)) {
                ImGui.SetTooltip(ImGuiHelper.WrappedString(tip, 400f));
            }
        }

        //ground circles. largest first so small ones stay visible
        List<System.Action> edges = [];
        foreach(var marker in _circles) {
            if(!(PersistentAreaEffectData.IsLimitBreak(marker.Id) ? _showLimitBreaks : _showAbilities)) continue;
            if(_time < marker.Start || _time >= marker.End) continue;
            var circle = PersistentAreaEffectData.Circles[marker.Id];
            bool friendly = marker.Player != null && (_tracks.FirstOrDefault(x => x.Alias.Equals(marker.Player))?.Friendly ?? false);
            uint team = ImGui.GetColorU32(friendly ? _plugin.Configuration.Colors.CCPlayerTeam : _plugin.Configuration.Colors.CCEnemyTeam) & 0x00FFFFFF;
            var point = toScreen(new(marker.X, marker.Z));
            float r = zoom * circle.Radius;
            string model = PersistentAreaEffectData.Model(marker.Id, friendly);
            bool fills = PersistentAreaEffectData.FillsCircle(model);
            float placed = _time - marker.Start;
            float shown = 1f;
            float heading = 0;
            var starting = PersistentAreaEffectData.Placed(marker.Id, friendly);
            if(starting != null) {
                shown = Math.Clamp((placed - PersistentAreaEffectData.AppearFrom) / (PersistentAreaEffectData.AppearUntil - PersistentAreaEffectData.AppearFrom), 0f, 1f);
                if(marker.Id != PersistentAreaEffectData.SaltedEarth) heading = PersistentAreaEffectData.Spin * placed;
            }
            if(!fills || !DrawModel(drawList, model, point, heading, zoom, shown)) drawList.AddCircleFilled(point, r, team | 0x48000000, 64);
            if(!fills) DrawModel(drawList, model, point, 0, zoom);
            if(marker.Id == PersistentAreaEffectData.SaltedEarth) {
                float step = placed / PersistentAreaEffectData.LightSeconds;
                var light = PersistentAreaEffectData.Light(friendly);
                DrawFrame(drawList, light, (int)step % PersistentAreaEffectData.Lights, point, 0, zoom, shown * (1 - step % 1));
                DrawFrame(drawList, light, ((int)step + 1) % PersistentAreaEffectData.Lights, point, 0, zoom, shown * (step % 1));
            }
            if(starting is { } placing && placed < placing.Seconds) DrawEffect(drawList, placing, placed, point, 0, zoom);
            edges.Add(() => {
                //both teams' Mesotes are blue, so the edge has to tell them apart
                bool thick = model == "mesotes";
                if(thick) drawList.AddCircle(point, r, 0xAA000000, 64, 8f);
                drawList.AddCircle(point, r, team | 0xFF000000, 64, thick ? 5f : 2.5f);
                Label(point - new Vector2(0, r + 9f * scale), $"{circle.Name} {MathF.Ceiling(marker.End - _time):0}s");
            });
            if(canvasHovered && Vector2.Distance(mouse, point) <= r) ImGui.SetTooltip(ImGuiHelper.WrappedString(circle.Tip, 400f));
        }
        foreach(var use in _limitEffects) {
            var effect = use.Effect;
            float time = _time - use.Start;
            if(!_showLimitBreaks || time < 0 || _time >= use.End) continue;
            float landed = use.Start + (effect.On == LimitBreakEffectData.Place.Pet ? 0 : effect.LandsAfter);
            if(StateAt(use.Target, MathF.Min(_time, landed)) is not { } state) continue;
            //knocked out before it landed
            if(effect.On == LimitBreakEffectData.Place.Player && state.Sample.Hp == 0) continue;
            float heading = effect.Turns ? StateAt(use.Caster, landed)?.Rotation ?? 0 : 0;
            var point = toScreen(use.Position ?? state.Position);
            bool drawn = DrawEffect(drawList, effect, time, point, heading, zoom);
            if(time >= effect.RangeSeconds) continue;
            uint team = ImGui.GetColorU32(use.Caster.Friendly ? _plugin.Configuration.Colors.CCPlayerTeam : _plugin.Configuration.Colors.CCEnemyTeam) & 0x00FFFFFF;
            float r = zoom * effect.Radius;
            if(!drawn) drawList.AddCircleFilled(point, r, team | 0x48000000, 64);
            edges.Add(() => {
                drawList.AddCircle(point, r, team | 0xFF000000, 64, 2.5f);
                Label(point - new Vector2(0, r + 9f * scale), effect.Name);
            });
            if(canvasHovered && Vector2.Distance(mouse, point) <= r) ImGui.SetTooltip(ImGuiHelper.WrappedString(effect.Tip, 400f));
        }
        foreach(var draw in edges) draw();

        if(!_showArena) return;

        //geysers in the middle of the sandpits. healing circles are separate markers
        foreach(float start in _heatWaves) {
            if(_time < start || _time >= start + ArenaEventData.HeatWaveLength) continue;
            foreach(var (x, z) in ArenaEventData.Sandpits) {
                var point = toScreen(new(x, z));
                float r = MathF.Max(zoom * ArenaEventData.GeyserRadius, small);
                bool drawn = DrawModel(drawList, "geyser", point, 0, zoom);
                drawList.AddCircleFilled(point, r, drawn ? 0x303C45E0u : 0x803C45E0u, 32);
                drawList.AddCircle(point, r, 0xFF3C45E0, 32, 1.5f);
                if(canvasHovered && Vector2.Distance(mouse, point) <= r + 2f) {
                    ImGui.SetTooltip(ImGuiHelper.WrappedString("Geyser\nThe force of the geyser will deal damage to and knock back any who approach its center.", 400f));
                }
            }
        }

        foreach(var (kind, position, from, to) in _creatures) {
            if(_time < from || _time > to) continue;
            var (text, tip) = kind switch {
                ReplayMarkerKind.Antlion => ("An", "Red Sands Antlion\nDrags all players in range deep into the nest, rendering them immobile before erupting from the sands to deal massive damage."),
                ReplayMarkerKind.Sabotender => ("Sa", "Sabotender\nUnleashes 100,000 Needles upon all players in range. As the needles are split between affected players, the damage dealt to each player will change accordingly."),
                _ => ("Ac", "Acutender\nUnleashes Therapeutic Needles upon all players in range, granting them a barrier effect. As the needles are split between affected players, the strength of the barrier granted to each player will change accordingly."),
            };
            Creature(kind, toScreen(position), 0, text, tip);
        }

        foreach(var marker in _markers) {
            if(marker.Kind == ReplayMarkerKind.Flip && _time < marker.Start && _time >= marker.Start - ArenaEventData.TrickFloorPurpleSeconds) {
                //about to flip
                Vector2 middle = toScreen(new(marker.X, marker.Z)), corner = new(zoom * ArenaEventData.TrickFloorHalfSize);
                drawList.AddRectFilled(middle - corner, middle + corner, 0xB0E030A0);
            }
            if(_time < marker.Start || marker.Kind == ReplayMarkerKind.LimitCircle) continue;
            if(marker.Kind == ReplayMarkerKind.Cast) {
                //area of effect, with a ring that fills up during the cast
                if(_time > marker.End) continue;
                var (caster, name, radius) = ArenaEventData.Casts[marker.Id];
                var at = toScreen(new(marker.X, marker.Z));
                if(radius > 0) {
                    uint reach = caster == ReplayMarkerKind.Acutender ? 0x0050D050u : 0x003C45E0u;
                    drawList.AddCircleFilled(at, zoom * radius, reach | 0x28000000, 64);
                    drawList.AddCircle(at, zoom * radius, reach | 0xC0000000, 64, 1.5f);
                }
                float done = Math.Clamp((_time - marker.Start) / MathF.Max(0.01f, marker.End - marker.Start), 0, 1);
                drawList.AddCircle(at, big + 6f, 0x80FFFFFF, 32, 2f);
                drawList.PathArcTo(at, big + 6f, -MathF.PI / 2f, -MathF.PI / 2f + MathF.Tau * done, 32);
                drawList.PathStroke(0xFF3C45E0, ImDrawFlags.None, 3f);
                //both antlion casts are in the same spot, so put the second label on the next line
                float line = marker.Id == ArenaEventData.Devour ? ImGui.GetTextLineHeight() : 0;
                Label(at + new Vector2(0, big + 16f + line), $"{name} {MathF.Max(0, marker.End - _time):0.0}s");
                continue;
            }
            if(marker.Kind == ReplayMarkerKind.GeyserCircle) {
                //fills up, then flashes on heal
                float heal = marker.End + ArenaEventData.GeyserCircleDelay;
                if(_time > heal + 0.5f) continue;
                var at = toScreen(new(marker.X, marker.Z));
                float r = zoom * ArenaEventData.GeyserRadius;
                float done = Math.Clamp((_time - marker.Start) / MathF.Max(0.01f, heal - marker.Start), 0, 1);
                drawList.AddCircleFilled(at, r * done, done < 1f ? 0x60FFC040u : 0xC0FFE0A0u, 24);
                drawList.AddCircle(at, r, 0xFFFFC040, 24, 1.5f);
                if(canvasHovered && Vector2.Distance(mouse, at) <= r) {
                    ImGui.SetTooltip(ImGuiHelper.WrappedString("Sandpearl shroud\nPlayers standing in one of the small circular indicators on the ground will be granted HP recovery and a boost to the limit gauge.", 400f));
                }
                continue;
            }
            //already picked up
            if(ArenaEventData.IsTaken(marker.Kind) && _time > marker.End - ArenaEventData.TakenSeconds) {
                //show who took the gold for 5s
                if(marker.Player != null && _time < marker.End - ArenaEventData.TakenSeconds + 5f && _tracks.FirstOrDefault(x => x.Alias.Equals(marker.Player)) is { } taker) {
                    Label(toScreen(new(marker.X, marker.Z)), taker.Alias.ShortName, ImGui.GetColorU32(taker.Friendly ? _plugin.Configuration.Colors.CCPlayerTeam : _plugin.Configuration.Colors.CCEnemyTeam), NameFontSize * ImGuiHelpers.GlobalScale);
                }
                continue;
            }
            if(_time > marker.End + 0.3f) continue;
            var point = toScreen(MarkerPosition(marker));
            switch(marker.Kind) {
                case ReplayMarkerKind.Bomb:
                    float fuse = marker.Start + ArenaEventData.BombFuseSeconds - _time;
                    float impact = marker.Start + ArenaEventData.BombImpactSeconds - _time;
                    //landing circle
                    if(impact > -0.4f) {
                        drawList.AddCircleFilled(point, zoom * ArenaEventData.BombImpactRadius, impact > 0 ? 0x4030A0FFu : 0xA030A0FFu, 32);
                        drawList.AddCircle(point, zoom * ArenaEventData.BombImpactRadius, 0xC030A0FF, 32, 1.5f);
                    }
                    //cross explosion. faint at first, stronger once the game shows the telegraph
                    if(fuse > -0.6f) {
                        uint lineColor = fuse > ArenaEventData.BombTelegraphSeconds ? 0x2030A0FFu : fuse > 0 ? 0x5030A0FFu : 0xB030A0FFu;
                        float half = zoom * ArenaEventData.BombLineHalfWidth, reach = zoom * 400f;
                        drawList.AddRectFilled(point - new Vector2(reach, half), point + new Vector2(reach, half), lineColor);
                        drawList.AddRectFilled(point - new Vector2(half, reach), point + new Vector2(half, reach), lineColor);
                    }
                    if(fuse > 0) {
                        Thing(marker.Kind, point, big, 0xFF2020C0, $"{MathF.Ceiling(fuse):0}", "Eruption\nThe Volcanic Heart periodically erupts, scattering self-destructing bombs across the field. Those who fail to avoid their explosive radii will take damage.");
                    }
                    break;
                case ReplayMarkerKind.TrickFloor: {
                    //flips 5s after being stepped on
                    Vector2 corner = new(zoom * ArenaEventData.TrickFloorHalfSize);
                    drawList.AddRect(point - corner, point + corner, 0x70C8E0E8, 0, ImDrawFlags.None, 1.5f);
                    if(canvasHovered && MathF.Abs(mouse.X - point.X) <= corner.X && MathF.Abs(mouse.Y - point.Y) <= corner.Y) {
                        ImGui.SetTooltip(ImGuiHelper.WrappedString("Trick floor\nStanding upon a trick floor for too long will trigger a Tatami Twist, launching the unwitting loiterer into the air and inflicting damage.", 400f));
                    }
                    break;
                }
                case ReplayMarkerKind.Flip: {
                    //red, fading out
                    Vector2 corner = new(zoom * ArenaEventData.TrickFloorHalfSize);
                    float fade = Math.Clamp((marker.End - _time) / MathF.Max(0.01f, marker.End - marker.Start), 0, 1);
                    drawList.AddRectFilled(point - corner, point + corner, 0x002020E0u | ((uint)(40 + 180 * fade) << 24));
                    drawList.AddRect(point - corner, point + corner, 0xFFFFFFFF, 0, ImDrawFlags.None, 2f);
                    break;
                }
                case ReplayMarkerKind.BombOrb:
                    Thing(marker.Kind, point, small, 0xFF30A0FF, null, "Bomb core\nGrants those who acquire it the following:\nAn effect increasing damage dealt for a short time. Stacks up to 10 times.\nA boost to the limit gauge.");
                    break;
                case ReplayMarkerKind.Feather:
                    float launch = marker.Start + ArenaEventData.FeatherSeconds - _time;
                    //no path in older recordings
                    if(marker.Path == null) break;
                    onTop.Add(() => {
                        Thing(marker.Kind, point, big, 0xFF303030, launch > 0 ? $"{MathF.Ceiling(launch):0}" : null, "Black chocobo feather\nGrants players the following:\nA soft landing, nullifying the typical damage taken from turbulence.\nAn effect increasing attack speed and movement speed for a short time.\nA boost to the limit gauge.");
                        if(launch <= 0 && _catches.TryGetValue(marker, out var caught)) {
                            Label(point - new Vector2(0, big + 8f), caught.Alias.ShortName, ImGui.GetColorU32(caught.Friendly ? _plugin.Configuration.Colors.CCPlayerTeam : _plugin.Configuration.Colors.CCEnemyTeam));
                        }
                    });
                    break;
                case ReplayMarkerKind.Tornado:
                    Thing(marker.Kind, point, big, 0xC0C0C0C0, null, "Twister\nStumbling into these twisters will result in damage and knockback.", -_time * TornadoSpin);
                    break;
                case ReplayMarkerKind.SwiftOrb:
                    onTop.Add(() => Thing(marker.Kind, point, small, 0xFF50D050, null, "Swift Sprint\nGreatly increases player movement speed."));
                    break;
                case ReplayMarkerKind.Gold:
                    Thing(marker.Kind, point, small, 0xFF30D8F0, null, "Pile of gold\nPlayers who get their hands on a pile of gold will enjoy a boost to the limit gauge.");
                    break;
                default:
                    //hide until they start moving
                    if(Vector2.Distance(MarkerPosition(marker), new(marker.X, marker.Z)) < 3f) break;
                    var (text, tip) = marker.Kind switch {
                        ReplayMarkerKind.Yojimbo => ("Yo", "Clockwork Yojimbo\nObliterates its surroundings with strong physical damage upon arriving in the vicinity of the centerpoint, checkpoints, and goals."),
                        _ => ("On", "Clockwork Onmyoji\nThose unfortunate enough to meet its gaze will be greatly shrunk in size and suffer the following effects:\nSlower movement and lower inflicted damage.\nIncreased damage taken."),
                    };
                    Creature(marker.Kind, point, MarkerHeading(marker), text, tip);
                    break;
            }
        }
    }

    //elixir icon, or a countdown while on cooldown
    private void DrawKits(ImDrawListPtr drawList, Func<Vector2, Vector2> toScreen, float zoom, bool canvasHovered) {
        if(_time < _matchStart + MedicineKitData.SpawnSeconds) return;
        float r = Math.Clamp(zoom * 1.1f, 7f, 12f) * ImGuiHelpers.GlobalScale;
        var mouse = ImGui.GetIO().MousePos;
        foreach(var kit in _kits) {
            var point = toScreen(kit.Position);
            int last = kit.Pickups.FindLastIndex(x => x.Time <= _time);
            float left = last >= 0 ? kit.Pickups[last].Time + MedicineKitData.RespawnSeconds - _time : 0;
            bool up = left <= 0;
            if(_kitIcon != 0) {
                //dimmed on cooldown
                drawList.AddImage(_plugin.WindowManager.GetTextureHandle(_kitIcon), point - new Vector2(r), point + new Vector2(r), Vector2.Zero, Vector2.One, up ? 0xFFFFFFFF : 0x60FFFFFF);
                drawList.AddRect(point - new Vector2(r), point + new Vector2(r), up ? 0xFFFFFFFF : 0xFF808080);
            } else {
                drawList.AddCircleFilled(point, r, up ? 0xFF3FA046 : 0xC0303030, 20);
                drawList.AddCircle(point, r, up ? 0xFFFFFFFF : 0xFF808080, 20, 1.5f);
            }
            if(!up) {
                string seconds = $"{MathF.Ceiling(left):0}";
                var textSize = ImGui.CalcTextSize(seconds);
                drawList.AddText(point - textSize / 2f + new Vector2(1), 0xFF000000, seconds);
                drawList.AddText(point - textSize / 2f, 0xFFFFFFFF, seconds);
                //show who picked it up for 5s
                if(MedicineKitData.RespawnSeconds - left < 5f) {
                    var taken = kit.Pickups[last];
                    string takenBy = new PlayerAlias(taken.Name, "").ShortName;
                    var nameSize = ImGui.CalcTextSize(takenBy);
                    Vector2 namePosition = point + new Vector2(-nameSize.X / 2f, -r - nameSize.Y - 1f);
                    drawList.AddText(namePosition + new Vector2(1), 0xFF000000, takenBy);
                    drawList.AddText(namePosition, ImGui.GetColorU32(taken.Friendly ? _plugin.Configuration.Colors.CCPlayerTeam : _plugin.Configuration.Colors.CCEnemyTeam), takenBy);
                }
            }
            if(canvasHovered && Vector2.Distance(mouse, point) <= r + 2f) {
                ImGui.SetTooltip(kit.Pickups.Count == 0 ? "Medicine kit\nNobody took this one." : "Medicine kit\n" + string.Join("\n", kit.Pickups.Select(x => $"{Clock(x.Time)} {x.Name}")));
            }
        }
    }

    //what Recuperate and Purify cost
    internal const uint RecuperateMp = 2000;
    private const float NameFontSize = 7f;
    //the game gives this one to follow-up hits, which nobody presses
    private const uint NoIcon = 405;
    //target marks have empty edges, so they're drawn this much bigger than their place in the row
    private const float SignScale = 1.25f;
    //the last action, compared to the icons above the bar
    private const float UseScale = 0.7f;
    //texture, width / height, seconds left
    private List<(uint Icon, float Aspect, float Left)> IconsOver(Track track, uint[] amplification) {
        const float statusAspect = 0.75f;
        List<(uint, float, float)> icons = [];
        if(_showStatuses) {
            //recorded every 0.2s, so it ended by the next sample
            if(track.Guards.Find(x => _time >= x.Start && _time < x.End + (float)ReplayRecorder.Interval) is { } guard) {
                icons.Add((_time >= guard.Cracked ? _guardHalvedIcon : _guardIcon, statusAspect, guard.Start + ReplayStatusData.GuardSeconds - _time));
            }
            var active = track.Statuses.FindAll(x => _time >= x.Start && _time < x.End + (float)ReplayRecorder.Interval);
            foreach(var (id, seconds) in ReplayStatusData.Statuses) {
                //both can be on for a moment
                if(id == ReplayStatusData.Paean && active.Exists(x => x.Id == ReplayStatusData.WardensGrace)) continue;
                if(active.FindLast(x => x.Id == id) is { } status) icons.Add((_statusIcons[id], statusAspect, Math.Min(status.Until - _time, seconds ?? float.MaxValue)));
            }
        }
        if(_showAmplification) {
            foreach(uint id in amplification) {
                if(id == ReplayStatusData.MiracleOfNature && _showStatuses) continue;
                if(track.Statuses.FindLast(x => x.Id == id && _time >= x.Start && _time < x.End + (float)ReplayRecorder.Interval) is not { } status || _statusIcons[id] == 0) continue;
                icons.Add((_statusIcons[id] + (uint)Math.Max(0, status.Stacks - 1), statusAspect, ReplayStatusData.SecondsLeft(status, _time)));
            }
        }
        if(_showArena) {
            foreach(var (from, to) in track.Minis) {
                if(_time >= from && _time < to) icons.Add((_miniIcon, statusAspect, from + ArenaEventData.MiniSeconds - _time));
            }
            foreach(var (from, to) in track.Boosts) {
                if(_time >= from && _time < to) icons.Add((_windIcon, statusAspect, from + ArenaEventData.BlackfeatherSeconds - _time));
            }
            foreach(var id in new[] { ReplayStatusData.SwiftSprint, ReplayStatusData.Hardcore }) {
                if(track.Statuses.FindLast(x => x.Id == id && _time >= x.Start && _time < x.End + (float)ReplayRecorder.Interval) is not { } status || _statusIcons[id] == 0) continue;
                //there's an icon for each number of stacks
                uint icon = _statusIcons[id] + (id == ReplayStatusData.Hardcore ? (uint)ReplayStatusData.StacksAt(track.Statuses, id, _time) - 1 : 0);
                icons.Add((icon, statusAspect, status.Until - _time));
            }
        }
        foreach(var (from, to) in track.Elixirs) {
            if(_time >= from && _time < to) icons.Add((_kitIcon, 1f, from + ReplayStatusData.ElixirSeconds - _time));
        }
        icons.RemoveAll(x => x.Item1 == 0);
        return icons;
    }

    private static float IconRowWidth(float height, List<(uint Icon, float Aspect, float Left)> icons) => icons.Sum(x => x.Aspect * height) + icons.Count - 1;

    private void DrawIconRow(ImDrawListPtr drawList, Vector2 bottomLeft, float height, float textSize, List<(uint Icon, float Aspect, float Left)> icons) {
        float x = bottomLeft.X;
        foreach(var (icon, aspect, left) in icons) {
            Vector2 min = new(x, bottomLeft.Y - height), max = new(x + aspect * height, bottomLeft.Y);
            drawList.AddImage(_plugin.WindowManager.GetTextureHandle(icon), min, max);
            DrawIconSeconds(drawList, min.X, max, textSize, left);
            x = max.X + 1f;
        }
    }

    //first in the icon row. returns the width
    private float DrawSigns(ImDrawListPtr drawList, Track track, Vector2 bottomLeft, float height) {
        var icons = track.Signs.Where(x => _time >= x.Start && _time < x.End + (float)ReplayRecorder.Interval).Select(x => _signIcons[x.Sign]).Where(x => x != 0).ToList();
        var middle = bottomLeft + new Vector2(height, -height) / 2f;
        var half = new Vector2(height * SignScale / 2f);
        foreach(var icon in icons) {
            drawList.AddImage(_plugin.WindowManager.GetTextureHandle(icon), middle - half, middle + half);
            middle.X += height;
        }
        return icons.Count * height;
    }

    private static string SecondsText(float left) => Math.Max(1, (int)MathF.Ceiling(left - 0.05f)).ToString();

    private static void DrawIconSeconds(ImDrawListPtr drawList, float iconLeft, Vector2 iconMax, float textSize, float seconds) {
        float fontSize = textSize * ImGuiHelpers.GlobalScale;
        string text = SecondsText(seconds);
        var bounds = ImGui.CalcTextSize(text) * (fontSize / ImGui.GetFontSize());
        Vector2 position = new((iconLeft + iconMax.X - bounds.X) / 2f, iconMax.Y - bounds.Y + ImGuiHelpers.GlobalScale);
        foreach(var offset in TextOutline) drawList.AddText(ImGui.GetFont(), fontSize, position + offset, 0xFF000000, text);
        drawList.AddText(ImGui.GetFont(), fontSize, position, 0xFFFFFFFF, text);
    }

    //match gauge, same layout as in game
    private void DrawGauge(ImDrawListPtr drawList, Vector2 canvasOrigin, Vector2 canvasSize) {
        float scale = ImGuiHelpers.GlobalScale;
        float width = MathF.Min(640f * scale, canvasSize.X - 20f);
        if(width < 260f) return;
        float rowHeight = 22f * scale;
        Vector2 origin = new(canvasOrigin.X + (canvasSize.X - width) / 2f, canvasOrigin.Y + 6f * scale);
        float plateWidth = 150f * scale;
        float bandWidth = (width - plateWidth) / 2f;

        float leftProgress = ProgressAt(_timeline.TeamProgress?.GetValueOrDefault(_leftTeam), 10f);
        float rightProgress = ProgressAt(_timeline.TeamProgress?.GetValueOrDefault(_rightTeam), 10f);
        //positive crystal position is towards Astra's goal
        float crystal = ProgressAt(_timeline.CrystalPosition, 10f);
        if(_leftTeam != CrystallineConflictTeamName.Astra) crystal = -crystal;
        bool hasProgress = _timeline.TeamProgress != null;

        var gauge = _plugin.WindowManager.GetTextureHandle(GaugeTexture);
        Vector2 Uv(float x, float y) => new(x / 1024f, y / 512f);

        drawList.AddRectFilledMultiColor(origin, origin + new Vector2(bandWidth, rowHeight), Blue & 0x00FFFFFF, (Blue & 0x00FFFFFF) | 0xD0000000, (Blue & 0x00FFFFFF) | 0xD0000000, Blue & 0x00FFFFFF);
        Vector2 rightOrigin = origin + new Vector2(bandWidth + plateWidth, 0);
        drawList.AddRectFilledMultiColor(rightOrigin, rightOrigin + new Vector2(bandWidth, rowHeight), (Red & 0x00FFFFFF) | 0xD0000000, Red & 0x00FFFFFF, Red & 0x00FFFFFF, (Red & 0x00FFFFFF) | 0xD0000000);
        //clock
        Vector2 plateOrigin = origin + new Vector2(bandWidth, 0);
        drawList.AddRectFilled(plateOrigin, plateOrigin + new Vector2(plateWidth, rowHeight), 0xC0101010);
        drawList.AddImage(gauge, plateOrigin, plateOrigin + new Vector2(plateWidth, rowHeight), Uv(GaugePlate.X, GaugePlate.Y), Uv(GaugePlate.Z, GaugePlate.W), 0xFF606060);

        void Text(string text, float x, uint color, bool rightAligned = false, bool centred = false) {
            var textSize = ImGui.CalcTextSize(text);
            Vector2 position = new(x, origin.Y + (rowHeight - textSize.Y) / 2f);
            if(rightAligned) position.X -= textSize.X;
            if(centred) position.X -= textSize.X / 2f;
            drawList.AddText(position + new Vector2(1), 0xFF000000, text);
            drawList.AddText(position, color, text);
        }
        Text(MatchHelper.GetTeamName(_leftTeam).ToUpperInvariant(), origin.X + 22f * scale, 0xFFFFFFFF);
        if(hasProgress) Text($"{leftProgress:0.0}%", origin.X + bandWidth - 12f * scale, 0xFFFFFFFF, rightAligned: true);
        Text(MatchHelper.GetTeamName(_rightTeam).ToUpperInvariant(), origin.X + width - 22f * scale, 0xFFFFFFFF, rightAligned: true);
        if(hasProgress) Text($"{rightProgress:0.0}%", rightOrigin.X + 12f * scale, 0xFFFFFFFF);

        float elapsed = _time - _matchStart;
        bool overtime = elapsed > MatchSeconds;
        int remaining = (int)MathF.Ceiling(MathF.Max(0, MatchSeconds - MathF.Max(0, elapsed)));
        Text(overtime ? "OVERTIME" : $"{remaining / 60} : {remaining % 60:00}", origin.X + width / 2f, overtime ? 0xFF47B3FF : 0xFFFFFFFF, centred: true);

        if(!hasProgress) return;
        //track. the pointed ends of the frame aren't stretched
        Vector2 trackOrigin = origin + new Vector2(0, rowHeight + 2f * scale);
        float trackHeight = 24f * scale;
        float cap = 30f;
        float capWidth = cap * trackHeight / (GaugeFrame.W - GaugeFrame.Y);
        Vector2 innerMin = trackOrigin + new Vector2(capWidth * 0.8f, trackHeight * 0.24f);
        Vector2 innerMax = trackOrigin + new Vector2(width - capWidth * 0.8f, trackHeight * 0.76f);
        float innerWidth = innerMax.X - innerMin.X;
        float middle = innerMin.X + innerWidth / 2f;
        drawList.AddRectFilled(innerMin, innerMax, 0xFF101010);
        //best progress of each team, towards the other side
        drawList.AddRectFilled(new(middle - innerWidth / 2f * Math.Clamp(rightProgress / 100f, 0, 1), innerMin.Y), new(middle, innerMax.Y), Red);
        drawList.AddRectFilled(new(middle, innerMin.Y), new(middle + innerWidth / 2f * Math.Clamp(leftProgress / 100f, 0, 1), innerMax.Y), Blue);
        drawList.AddLine(new(middle, innerMin.Y - 2f), new(middle, innerMax.Y + 2f), 0xB0FFFFFF);

        drawList.AddImage(gauge, trackOrigin, trackOrigin + new Vector2(capWidth, trackHeight), Uv(GaugeFrame.X, GaugeFrame.Y), Uv(GaugeFrame.X + cap, GaugeFrame.W));
        drawList.AddImage(gauge, trackOrigin + new Vector2(capWidth, 0), trackOrigin + new Vector2(width - capWidth, trackHeight), Uv(GaugeFrame.X + cap, GaugeFrame.Y), Uv(GaugeFrame.Z - cap, GaugeFrame.W));
        drawList.AddImage(gauge, trackOrigin + new Vector2(width - capWidth, 0), trackOrigin + new Vector2(width, trackHeight), Uv(GaugeFrame.Z - cap, GaugeFrame.Y), Uv(GaugeFrame.Z, GaugeFrame.W));

        void Diamond(float at, uint color, bool filled, float r) {
            Vector2 c = new(innerMin.X + innerWidth * at, (innerMin.Y + innerMax.Y) / 2f);
            Vector2 up = new(0, -r), right = new(r, 0);
            if(filled) {
                drawList.AddQuadFilled(c + up, c + right, c - up, c - right, color);
                drawList.AddQuad(c + up, c + right, c - up, c - right, 0xFFFFFFFF, 1.5f);
            } else {
                drawList.AddQuadFilled(c + up, c + right, c - up, c - right, 0xFF111111);
                drawList.AddQuad(c + up, c + right, c - up, c - right, color, 2f);
            }
        }
        //checkpoints, approximately halfway
        Diamond(0.25f, Blue, false, 6f * scale);
        Diamond(0.75f, Red, false, 6f * scale);
        Diamond(0.5f + Math.Clamp(crystal, -100f, 100f) / 200f, crystal >= 0 ? Blue : Red, true, 8f * scale);
    }

    //heat wave or turbulence countdown, below the clock
    private void DrawArenaTimer(ImDrawListPtr drawList, Vector2 canvasOrigin, Vector2 canvasSize, bool canvasHovered) {
        uint icon;
        string left, tip;
        int heat = _heatWaves.FindIndex(x => _time >= x && _time < x + ArenaEventData.HeatWaveLength);
        int wind = _winds.FindIndex(x => _time >= x && _time < x + ArenaEventData.FeatherSeconds + ArenaEventData.TornadoSeconds);
        if(heat >= 0) {
            icon = _heatWaveIcon;
            left = $"{MathF.Ceiling(_heatWaves[heat] + ArenaEventData.HeatWaveLength - _time):0}s";
            tip = "Heat waves\nHeat waves atop the Red Sands will deal damage over time to all competitors.";
        } else if(wind >= 0) {
            icon = _windIcon;
            float launch = _winds[wind] + ArenaEventData.FeatherSeconds - _time;
            left = launch > 0 ? $"Launch {MathF.Ceiling(launch):0}s" : $"Tornadoes {MathF.Ceiling(launch + ArenaEventData.TornadoSeconds):0}s";
            tip = launch > 0 ? "Turbulence\nPlayers cast up into the air by turbulence will take damage upon being returned unceremoniously to the ground.\nBlack chocobo feathers grant a soft landing, nullifying the typical damage taken from turbulence.\nThose who do not wish to go flying can negate the effects of turbulence by using Guard." : "Twister\nStumbling into these twisters will result in damage and knockback.";
        } else {
            return;
        }
        if(icon == 0) return;
        float scale = ImGuiHelpers.GlobalScale;
        Vector2 iconSize = new Vector2(27f, 36f) * scale;
        Vector2 min = new(canvasOrigin.X + (canvasSize.X - iconSize.X) / 2f, canvasOrigin.Y + 60f * scale);
        drawList.AddImage(_plugin.WindowManager.GetTextureHandle(icon), min, min + iconSize);
        var textSize = ImGui.CalcTextSize(left);
        Vector2 position = min + new Vector2((iconSize.X - textSize.X) / 2f, iconSize.Y + 1f);
        drawList.AddText(position + new Vector2(1), 0xFF000000, left);
        drawList.AddText(position, 0xFFFFFFFF, left);
        var mouse = ImGui.GetIO().MousePos;
        if(canvasHovered && mouse.X >= min.X && mouse.X <= min.X + iconSize.X && mouse.Y >= min.Y && mouse.Y <= position.Y + textSize.Y) {
            ImGui.SetTooltip(ImGuiHelper.WrappedString(tip, 400f));
        }
    }

    //gray if it's too low for Recuperate
    private static uint MpColor(uint mp) => mp < RecuperateMp ? 0xFFB5AEA9 : 0xFFC5D322;

    private const float RosterRowHeight = 34f;

    private void DrawRoster(Vector2 size) {
        using var child = ImRaii.Child("##replayRoster", size, false);
        if(!child) return;
        var drawList = ImGui.GetWindowDrawList();
        float rowHeight = RosterRowHeight * ImGuiHelpers.GlobalScale;
        foreach(var track in _tracks) {
            var state = StateOf(track);
            var sample = state?.Sample ?? default;
            bool gone = HasLeft(track);
            bool dead = gone || state == null || sample.Hp == 0;
            var origin = ImGui.GetCursorScreenPos();
            float width = ImGui.GetContentRegionAvail().X;
            if(ImGui.InvisibleButton($"##roster{track.Alias.FullName}", new(width, rowHeight))) {
                _selected = _selected == track ? null : track;
            }
            bool hovered = ImGui.IsItemHovered();
            var teamColor = track.Friendly ? _plugin.Configuration.Colors.CCPlayerTeam : _plugin.Configuration.Colors.CCEnemyTeam;
            var background = teamColor;
            if(gone) background = new(0.33f, 0.33f, 0.33f, 0.3f);
            else background.W = dead ? 0.12f : 0.3f;
            drawList.AddRectFilled(origin, origin + new Vector2(width, rowHeight - 2f), ImGui.GetColorU32(background));
            if(track == _selected) {
                drawList.AddRect(origin, origin + new Vector2(width, rowHeight - 2f), ImGui.GetColorU32(_plugin.Configuration.Colors.CCLocalPlayer));
            }
            float iconSize = 22f * ImGuiHelpers.GlobalScale;
            if(track.Job != null && TextureHelper.JobIcons.TryGetValue((Job)track.Job, out uint icon)) {
                drawList.AddImage(_plugin.WindowManager.GetTextureHandle(icon), origin + new Vector2(3f, 4f), origin + new Vector2(3f + iconSize, 4f + iconSize), Vector2.Zero, Vector2.One, dead ? 0x80FFFFFF : 0xFFFFFFFF);
            }
            float left = origin.X + iconSize + 8f;
            float right = origin.X + width - 4f;
            uint textColor = track.Local ? ImGui.GetColorU32(_plugin.Configuration.Colors.CCLocalPlayer) : (dead ? 0xFF909090 : 0xFFFFFFFF);
            string hpText = gone ? "Left" : dead ? "KO" : $"{sample.Hp / 1000f:0.0}k";
            float hpLeft = right - ImGui.CalcTextSize(hpText).X;
            //only these, all the amplifications would leave no room for the name
            var icons = dead ? [] : IconsOver(track, ReplayStatusData.Vulnerability);
            float iconHeight = 18f * ImGuiHelpers.GlobalScale;
            //the HP's width changes, the icon stays in place
            float guardRight = right - ImGui.CalcTextSize("00.0k").X - 4f;
            bool showGuard = track.GuardCooldowns != null && _guardActionIcon != 0;
            float guardLeft = showGuard ? guardRight - iconHeight : hpLeft;
            //left of Guard, so that Guard is in the same place for everyone
            bool showGuardian = track.GuardianCooldowns != null && _guardianActionIcon != 0;
            float guardianRight = guardLeft - 3f;
            float cooldownsLeft = showGuardian ? guardianRight - iconHeight : guardLeft;
            float iconsLeft = icons.Count > 0 ? cooldownsLeft - (showGuard || showGuardian ? 3f : 4f) - IconRowWidth(iconHeight, icons) : cooldownsLeft;
            drawList.PushClipRect(new(left, origin.Y), new(iconsLeft - 2f, origin.Y + rowHeight), true);
            drawList.AddText(new(left, origin.Y + 1f), textColor, track.Alias.ShortName);
            drawList.PopClipRect();
            drawList.AddText(new(hpLeft, origin.Y + 1f), dead && !gone ? Red : 0xFFFFFFFF, hpText);
            if(!dead && track.MaxHp > 0) {
                float barTop = origin.Y + rowHeight - 13f * ImGuiHelpers.GlobalScale;
                float barWidth = right - left;
                var gauge = LimitGaugeOf(track);
                drawList.AddRectFilled(new(left, barTop), new(right, barTop + (gauge != null ? 10f : 7f)), 0xB0000000);
                if(gauge is { } filled) {
                    DrawLimitGauge(drawList, new(left, barTop + 8f), barWidth, filled);
                }
                drawList.AddRectFilled(new(left, barTop), new(left + barWidth * Math.Clamp(sample.Hp / (float)track.MaxHp, 0, 1), barTop + 4.5f), ImGui.GetColorU32(teamColor));
                if(sample.Shield > 0) {
                    drawList.AddRectFilled(new(left, barTop), new(left + barWidth * Math.Clamp(sample.Shield / 100f, 0, 1), barTop + 1.5f), 0xFF7FE9FF);
                }
                drawList.AddRectFilled(new(left, barTop + 5f), new(left + barWidth * Math.Clamp(sample.Mp / 10000f, 0, 1), barTop + 7f), MpColor(sample.Mp));
            } else if(dead && !gone && LimitGaugeOf(track) is { } kept) {
                float gaugeTop = origin.Y + rowHeight - 13f * ImGuiHelpers.GlobalScale + 8f;
                drawList.AddRectFilled(new(left, gaugeTop), new(right, gaugeTop + 2f), 0xB0000000);
                DrawLimitGauge(drawList, new(left, gaugeTop), right - left, kept);
            }
            DrawIconRow(drawList, new(iconsLeft, origin.Y + iconHeight), iconHeight, 12f, icons);
            var mouse = ImGui.GetIO().MousePos;
            void DrawCooldown(string name, string tip, uint actionIcon, List<(float Start, float End)> cooldowns, float iconRight) {
                float cooldown = cooldowns.Find(x => _time >= x.Start && _time < x.End) is { End: > 0 } used ? used.Start + ReplayStatusData.Cooldown - _time : 0;
                bool cooling = !dead && cooldown > 0;
                Vector2 min = new(iconRight - iconHeight, origin.Y), max = new(iconRight, origin.Y + iconHeight);
                drawList.AddImage(_plugin.WindowManager.GetTextureHandle(actionIcon), min, max, Vector2.Zero, Vector2.One, dead || cooling ? 0xFF585858 : 0xFFFFFFFF);
                if(cooling) DrawIconSeconds(drawList, min.X, max, 12f, cooldown);
                if(hovered && mouse.X >= min.X && mouse.X < max.X && mouse.Y <= max.Y + 3f) {
                    string state = gone ? "Left the match." : dead ? "Knocked out." : cooling ? $"{SecondsText(cooldown)}s left." : "Ready.";
                    ImGuiHelper.WrappedTooltip($"{name} cooldown: {state}\n{tip}");
                }
            }
            if(showGuard) DrawCooldown("Guard", ReplayStatusData.GuardTip, _guardActionIcon, track.GuardCooldowns!, guardRight);
            if(showGuardian) DrawCooldown("Guardian", ReplayStatusData.GuardianTip, _guardianActionIcon, track.GuardianCooldowns!, guardianRight);
            if(hovered && mouse.Y <= origin.Y + iconHeight + 3f) {
                float x = iconsLeft;
                foreach(var (statusIcon, aspect, seconds) in icons) {
                    float next = x + aspect * iconHeight + 1f;
                    if(mouse.X >= x && mouse.X < next && _iconTips.TryGetValue(statusIcon, out var tip)) {
                        ImGuiHelper.WrappedTooltip($"{tip.Name}: {SecondsText(seconds)}s left.\n{tip.Tip}");
                    }
                    x = next;
                }
            }
        }
    }
}
