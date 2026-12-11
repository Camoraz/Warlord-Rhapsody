using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;
using static WarlordRhapsody.Lobbies.Tests.Accounts;

namespace WarlordRhapsody.Lobbies.Tests
{
    /// <summary>Open -> Starting -> InMatch -> Open, driven by callbacks from the Matches context.</summary>
    public class LobbyMatchLifecycleTests
    {
        private readonly MatchId match = MatchId.New();

        private Lobby StartedLobby()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).AllReady().Build();
            Check.Ok(lobby.Start(Alice, TestModes.Skirmish, match, 1));
            lobby.DequeueEvents();
            return lobby;
        }

        private Lobby InMatchLobby()
        {
            var lobby = StartedLobby();
            Check.Ok(lobby.MarkMatchCreated(match));
            lobby.DequeueEvents();
            return lobby;
        }

        [Test]
        public void MarkMatchCreated_Links_The_Match_And_Enters_InMatch()
        {
            var lobby = StartedLobby();

            Check.Ok(lobby.MarkMatchCreated(match));

            Assert.AreEqual(LobbyStatus.InMatch, lobby.Status);
            Assert.AreEqual(match, lobby.ActiveMatch);
            Assert.AreEqual(match, ((MatchLinked)lobby.DequeueEvents().Single()).MatchId);
        }

        [Test]
        public void MarkMatchCreated_Is_Refused_Unless_The_Lobby_Is_Starting()
        {
            var lobby = new LobbyBuilder().Build();

            var error = Check.Fails<UnexpectedMatchStateError>(lobby.MarkMatchCreated(match));

            Assert.AreEqual(LobbyStatus.Open, error.Status);
        }

        [Test]
        public void MarkMatchStartFailed_Reopens_The_Lobby_And_Clears_Ready_Flags()
        {
            var lobby = StartedLobby();

            Check.Ok(lobby.MarkMatchStartFailed());

            Assert.AreEqual(LobbyStatus.Open, lobby.Status);
            Assert.IsTrue(lobby.Slots.All(s => !s.Ready));
            Assert.IsInstanceOf<LobbyReopened>(lobby.DequeueEvents().Single());
        }

        [Test]
        public void MarkMatchStartFailed_Is_Refused_Unless_The_Lobby_Is_Starting()
        {
            var lobby = InMatchLobby();

            Check.Fails<UnexpectedMatchStateError>(lobby.MarkMatchStartFailed());
        }

        [Test]
        public void MarkMatchEnded_Reopens_A_Normal_Lobby_For_A_Rematch()
        {
            var lobby = InMatchLobby();

            Check.Ok(lobby.MarkMatchEnded(match));

            Assert.AreEqual(LobbyStatus.Open, lobby.Status);
            Assert.IsNull(lobby.ActiveMatch);
            Assert.IsTrue(lobby.Slots.All(s => !s.Ready));
            Assert.IsInstanceOf<LobbyReopened>(lobby.DequeueEvents().Single());
        }

        [Test]
        public void MarkMatchEnded_For_A_Different_Match_Is_Refused()
        {
            var lobby = InMatchLobby();

            Check.Fails<UnexpectedMatchStateError>(lobby.MarkMatchEnded(MatchId.New()));

            Assert.AreEqual(LobbyStatus.InMatch, lobby.Status);
            Assert.AreEqual(match, lobby.ActiveMatch);
        }

        [Test]
        public void MarkMatchEnded_Before_The_Match_Exists_Is_Refused()
        {
            var lobby = StartedLobby();

            Check.Fails<UnexpectedMatchStateError>(lobby.MarkMatchEnded(match));
        }

        [Test]
        public void Nobody_Can_Join_Or_Leave_While_In_Match()
        {
            var lobby = InMatchLobby();

            Check.Fails<LobbyNotOpenError>(lobby.Join(Cara, "Cara"));
            Check.Fails<LobbyNotOpenError>(lobby.Leave(Bob));
        }

        [Test]
        public void After_A_Rematch_Reopen_The_Players_Can_Ready_And_Start_Again()
        {
            var lobby = InMatchLobby();
            lobby.MarkMatchEnded(match);
            lobby.SetReady(Bob, true);

            Check.Ok(lobby.Start(Alice, TestModes.Skirmish, MatchId.New(), 2));
        }
    }
}
