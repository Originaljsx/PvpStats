using System;
using System.Collections.Generic;

namespace PvpStats.Types.Match.Timeline;

//positions during a match, ~150 KB for 5 minutes. see ReplayCodec for the format
public class ReplayRecording {
    //sample times are relative to this
    public DateTime Start { get; set; }
    //player alias -> packed samples
    public Dictionary<string, byte[]> Players { get; set; } = [];
    public Dictionary<string, uint> MaxHp { get; set; } = [];
    //player alias -> packed samples, see LimitGaugeTrack. players that couldn't be read are missing. null for older matches
    public Dictionary<string, byte[]>? LimitGauge { get; set; }
    public byte[]? Crystal { get; set; }
    //null for older matches
    public List<ReplayPickup>? Pickups { get; set; }
    //null for older matches
    public List<ReplayMarker>? Markers { get; set; }
    //null for older matches
    public List<ReplayGuard>? Guards { get; set; }
    //buffs and debuffs, see ReplayStatusData. null for older matches
    public List<ReplayStatus>? Statuses { get; set; }
    //includes interrupted casts. null for older matches
    public List<ReplayElixir>? Elixirs { get; set; }
    //target marks from the player's own team, the game doesn't send the enemy's. null for older matches
    public List<ReplaySign>? Signs { get; set; }
    //player alias -> packed actions they used. null for older matches
    public Dictionary<string, byte[]>? Uses { get; set; }
}

//times are in seconds since ReplayRecording.Start
public class ReplaySign {
    //who has the mark
    public string Player { get; set; } = "";
    //0 is Attack 1. the Marker sheet's row is one higher
    public int Sign { get; set; }
    //first and last seen
    public float Start { get; set; }
    public float End { get; set; }
}

//times are in seconds since ReplayRecording.Start
public class ReplayElixir {
    public string Player { get; set; } = "";
    public float Start { get; set; }
    public float End { get; set; }
}

//times are in seconds since ReplayRecording.Start
public class ReplayGuard {
    public string Player { get; set; } = "";
    public float Start { get; set; }
    //halved by Shield Smite or Chain Stratagem
    public float? Cracked { get; set; }
    public float End { get; set; }
}

//times are in seconds since ReplayRecording.Start
public class ReplayStatus {
    public string Player { get; set; } = "";
    public uint Id { get; set; }
    //first and last seen
    public float Start { get; set; }
    public float End { get; set; }
    //when it runs out if nothing removes it
    public float Until { get; set; }
    //only for the ones in ReplayStatusData.MaxStacks, otherwise 0
    public int Stacks { get; set; }
}

//anything arena events put on the map, and ground circles
public class ReplayMarker {
    public Helpers.ReplayMarkerKind Kind { get; set; }
    //action id, for casts and ground circles
    public uint Id { get; set; }
    /// <summary>Seconds since <see cref="ReplayRecording.Start"/> it was first and last seen. For a cast, when it starts and lands.</summary>
    public float Start { get; set; }
    public float End { get; set; }
    /// <summary>For a trick floor's flip: when someone stepped on the mat, and when it was set off. Null if not known.</summary>
    public float? SteppedOn { get; set; }
    public float? Triggered { get; set; }
    /// <summary>Where it first was.</summary>
    public float X { get; set; }
    public float Z { get; set; }
    //time, X, Z repeated. only for markers that move
    public List<float>? Path { get; set; }
    //caster of a ground circle, or who took a pile of gold. null if unknown
    public string? Player { get; set; }
}

public class ReplayPickup {
    //seconds since ReplayRecording.Start
    public float Time { get; set; }
    public string Player { get; set; } = "";
    //position of the player, not the kit
    public float X { get; set; }
    public float Z { get; set; }
}
