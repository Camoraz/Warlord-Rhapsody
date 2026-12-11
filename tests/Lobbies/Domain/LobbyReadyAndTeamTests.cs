using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Lobbies.Domain;
using static WarlordRhapsody.Lobbies.Tests.Accounts;

namespace WarlordRhapsody.Lobbies.Tests
{
    public class LobbyReadyAndTeamTests
    {
        #region Ready

        [Test]
        public void SetReady_Marks_The_Slot_And_Raises_An_Event()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();

            Check.Ok(lobby.SetReady(Bob, true));

            Assert.IsTrue(lobby.Slots[1].Ready);
            var changed = (ReadyChanged)lobby.DequeueEvents().Single();
            Assert.AreEqual(Bob, changed.Account);
            Assert.IsTrue(changed.Ready);
        }

        [Test]
        public void SetReady_To_The_Same_Value_Is_A_Silent_Success()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();
            lobby.SetReady(Bob, true);
            lobby.DequeueEvents();

            Check.Ok(lobby.SetReady(Bob, true));

            Assert.IsEmpty(lobby.DequeueEvents());
        }

        [Test]
        public void SetReady_When_Not_Seated_Is_Refused()
        {
            var lobby = new LobbyBuilder().Build();

            Check.Fails<NotSeatedError>(lobby.SetReady(Bob, true));
        }

        #endregion

        #region Teams

        [Test]
        public void ChangeTeam_Moves_The_Player_And_Clears_Their_Ready_Flag()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).AllReady().Build();

            Check.Ok(lobby.ChangeTeam(Bob, 0, TestModes.Skirmish));

            Assert.AreEqual(0, lobby.Slots[1].TeamId);
            Assert.IsFalse(lobby.Slots[1].Ready);
            var changed = (TeamChanged)lobby.DequeueEvents().Single();
            Assert.AreEqual(0, changed.TeamId);
        }

        [Test]
        public void ChangeTeam_Is_Refused_In_Modes_With_Fixed_Teams()
        {
            var lobby = new LobbyBuilder().WithMode(TestModes.Duel).WithPlayers(Bob).Build();

            Check.Fails<TeamsLockedError>(lobby.ChangeTeam(Bob, 0, TestModes.Duel));
        }

        [TestCase(-1)]
        [TestCase(4)]
        public void ChangeTeam_Rejects_Team_Ids_Outside_The_Table(int teamId)
        {
            var lobby = new LobbyBuilder().WithMaxPlayers(4).WithPlayers(Bob).Build();

            var error = Check.Fails<InvalidTeamError>(lobby.ChangeTeam(Bob, teamId, TestModes.Skirmish));

            Assert.AreEqual(4, error.MaxTeams);
        }

        [Test]
        public void ChangeTeam_When_Not_Seated_Is_Refused()
        {
            var lobby = new LobbyBuilder().Build();

            Check.Fails<NotSeatedError>(lobby.ChangeTeam(Bob, 1, TestModes.Skirmish));
        }

        #endregion
    }
}
