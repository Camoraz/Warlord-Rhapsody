using System;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;
using static WarlordRhapsody.Lobbies.Tests.Accounts;

namespace WarlordRhapsody.Lobbies.Tests
{
    public class LobbyStartTests
    {
        private static readonly MatchId NewMatch = new MatchId(new Guid(42, 0, 0, new byte[8]));

        private static Result Start(Lobby lobby, AccountId by = null, ModeDescriptor mode = null, int seed = 7) =>
            lobby.Start(by ?? Alice, mode ?? TestModes.Skirmish, NewMatch, seed);

        [Test]
        public void Start_Moves_The_Lobby_To_Starting_And_Raises_LobbyStarted()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).AllReady().Build();

            Check.Ok(Start(lobby));

            Assert.AreEqual(LobbyStatus.Starting, lobby.Status);
            Assert.IsInstanceOf<LobbyStarted>(lobby.DequeueEvents().Single());
        }

        [Test]
        public void The_Match_Configuration_Carries_Mode_Map_Seed_And_Match_Id()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).AllReady().Build();
            Start(lobby, seed: 1234);

            var config = ((LobbyStarted)lobby.DequeueEvents().Single()).Configuration;

            Assert.AreEqual(NewMatch, config.MatchId);
            Assert.AreEqual(TestModes.Skirmish.Id, config.ModeId);
            Assert.AreEqual(TestModes.Map, config.MapId);
            Assert.AreEqual(1234, config.Seed);
        }

        [Test]
        public void Seats_Use_One_Based_Player_Ids_And_Skip_Empty_Slots()
        {
            var lobby = new LobbyBuilder().WithMaxPlayers(4).WithPlayers(Bob, Cara).AllReady().Build();
            lobby.Leave(Bob); // alice, _, cara, _
            lobby.SetReady(Cara, true);
            lobby.DequeueEvents();
            Start(lobby);

            var seats = ((LobbyStarted)lobby.DequeueEvents().Single()).Configuration.Seats;

            Assert.AreEqual(2, seats.Count);
            Assert.AreEqual((Alice, 1, 0), (seats[0].Account, seats[0].PlayerId, seats[0].TeamId));
            Assert.AreEqual((Cara, 3, 2), (seats[1].Account, seats[1].PlayerId, seats[1].TeamId));
        }

        [Test]
        public void Only_The_Host_Can_Start()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).AllReady().Build();

            Check.Fails<NotHostError>(Start(lobby, by: Bob));
        }

        [Test]
        public void Start_Needs_The_Modes_Minimum_Player_Count()
        {
            var lobby = new LobbyBuilder().Build(); // host only, Skirmish needs 2

            var error = Check.Fails<TooFewPlayersError>(Start(lobby));

            Assert.AreEqual((2, 1), (error.Min, error.Actual));
        }

        [Test]
        public void Start_Needs_Enough_Distinct_Teams()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();
            lobby.ChangeTeam(Bob, 0, TestModes.Skirmish); // both on team 0
            lobby.SetReady(Bob, true);

            var error = Check.Fails<NotEnoughTeamsError>(Start(lobby));

            Assert.AreEqual((2, 1), (error.Min, error.Actual));
        }

        [Test]
        public void Start_Needs_Every_Non_Host_Player_Ready()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob, Cara).Build();
            lobby.SetReady(Bob, true);

            var error = Check.Fails<PlayersNotReadyError>(Start(lobby));

            CollectionAssert.AreEqual(new[] { Cara }, error.Accounts);
        }

        [Test]
        public void The_Host_Does_Not_Need_To_Be_Ready()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).AllReady().Build();
            Assert.IsFalse(lobby.Slots[0].Ready);

            Check.Ok(Start(lobby));
        }

        [Test]
        public void Start_Rejects_A_Descriptor_For_Another_Mode()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).AllReady().Build();

            Check.Fails<InvalidSettingsError>(Start(lobby, mode: TestModes.Duel));
            Check.Fails<InvalidSettingsError>(lobby.Start(Alice, null, NewMatch, 1));
        }

        [Test]
        public void A_Refused_Start_Changes_Nothing()
        {
            var lobby = new LobbyBuilder().Build();

            Start(lobby);

            Assert.AreEqual(LobbyStatus.Open, lobby.Status);
            Assert.IsEmpty(lobby.DequeueEvents());
        }

        [Test]
        public void Starting_Twice_Is_Refused()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).AllReady().Build();
            Start(lobby);

            var error = Check.Fails<LobbyNotOpenError>(Start(lobby));

            Assert.AreEqual(LobbyStatus.Starting, error.Status);
        }

        [Test]
        public void Coop_Starts_With_A_Single_Team()
        {
            var lobby = new LobbyBuilder().WithMode(TestModes.Coop).WithPlayers(Bob).Build();
            lobby.ChangeTeam(Bob, 0, TestModes.Coop);
            lobby.SetReady(Bob, true);

            Check.Ok(Start(lobby, mode: TestModes.Coop));
        }
    }
}
