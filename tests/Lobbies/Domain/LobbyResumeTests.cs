using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;
using static WarlordRhapsody.Lobbies.Tests.Accounts;

namespace WarlordRhapsody.Lobbies.Tests
{
    /// <summary>Lobbies created to continue a saved match (Alice vs Bob).</summary>
    public class LobbyResumeTests
    {
        private SavedMatchInfo saved;

        [SetUp]
        public void SetUp() => saved = TestSaved.AliceVsBob();

        private Lobby ResumeLobby(AccountId host = null) =>
            Check.Ok(Lobby.CreateForResume(LobbyId.New(), host ?? Alice, "host", saved));

        #region Creation

        [Test]
        public void Resume_Lobby_Copies_Mode_Map_And_Seat_Count_From_The_Saved_Match()
        {
            var lobby = ResumeLobby();

            Assert.IsTrue(lobby.IsResume);
            Assert.AreEqual(saved.ModeId, lobby.Settings.ModeId);
            Assert.AreEqual(saved.MapId, lobby.Settings.MapId);
            Assert.AreEqual(2, lobby.Settings.MaxPlayers);
        }

        [Test]
        public void Resume_Slots_Are_Reserved_For_The_Original_Players_With_Their_Teams()
        {
            var lobby = ResumeLobby();

            Assert.AreEqual(Alice, lobby.Slots[0].ReservedFor);
            Assert.AreEqual(Bob, lobby.Slots[1].ReservedFor);
            Assert.AreEqual(new[] { 0, 1 }, lobby.Slots.Select(s => s.TeamId).ToArray());
        }

        [Test]
        public void The_Host_Takes_Their_Own_Reserved_Slot_Even_If_It_Is_Not_The_First()
        {
            var lobby = ResumeLobby(host: Bob);

            Assert.IsFalse(lobby.Slots[0].IsOccupied);
            Assert.AreEqual(Bob, lobby.Slots[1].Occupant);
            Assert.AreEqual(Bob, lobby.Host);
        }

        [Test]
        public void Someone_Who_Played_No_Part_Cannot_Host_The_Resume_Lobby()
        {
            var result = Lobby.CreateForResume(LobbyId.New(), Cara, "Cara", saved);

            Check.Fails<NotReservedForResumeError, Lobby>(result);
        }

        #endregion

        #region Seating and locks

        [Test]
        public void Original_Players_Join_Their_Reserved_Slot()
        {
            var lobby = ResumeLobby();

            Check.Ok(lobby.Join(Bob, "Bob"));

            Assert.AreEqual(Bob, lobby.Slots[1].Occupant);
        }

        [Test]
        public void Strangers_Cannot_Join()
        {
            var lobby = ResumeLobby();

            Check.Fails<NotReservedForResumeError>(lobby.Join(Cara, "Cara"));
        }

        [Test]
        public void A_Player_Who_Leaves_Keeps_Their_Reserved_Slot_And_Team()
        {
            var lobby = ResumeLobby();
            lobby.Join(Bob, "Bob");

            lobby.Leave(Bob);

            Assert.AreEqual(Bob, lobby.Slots[1].ReservedFor);
            Assert.AreEqual(1, lobby.Slots[1].TeamId);
            Check.Ok(lobby.Join(Bob, "Bob"));
        }

        [Test]
        public void Teams_Cannot_Be_Changed()
        {
            var lobby = ResumeLobby();

            Check.Fails<TeamsLockedError>(lobby.ChangeTeam(Alice, 1, TestModes.Duel));
        }

        [Test]
        public void Settings_Cannot_Be_Changed()
        {
            var lobby = ResumeLobby();

            Check.Fails<SettingsLockedError>(lobby.ChangeSettings(Alice, TestModes.SettingsFor(TestModes.Duel), TestModes.Duel));
        }

        #endregion

        #region Starting

        [Test]
        public void Start_Waits_For_Every_Original_Player_To_Be_Seated()
        {
            var lobby = ResumeLobby();

            var error = Check.Fails<ResumeSeatsUnfilledError>(lobby.Start(Alice, TestModes.Duel, MatchId.New(), 1));

            CollectionAssert.AreEqual(new[] { Bob }, error.Missing);
        }

        [Test]
        public void Start_Waits_For_Players_To_Be_Ready()
        {
            var lobby = ResumeLobby();
            lobby.Join(Bob, "Bob");

            var error = Check.Fails<PlayersNotReadyError>(lobby.Start(Alice, TestModes.Duel, MatchId.New(), 1));

            CollectionAssert.AreEqual(new[] { Bob }, error.Accounts);
        }

        [Test]
        public void Start_Requests_The_Saved_Match_Instead_Of_Creating_A_New_One()
        {
            var lobby = ResumeLobby();
            lobby.Join(Bob, "Bob");
            lobby.SetReady(Bob, true);
            lobby.DequeueEvents();

            Check.Ok(lobby.Start(Alice, TestModes.Duel, MatchId.New(), 1));

            Assert.AreEqual(LobbyStatus.Starting, lobby.Status);
            var requested = (LobbyResumeRequested)lobby.DequeueEvents().Single();
            Assert.AreEqual(saved.MatchId, requested.MatchId);
        }

        [Test]
        public void When_The_Resumed_Match_Ends_The_Lobby_Closes()
        {
            var lobby = ResumeLobby();
            lobby.Join(Bob, "Bob");
            lobby.SetReady(Bob, true);
            lobby.Start(Alice, TestModes.Duel, MatchId.New(), 1);
            lobby.MarkMatchCreated(saved.MatchId);
            lobby.DequeueEvents();

            Check.Ok(lobby.MarkMatchEnded(saved.MatchId));

            Assert.AreEqual(LobbyStatus.Closed, lobby.Status);
            Assert.IsInstanceOf<LobbyClosed>(lobby.DequeueEvents().Single());
        }

        #endregion
    }
}
