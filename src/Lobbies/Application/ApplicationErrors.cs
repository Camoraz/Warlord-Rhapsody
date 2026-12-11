using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;

namespace WarlordRhapsody.Lobbies.Application
{
    public sealed record LobbyNotFoundError(LobbyId LobbyId) : LobbyError;
    public sealed record ModeNotFoundError(ModeId ModeId) : LobbyError;
    public sealed record BotNotFoundError(BotId BotId) : LobbyError;
    public sealed record SavedMatchNotFoundError(MatchId MatchId) : LobbyError;
}
