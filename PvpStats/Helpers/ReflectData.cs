using PvpStats.Types.Player;
using System.Collections.Generic;

namespace PvpStats.Helpers;

//statuses that reflect damage. each job has one
public static class ReflectData {
    public const uint Nebula = 3051;
    public const uint Chiten = 1240;
    public const uint WreathOfIce = 4316;

    public static readonly IReadOnlyDictionary<Job, uint> Statuses = new Dictionary<Job, uint> {
        { Job.GNB, Nebula },
        { Job.SAM, Chiten },
        { Job.BLM, WreathOfIce },
    };

    public static uint? StatusOf(uint classJobId) => classJobId switch {
        37 => Nebula,
        34 => Chiten,
        25 => WreathOfIce,
        _ => null,
    };
}
