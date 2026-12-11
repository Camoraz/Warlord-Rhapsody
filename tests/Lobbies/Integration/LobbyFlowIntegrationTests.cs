using System;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Application;
using WarlordRhapsody.Lobbies.Domain;
using static WarlordRhapsody.Lobbies.Tests.Accounts;

namespace WarlordRhapsody.Lobbies.Tests
{
    /// <summary>
    /// The whole module together: real service, repository and event bus. A small fake "Matches
    /// context" subscribes to the bus and answers the way the real one would (it calls back into
    /// the service from inside the event handler, which the synchronous publisher allows).
    /// </summary>
    public class LobbyFlowIntegrationTests : LobbyServiceFixture
    {
        private bool matchesShouldSucceed;

        [SetUp]
        public void WireFakeMatchesContext()
        {
            matchesShouldSucceed = true;

            bus.Subscribe<LobbyStarted>(e =>
            {
                if (matchesShouldSucceed)
                    service.OnMatchCreated(e.LobbyId, e.Configuration.MatchId);
                else
                    service.OnMatchStartFailed(e.LobbyId);
            });
            bus.Subscribe<LobbyResumeRequested>(e => service.OnMatchCreated(e.LobbyId, e.MatchId));
        }

        private Type[] EventTypes() => published.Events.Select(e => e.GetType()).ToArray();

        [Test]
        public void Happy_Path_From_Creation_To_A_Running_Match()
        {
            var id = CreateLobby(TestModes.Skirmish);
            Join(id, Bob);
            Ready(id, Bob);

            Check.Ok(service.StartMatch(id, Alice));

            var lobby = Stored(id);
            Assert.AreEqual(LobbyStatus.InMatch, lobby.Status);
            Assert.AreEqual(ids.LastMatchId, lobby.ActiveMatch);
            Assert.AreEqual(new[]
            {
                typeof(LobbyCreated), typeof(PlayerJoined), typeof(PlayerJoined),
                typeof(ReadyChanged), typeof(LobbyStarted), typeof(MatchLinked),
            }, EventTypes());
        }

        [Test]
        public void The_Match_Configuration_Reflects_What_The_Players_Chose()
        {
            var id = CreateLobby(TestModes.Skirmish, maxPlayers: 4);
            Join(id, Bob, Cara);
            Check.Ok(service.ChangeTeam(id, Cara, 0)); // Cara joins Alice's team
            Ready(id, Bob, Cara);

            Check.Ok(service.StartMatch(id, Alice));

            var seats = published.Single<LobbyStarted>().Configuration.Seats;
            Assert.AreEqual(new[] { 0, 1, 0 }, seats.Select(s => s.TeamId).ToArray());
            Assert.AreEqual(new[] { 1, 2, 3 }, seats.Select(s => s.PlayerId).ToArray());
        }

        [Test]
        public void A_Rematch_Reopens_The_Lobby_And_Needs_Everyone_To_Ready_Again()
        {
            var id = CreateLobby();
            Join(id, Bob);
            Ready(id, Bob);
            Check.Ok(service.StartMatch(id, Alice));

            Check.Ok(service.OnMatchEnded(id, ids.LastMatchId));

            Assert.AreEqual(LobbyStatus.Open, Stored(id).Status);
            Check.Fails<PlayersNotReadyError>(service.StartMatch(id, Alice));
            Ready(id, Bob);
            Check.Ok(service.StartMatch(id, Alice));
            Assert.AreEqual(LobbyStatus.InMatch, Stored(id).Status);
        }

        [Test]
        public void When_The_Match_Cannot_Be_Created_The_Lobby_Reopens_And_Can_Retry()
        {
            matchesShouldSucceed = false;
            var id = CreateLobby();
            Join(id, Bob);
            Ready(id, Bob);

            Check.Ok(service.StartMatch(id, Alice));

            Assert.AreEqual(LobbyStatus.Open, Stored(id).Status);
            Assert.IsNotEmpty(published.Of<LobbyReopened>());

            matchesShouldSucceed = true;
            Ready(id, Bob);
            Check.Ok(service.StartMatch(id, Alice));
            Assert.AreEqual(LobbyStatus.InMatch, Stored(id).Status);
        }

        [Test]
        public void The_Lobby_Cannot_Be_Changed_While_The_Match_Runs()
        {
            var id = CreateLobby();
            Join(id, Bob);
            Ready(id, Bob);
            Check.Ok(service.StartMatch(id, Alice));

            Check.Fails<LobbyNotOpenError>(service.Join(id, Cara, "Cara"));
            Check.Fails<LobbyNotOpenError>(service.Leave(id, Bob));
            Check.Fails<LobbyNotOpenError>(service.ChangeSettings(id, Alice, TestModes.SettingsFor(TestModes.Skirmish, 3)));
            Check.Fails<LobbyNotOpenError>(service.StartMatch(id, Alice));
        }

        [Test]
        public void When_The_Host_Leaves_The_Next_Player_Can_Start_The_Match()
        {
            var id = CreateLobby(TestModes.Skirmish);
            Join(id, Bob, Cara);
            Ready(id, Cara);

            Check.Ok(service.Leave(id, Alice));

            Assert.AreEqual(Bob, Stored(id).Host);
            Check.Fails<NotHostError>(service.StartMatch(id, Cara));
            Check.Ok(service.StartMatch(id, Bob)); // host Bob needs no ready flag, Cara is ready
            Assert.AreEqual(LobbyStatus.InMatch, Stored(id).Status);
        }

        [Test]
        public void A_Full_Lobby_Accepts_A_New_Player_Once_Someone_Leaves()
        {
            var id = CreateLobby(TestModes.Duel);
            Join(id, Bob);
            Check.Fails<LobbyFullError>(service.Join(id, Cara, "Cara"));

            Check.Ok(service.Kick(id, Alice, Bob));
            Check.Ok(service.Join(id, Cara, "Cara"));

            Assert.AreEqual(new[] { "alice", "cara" }, Check.Seating(Stored(id)));
        }

        [Test]
        public void The_Last_Player_Leaving_Closes_The_Lobby_For_Good()
        {
            var id = CreateLobby();

            Assert.AreEqual(LobbyStatus.Open, Stored(id).Status);

            Check.Ok(service.Leave(id, Alice));

            Assert.AreEqual(LobbyStatus.Closed, Stored(id).Status);
            Assert.IsNotEmpty(published.Of<LobbyClosed>());
            Check.Fails<LobbyNotOpenError>(service.Join(id, Bob, "Bob"));
        }

        [Test]
        public void Resume_Flow_From_Saved_Match_To_A_Closed_Lobby()
        {
            var saved = TestSaved.AliceVsBob();
            savedMatches.Add(saved);

            var id = Check.Ok(service.CreateResumeLobby(Alice, "Alice", saved.MatchId));
            Check.Fails<ResumeSeatsUnfilledError>(service.StartMatch(id, Alice));
            Join(id, Bob);
            Ready(id, Bob);
            Check.Ok(service.StartMatch(id, Alice));

            Assert.AreEqual(LobbyStatus.InMatch, Stored(id).Status);
            Assert.AreEqual(saved.MatchId, Stored(id).ActiveMatch);
            Assert.IsEmpty(published.Of<LobbyStarted>(), "a resume never creates a new match configuration");

            Check.Ok(service.OnMatchEnded(id, saved.MatchId));
            Assert.AreEqual(LobbyStatus.Closed, Stored(id).Status);
        }

        [Test]
        public void Independent_Lobbies_Do_Not_Affect_Each_Other()
        {
            var first = CreateLobby(host: Alice);
            var second = CreateLobby(host: Dan);
            Join(first, Bob);
            Join(second, Eve);

            Check.Ok(service.Leave(first, Bob));

            Assert.AreEqual(new[] { "alice", null, null, null }, Check.Seating(Stored(first)));
            Assert.AreEqual(new[] { "dan", "eve", null, null }, Check.Seating(Stored(second)));
        }
    }
}
