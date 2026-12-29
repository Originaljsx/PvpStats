//stubs for the two Dalamud types the tested files reference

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
