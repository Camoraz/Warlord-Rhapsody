using System.Collections.Generic;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;

namespace WarlordRhapsody.Lobbies.Application
{
    // Ports: what the lobby application layer needs from the outside world. Infrastructure (or
    // another bounded context, through an adapter) implements them.

    public interface ILobbyRepository
    {
        bool TryGet(LobbyId id, out Lobby lobby);
        void Save(Lobby lobby);
    }

    /// <summary>Lets a resume lobby learn who played a saved match. Implemented by the Matches context.</summary>
    public interface ISavedMatchCatalog
    {
        bool TryGet(MatchId id, out SavedMatchInfo saved);
    }

    /// <summary>Id and seed generation behind an interface so tests stay deterministic.</summary>
    public interface IIdSource
    {
        LobbyId NewLobbyId();
        MatchId NewMatchId();
        int NewSeed();

        /// <summary>A fresh synthetic account for a bot's seat. Never collides with a human's.</summary>
        AccountId NewBotAccount();
    }

    /// <summary>Receives lobby events after the lobby has been saved.</summary>
    public interface ILobbyEventPublisher
    {
        void Publish(IReadOnlyList<ILobbyEvent> events);
    }
}
