using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;
using static WarlordRhapsody.Lobbies.Tests.Accounts;

namespace WarlordRhapsody.Lobbies.Tests
{
    public class LobbySettingsTests
    {
        [Test]
        public void Host_Can_Change_The_Settings()
        {
            var lobby = new LobbyBuilder().WithMaxPlayers(4).Build();
            var settings = TestModes.SettingsFor(TestModes.Skirmish, maxPlayers: 3, turnTimer: 60);

            Check.Ok(lobby.ChangeSettings(Alice, settings, TestModes.Skirmish));

            Assert.AreEqual(settings, lobby.Settings);
            Assert.AreEqual(3, lobby.Slots.Count);
            Assert.AreEqual(settings, ((SettingsChanged)lobby.DequeueEvents().Single()).Settings);
        }

        [Test]
        public void Only_The_Host_Can_Change_Settings()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();

            Check.Fails<NotHostError>(lobby.ChangeSettings(Bob, TestModes.SettingsFor(TestModes.Skirmish, 3), TestModes.Skirmish));
        }

        [Test]
        public void Invalid_Settings_Are_Refused_And_Change_Nothing()
        {
            var lobby = new LobbyBuilder().Build();
            var before = lobby.Settings;

            Check.Fails<InvalidSettingsError>(lobby.ChangeSettings(Alice,
                TestModes.SettingsFor(TestModes.Skirmish, turnTimer: -5), TestModes.Skirmish));

            Assert.AreEqual(before, lobby.Settings);
            Assert.IsEmpty(lobby.DequeueEvents());
        }

        [Test]
        public void Capacity_Cannot_Drop_Below_The_Number_Of_Seated_Players()
        {
            var lobby = new LobbyBuilder().WithMaxPlayers(4).WithPlayers(Bob, Cara).Build();

            var error = Check.Fails<CapacityBelowOccupancyError>(lobby.ChangeSettings(Alice,
                TestModes.SettingsFor(TestModes.Skirmish, 2), TestModes.Skirmish));

            Assert.AreEqual(2, error.Requested);
            Assert.AreEqual(3, error.Occupied);
        }

        [Test]
        public void Shrinking_Compacts_Players_Into_The_Lowest_Slots()
        {
            var lobby = new LobbyBuilder().WithMaxPlayers(4).WithPlayers(Bob, Cara).Build();
            lobby.Leave(Bob); // alice, _, cara, _

            Check.Ok(lobby.ChangeSettings(Alice, TestModes.SettingsFor(TestModes.Skirmish, 2), TestModes.Skirmish));

            Assert.AreEqual(new[] { "alice", "cara" }, Check.Seating(lobby));
        }

        [Test]
        public void A_Settings_Change_Clears_Everyones_Ready_Flag()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).AllReady().Build();

            lobby.ChangeSettings(Alice, TestModes.SettingsFor(TestModes.Skirmish, 3), TestModes.Skirmish);

            Assert.IsTrue(lobby.Slots.All(s => !s.Ready));
        }

        [Test]
        public void Teams_Are_Kept_When_The_Mode_Stays_The_Same()
        {
            var lobby = new LobbyBuilder().WithMaxPlayers(4).WithPlayers(Bob).Build();
            lobby.ChangeTeam(Bob, 0, TestModes.Skirmish);

            lobby.ChangeSettings(Alice, TestModes.SettingsFor(TestModes.Skirmish, 3), TestModes.Skirmish);

            Assert.AreEqual(0, lobby.Slots[1].TeamId);
        }

        [Test]
        public void Teams_Reset_To_One_Per_Slot_When_The_Mode_Changes()
        {
            var lobby = new LobbyBuilder().WithMaxPlayers(4).WithPlayers(Bob).Build();
            lobby.ChangeTeam(Bob, 0, TestModes.Skirmish);

            Check.Ok(lobby.ChangeSettings(Alice, TestModes.SettingsFor(TestModes.Coop, 4), TestModes.Coop));

            Assert.AreEqual(TestModes.Coop.Id, lobby.Settings.ModeId);
            Assert.AreEqual(new[] { 0, 1 }, lobby.Slots.Where(s => s.IsOccupied).Select(s => s.TeamId).ToArray());
        }

        [Test]
        public void Settings_Are_Locked_Once_The_Lobby_Is_Starting()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).AllReady().Build();
            lobby.Start(Alice, TestModes.Skirmish, MatchId.New(), 1);

            Check.Fails<LobbyNotOpenError>(lobby.ChangeSettings(Alice,
                TestModes.SettingsFor(TestModes.Skirmish, 3), TestModes.Skirmish));
        }
    }
}
