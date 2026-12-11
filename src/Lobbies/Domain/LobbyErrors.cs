using System.Collections.Generic;
using WarlordRhapsody.Contracts;

namespace WarlordRhapsody.Lobbies.Domain
{
    public sealed record NotHostError(AccountId Attempted) : LobbyError;
    public sealed record NotSeatedError(AccountId Account) : LobbyError;
    public sealed record AlreadySeatedError(AccountId Account) : LobbyError;
    public sealed record LobbyFullError(int MaxPlayers) : LobbyError;
    public sealed record LobbyNotOpenError(LobbyStatus Status) : LobbyError;
    public sealed record CannotKickHostError : LobbyError;
    public sealed record NotABotError(AccountId Account) : LobbyError;

    public sealed record InvalidSettingsError(string Reason) : LobbyError;
    public sealed record SettingsLockedError : LobbyError;
    public sealed record TeamsLockedError : LobbyError;
    public sealed record InvalidTeamError(int TeamId, int MaxTeams) : LobbyError;
    public sealed record CapacityBelowOccupancyError(int Requested, int Occupied) : LobbyError;

    public sealed record TooFewPlayersError(int Min, int Actual) : LobbyError;
    public sealed record TooManyPlayersError(int Max, int Actual) : LobbyError;
    public sealed record NotEnoughTeamsError(int Min, int Actual) : LobbyError;
    public sealed record PlayersNotReadyError(IReadOnlyList<AccountId> Accounts) : LobbyError;

    // Continuing a saved match
    public sealed record NotReservedForResumeError(AccountId Account) : LobbyError;
    public sealed record ResumeSeatsUnfilledError(IReadOnlyList<AccountId> Missing) : LobbyError;

    // Match lifecycle callbacks
    public sealed record UnexpectedMatchStateError(LobbyStatus Status) : LobbyError;
}
