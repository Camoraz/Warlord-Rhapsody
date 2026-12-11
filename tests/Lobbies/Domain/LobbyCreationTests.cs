using System;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;
using static WarlordRhapsody.Lobbies.Tests.Accounts;

namespace WarlordRhapsody.Lobbies.Tests
{
    public class LobbyCreationTests
    {
        private static Result<Lobby> Create(ModeDescriptor mode, LobbySettings settings) =>
            Lobby.Create(LobbyId.New(), Alice, "Alice", settings, mode);

        [Test]
        public void Create_Seats_The_Host_In_The_First_Slot_And_Opens_The_Lobby()
        {
            var lobby = Check.Ok(Create(TestModes.Skirmish, TestModes.SettingsFor(TestModes.Skirmish, 4)));

            Assert.AreEqual(LobbyStatus.Open, lobby.Status);
            Assert.AreEqual(Alice, lobby.Host);
            Assert.AreEqual(new[] { "alice", null, null, null }, Check.Seating(lobby));
            Assert.IsFalse(lobby.IsResume);
        }

        [Test]
        public void Create_Gives_Every_Slot_Its_Own_Team_By_Default()
        {
            var lobby = new LobbyBuilder().WithMaxPlayers(4).Build();

            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, lobby.Slots.Select(s => s.TeamId).ToArray());
        }

        [Test]
        public void Create_Raises_Created_And_Host_Joined()
        {
            var lobby = Check.Ok(Create(TestModes.Skirmish, TestModes.SettingsFor(TestModes.Skirmish)));

            var events = lobby.DequeueEvents();

            Assert.AreEqual(2, events.Count);
            Assert.IsInstanceOf<LobbyCreated>(events[0]);
            var joined = (PlayerJoined)events[1];
            Assert.AreEqual(Alice, joined.Account);
            Assert.AreEqual(0, joined.SlotIndex);
        }

        [Test]
        public void DequeueEvents_Returns_Each_Event_Only_Once()
        {
            var lobby = Check.Ok(Create(TestModes.Skirmish, TestModes.SettingsFor(TestModes.Skirmish)));

            lobby.DequeueEvents();

            Assert.IsEmpty(lobby.DequeueEvents());
        }

        [Test]
        public void Blank_Host_Name_Falls_Back_To_The_Account_Id()
        {
            var lobby = Check.Ok(Lobby.Create(LobbyId.New(), Alice, "  ",
                TestModes.SettingsFor(TestModes.Skirmish), TestModes.Skirmish));

            Assert.AreEqual("alice", lobby.Slots[0].DisplayName);
        }

        [Test]
        public void Create_Rejects_Settings_For_A_Different_Mode()
        {
            var settings = TestModes.SettingsFor(TestModes.Duel);

            Check.Fails<InvalidSettingsError, Lobby>(Create(TestModes.Skirmish, settings));
        }

        [TestCase(1)]
        [TestCase(5)]
        public void Create_Rejects_Player_Counts_Outside_The_Modes_Range(int maxPlayers)
        {
            var settings = TestModes.SettingsFor(TestModes.Skirmish, maxPlayers);

            Check.Fails<InvalidSettingsError, Lobby>(Create(TestModes.Skirmish, settings));
        }

        [Test]
        public void Create_Rejects_A_Negative_Turn_Timer()
        {
            var settings = TestModes.SettingsFor(TestModes.Skirmish, turnTimer: -1);

            Check.Fails<InvalidSettingsError, Lobby>(Create(TestModes.Skirmish, settings));
        }

        [Test]
        public void Create_Rejects_Missing_Settings_Or_Mode()
        {
            Check.Fails<InvalidSettingsError, Lobby>(Create(TestModes.Skirmish, null));
            Check.Fails<InvalidSettingsError, Lobby>(Create(null, TestModes.SettingsFor(TestModes.Skirmish)));
        }
    }
}
