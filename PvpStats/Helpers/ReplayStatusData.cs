using System.Collections.Generic;

namespace PvpStats.Helpers;

//statuses shown as icons over players in the replay. Guard is recorded separately
public static class ReplayStatusData {
    public const uint Paean = 3143;
    //the Warden's Paean turns into this when it removes or blocks something
    public const uint WardensGrace = 2178;

    public const float GuardSeconds = 4f;
    //cast time of Standard-issue Elixir
    public const float ElixirSeconds = 4.5f;

    //in the order they're shown
    //Seconds: full duration of the ones that only start counting down after their animation
    public static readonly (uint Id, float? Seconds)[] Statuses = [
        (1302, 10f), //Hallowed Ground
        (3039, 10f), //Undead Redemption
        (1240, 4f), //Chiten
        (1301, null), //Covered, from Guardian. On the ally, the paladin has 1300
        (Paean, null),
        (WardensGrace, null),
        (3248, null), //Resilience, from Purify
        (1343, null), //Stun
        (1347, null), //Silence
        (3219, null), //Deep Freeze
        (3085, null), //Miracle of Nature
        (3023, null), //Hysteria
        (3024, null), //Seduced
        (3174, null), //Meteodrive
        (1345, null), //Bind
        (1344, null), //Heavy
    ];
}
