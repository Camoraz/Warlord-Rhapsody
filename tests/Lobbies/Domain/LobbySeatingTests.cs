using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;
using static WarlordRhapsody.Lobbies.Tests.Accounts;

namespace WarlordRhapsody.Lobbies.Tests
{
    /// <summary>Join, Leave, Kick and host migration.</summary>
    public class LobbySeatingTests
    {
        #region Join

        [Test]
        public void Join_Takes_The_Lowest_Free_Slot()
        {
            var lobby = new LobbyBuilder().Build();

            Check.Ok(lobby.Join(Bob, "Bob"));

            Assert.AreEqual(new[] { "alice", "bob", null, null }, Check.Seating(lobby));
            var joined = (PlayerJoined)lobby.DequeueEvents().Single();
            Assert.AreEqual(1, joined.SlotIndex);
        }

        [Test]
        public void Join_Reuses_A_Slot_That_Was_Vacated()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob, Cara).Build();
            Check.Ok(lobby.Leave(Bob));

            Check.Ok(lobby.Join(Dan, "Dan"));

            Assert.AreEqual(new[] { "alice", "dan", "cara", null }, Check.Seating(lobby));
        }

        [Test]
        public void Join_Twice_Is_Refused()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();

            var error = Check.Fails<AlreadySeatedError>(lobby.Join(Bob, "Bob"));

            Assert.AreEqual(Bob, error.Account);
            Assert.IsEmpty(lobby.DequeueEvents());
        }

        [Test]
        public void Join_A_Full_Lobby_Is_Refused()
        {
            var lobby = new LobbyBuilder().WithMode(TestModes.Duel).WithPlayers(Bob).Build();

            var error = Check.Fails<LobbyFullError>(lobby.Join(Cara, "Cara"));

            Assert.AreEqual(2, error.MaxPlayers);
        }

        [Test]
        public void Join_Is_Refused_Once_The_Lobby_Is_No_Longer_Open()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).AllReady().Build();
            Check.Ok(lobby.Start(Alice, TestModes.Skirmish, MatchId.New(), 1));

            var error = Check.Fails<LobbyNotOpenError>(lobby.Join(Cara, "Cara"));

            Assert.AreEqual(LobbyStatus.Starting, error.Status);
        }

        #endregion

        #region Leave

        [Test]
        public void Leave_Frees_The_Slot_And_Resets_Its_Team()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();
            lobby.ChangeTeam(Bob, 0, TestModes.Skirmish);

            Check.Ok(lobby.Leave(Bob));

            Assert.IsFalse(lobby.Slots[1].IsOccupied);
            Assert.AreEqual(1, lobby.Slots[1].TeamId);
            Assert.IsFalse(lobby.Slots[1].Ready);
        }

        [Test]
        public void Leave_Raises_PlayerLeft_Without_The_Kicked_Flag()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();

            lobby.Leave(Bob);

            var left = (PlayerLeft)lobby.DequeueEvents().Single();
            Assert.AreEqual(Bob, left.Account);
            Assert.IsFalse(left.WasKicked);
        }

        [Test]
        public void Leave_When_Not_Seated_Is_Refused()
        {
            var lobby = new LobbyBuilder().Build();

            Check.Fails<NotSeatedError>(lobby.Leave(Bob));
        }

        [Test]
        public void Host_Leaving_Passes_The_Host_Role_To_The_Lowest_Seated_Player()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob, Cara).Build();

            Check.Ok(lobby.Leave(Alice));

            Assert.AreEqual(Bob, lobby.Host);
            var events = lobby.DequeueEvents();
            Assert.IsInstanceOf<PlayerLeft>(events[0]);
            Assert.AreEqual(Bob, ((HostChanged)events[1]).NewHost);
        }

        [Test]
        public void Last_Player_Leaving_Closes_The_Lobby()
        {
            var lobby = new LobbyBuilder().Build();

            Check.Ok(lobby.Leave(Alice));

            Assert.AreEqual(LobbyStatus.Closed, lobby.Status);
            Assert.IsInstanceOf<LobbyClosed>(lobby.DequeueEvents().Last());
        }

        [Test]
        public void A_Closed_Lobby_Accepts_Nobody()
        {
            var lobby = new LobbyBuilder().Build();
            lobby.Leave(Alice);

            var error = Check.Fails<LobbyNotOpenError>(lobby.Join(Bob, "Bob"));

            Assert.AreEqual(LobbyStatus.Closed, error.Status);
        }

        #endregion

        #region Kick

        [Test]
        public void Host_Can_Kick_A_Player()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();

            Check.Ok(lobby.Kick(Alice, Bob));

            Assert.IsFalse(lobby.Slots[1].IsOccupied);
            var left = (PlayerLeft)lobby.DequeueEvents().Single();
            Assert.IsTrue(left.WasKicked);
        }

        [Test]
        public void Only_The_Host_Can_Kick()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob, Cara).Build();

            var error = Check.Fails<NotHostError>(lobby.Kick(Bob, Cara));

            Assert.AreEqual(Bob, error.Attempted);
            Assert.AreEqual(3, lobby.Slots.Count(s => s.IsOccupied));
        }

        [Test]
        public void The_Host_Cannot_Be_Kicked()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();

            Check.Fails<CannotKickHostError>(lobby.Kick(Alice, Alice));
        }

        [Test]
        public void Kicking_Someone_Who_Is_Not_Seated_Is_Refused()
        {
            var lobby = new LobbyBuilder().Build();

            Check.Fails<NotSeatedError>(lobby.Kick(Alice, Bob));
        }

        #endregion
    }
}
