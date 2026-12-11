using WarlordRhapsody.Contracts;

namespace WarlordRhapsody.Lobbies.Domain
{
    /// <summary>
    /// Something that happened to a lobby. Raised by the aggregate, collected with
    /// <see cref="Lobby.DequeueEvents"/> and published by the application layer after saving.
    /// </summary>
    public interface ILobbyEvent
    {
        LobbyId LobbyId { get; }
    }

    public sealed record LobbyCreated(LobbyId LobbyId, AccountId Host, LobbySettings Settings) : ILobbyEvent;
    public sealed record PlayerJoined(LobbyId LobbyId, AccountId Account, int SlotIndex) : ILobbyEvent;
    public sealed record PlayerLeft(LobbyId LobbyId, AccountId Account, bool WasKicked) : ILobbyEvent;

    /// <summary>A bot took a seat. <see cref="Account"/> is the bot's own synthetic account.</summary>
    public sealed record BotAdded(LobbyId LobbyId, AccountId Account, BotId Bot, int SlotIndex) : ILobbyEvent;
    public sealed record BotRemoved(LobbyId LobbyId, AccountId Account, int SlotIndex) : ILobbyEvent;
    public sealed record HostChanged(LobbyId LobbyId, AccountId NewHost) : ILobbyEvent;
    public sealed record ReadyChanged(LobbyId LobbyId, AccountId Account, bool Ready) : ILobbyEvent;
    public sealed record TeamChanged(LobbyId LobbyId, AccountId Account, int TeamId) : ILobbyEvent;
    public sealed record SettingsChanged(LobbyId LobbyId, LobbySettings Settings) : ILobbyEvent;
    public sealed record LobbyClosed(LobbyId LobbyId) : ILobbyEvent;

    /// <summary>The host started a new match. The Matches context reacts to this.</summary>
    public sealed record LobbyStarted(LobbyId LobbyId, MatchConfiguration Configuration) : ILobbyEvent;

    /// <summary>The host asked to continue a saved match with its original participants.</summary>
    public sealed record LobbyResumeRequested(LobbyId LobbyId, MatchId MatchId) : ILobbyEvent;

    public sealed record MatchLinked(LobbyId LobbyId, MatchId MatchId) : ILobbyEvent;
    public sealed record LobbyReopened(LobbyId LobbyId) : ILobbyEvent;
}
