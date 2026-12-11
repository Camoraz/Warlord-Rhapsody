using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Lobbies.Application;
using WarlordRhapsody.Lobbies.Domain;
using WarlordRhapsody.Lobbies.Infrastructure;
using WarlordRhapsody.Matches.Application;

namespace WarlordRhapsody.Client.Tests
{
    /// <summary>
    /// The bridge reacts to LobbyStarted by asking the Matches context for a match. These tests only
    /// count how often it asks: a catalog that cannot resolve the map makes every attempt fail
    /// early, which keeps the tests independent of unit definitions and the rest of the kernel.
    /// </summary>
    public class LobbyMatchBridgeTests
    {
        private sealed class CountingMapCatalog : IMapCatalog
        {
            public int Lookups;

            public bool TryGet(MapId id, out MapDefinition map)
            {
                Lookups++;
                map = null;
                return false;
            }
        }

        private static readonly AccountId Host = new AccountId("host");
        private static readonly AccountId Guest = new AccountId("guest");

        private LobbyEventPublisher bus;
        private LobbyService lobbies;
        private CountingMapCatalog maps;
        private MatchService matches;

        [SetUp]
        public void SetUp()
        {
            bus = new LobbyEventPublisher();
            lobbies = new LobbyService(
                new InMemoryLobbyRepository(), GameModes.All, new NoSavedMatches(), new RandomIdSource(), bus);
            maps = new CountingMapCatalog();
            matches = new MatchService(maps, new InMemoryMatchRepository());
        }

        /// <summary>
        /// A start the bridge cannot turn into a match is logged as an error: expected here, once
        /// per live bridge. Declared inside each test, because Unity scopes log checks to the test body.
        /// </summary>
        private static void ExpectOneFailedStartLog() =>
            LogAssert.Expect(LogType.Error, new Regex("Could not create match"));

        private void StartADuel()
        {
            var settings = new LobbySettings(GameModes.Duel.Id, new MapId("m"), 2);
            var id = lobbies.CreateLobby(Host, "Host", settings).Value;
            lobbies.Join(id, Guest, "Guest");
            lobbies.SetReady(id, Guest, true);

            var started = lobbies.StartMatch(id, Host);
            Assert.IsTrue(started.IsSuccess, "the lobby itself must accept the start");
        }

        [Test]
        public void A_Live_Bridge_Asks_For_One_Match_Per_Start()
        {
            using var bridge = new LobbyMatchBridge(bus, lobbies, matches);
            ExpectOneFailedStartLog();

            StartADuel();

            Assert.AreEqual(1, maps.Lookups);
        }

        [Test]
        public void A_Disposed_Bridge_Ignores_Starts()
        {
            var bridge = new LobbyMatchBridge(bus, lobbies, matches);
            bridge.Dispose();

            StartADuel();

            Assert.AreEqual(0, maps.Lookups);
        }

        [Test]
        public void Replacing_A_Bridge_Does_Not_Leave_The_Old_One_Listening()
        {
            // Host, back to the menu, host again on the same bus: the old bridge must be gone.
            var first = new LobbyMatchBridge(bus, lobbies, matches);
            first.Dispose();
            using var second = new LobbyMatchBridge(bus, lobbies, matches);
            ExpectOneFailedStartLog();

            StartADuel();

            Assert.AreEqual(1, maps.Lookups, "a stale bridge would have asked twice");
        }

        private sealed class NoSavedMatches : ISavedMatchCatalog
        {
            public bool TryGet(MatchId id, out SavedMatchInfo info) { info = null; return false; }
        }
    }
}
