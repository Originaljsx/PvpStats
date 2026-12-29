//The only two things the tested files take from Dalamud, so that they compile without it.
//Snapshots are always built from numbers in the tests, never from a character.

namespace Dalamud.Utility {
    internal static class StringExtensions {
        public static bool IsNullOrEmpty(this string? value) => string.IsNullOrEmpty(value);
    }
}

namespace Dalamud.Game.ClientState.Objects.Types {
    public interface IBattleChara {
        uint MaxHp { get; }
        uint CurrentHp { get; }
        uint MaxMp { get; }
        uint CurrentMp { get; }
        byte ShieldPercentage { get; }
        System.Collections.Generic.IEnumerable<IStatus> StatusList { get; }
    }

    public interface IStatus {
        uint StatusId { get; }
        ushort Param { get; }
        float RemainingTime { get; }
    }
}
