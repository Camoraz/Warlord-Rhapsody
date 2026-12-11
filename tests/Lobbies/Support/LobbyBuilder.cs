using System;
using System.Collections.Generic;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;

namespace WarlordRhapsody.Lobbies.Tests
{
    /// <summary>
    /// Builds a <see cref="Lobby"/> in a given situation without repeating setup in every test.
    /// The lobby is returned with its creation events already dequeued, so a test sees only the
    /// events caused by the call it is actually testing.
    /// </summary>
    public sealed class LobbyBuilder
    {
        private ModeDescriptor mode = TestModes.Skirmish;
        private int? maxPlayers;
        private AccountId host = Accounts.Alice;
        private readonly List<AccountId> joiners = new List<AccountId>();
        private readonly List<AccountId> botAccounts = new List<AccountId>();
        private bool allReady;
        private LobbyId id = new LobbyId(Guid.NewGuid());

        public LobbyBuilder WithMode(ModeDescriptor value) { mode = value; return this; }
        public LobbyBuilder WithMaxPlayers(int value) { maxPlayers = value; return this; }
        public LobbyBuilder WithHost(AccountId value) { host = value; return this; }
        public LobbyBuilder WithId(LobbyId value) { id = value; return this; }

        /// <summary>Players seated after the host, in order (slot 1, 2, ...).</summary>
        public LobbyBuilder WithPlayers(params AccountId[] players) { joiners.AddRange(players); return this; }

        /// <summary>Passive bots seated by the host after the players, one per account given.</summary>
        public LobbyBuilder WithBots(params AccountId[] bots) { botAccounts.AddRange(bots); return this; }

        /// <summary>Every non-host player is ready.</summary>
        public LobbyBuilder AllReady() { allReady = true; return this; }

        public ModeDescriptor Mode => mode;

        public Lobby Build()
        {
            var settings = TestModes.SettingsFor(mode, maxPlayers);
            var created = Lobby.Create(id, host, host.Value, settings, mode);
            if (!created.IsSuccess)
                throw new InvalidOperationException($"Test setup failed: {created.Error}");

            var lobby = created.Value;
            foreach (var who in joiners)
                Require(lobby.Join(who, who.Value), $"join {who}");

            foreach (var bot in botAccounts)
                Require(lobby.AddBot(host, bot, TestBots.Passive), $"add bot {bot}");

            if (allReady)
                foreach (var who in joiners)
                    Require(lobby.SetReady(who, true), $"ready {who}");

            lobby.DequeueEvents();
            return lobby;
        }

        private static void Require(Result result, string what)
        {
            if (!result.IsSuccess)
                throw new InvalidOperationException($"Test setup failed ({what}): {result.Error}");
        }
    }
}
