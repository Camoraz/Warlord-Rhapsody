using WarlordRhapsody.Contracts;

namespace WarlordRhapsody.Lobbies.Domain
{
    public enum LobbyStatus
    {
        /// <summary>Players can join, leave and change settings.</summary>
        Open,
        /// <summary>Start was accepted; waiting for the Matches context to confirm the match exists.</summary>
        Starting,
        /// <summary>A match created from this lobby is running.</summary>
        InMatch,
        Closed
    }

    /// <summary>What the host chooses.</summary>
    public sealed record LobbySettings(
        ModeId ModeId,
        MapId MapId,
        int MaxPlayers,
        int TurnTimerSeconds = 0,
        bool IsPrivate = false);
}
