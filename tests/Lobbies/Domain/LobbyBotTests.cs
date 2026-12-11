using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;
using static WarlordRhapsody.Lobbies.Tests.Accounts;
using static WarlordRhapsody.Lobbies.Tests.TestBots;

namespace WarlordRhapsody.Lobbies.Tests
{
    /// <summary>
    /// Bots take seats like players, but only the host places them, they are always ready, they
    /// never act for themselves, and they can never be host.
    /// </summary>
    public class LobbyBotTests
    {
        private static Lobby Skirmish() => new LobbyBuilder().Build();

        #region Adding

        [Test]
        public void AddBot_Seats_The_Bot_In_The_First_Free_Slot()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();

            Check.Ok(lobby.AddBot(Alice, Bot1, Passive));

            var slot = lobby.Slots[2];
            Assert.AreEqual(Bot1, slot.Occupant);
            Assert.IsTrue(slot.IsBot);
            Assert.AreEqual(Passive.Id, slot.Bot);
            Assert.AreEqual("Passive bot", slot.DisplayName);
            Assert.AreEqual(2, slot.TeamId, "free-for-all by default, like any other slot");
        }

        [Test]
        public void AddBot_Raises_BotAdded()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();

            lobby.AddBot(Alice, Bot1, Passive);

            var added = (BotAdded)lobby.DequeueEvents().Single();
            Assert.AreEqual(lobby.Id, added.LobbyId);
            Assert.AreEqual(Bot1, added.Account);
            Assert.AreEqual(Passive.Id, added.Bot);
            Assert.AreEqual(2, added.SlotIndex);
        }

        [Test]
        public void A_Bot_Is_Ready_Without_Anyone_Confirming()
        {
            var lobby = Skirmish();

            lobby.AddBot(Alice, Bot1, Passive);

            Assert.IsTrue(lobby.Slots[1].Ready);
        }

        [Test]
        public void Only_The_Host_Can_Add_A_Bot()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();

            var error = Check.Fails<NotHostError>(lobby.AddBot(Bob, Bot1, Passive));

            Assert.AreEqual(Bob, error.Attempted);
            Assert.IsEmpty(lobby.DequeueEvents());
        }

        [Test]
        public void A_Full_Lobby_Refuses_Another_Bot()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob, Cara, Dan).Build();

            var error = Check.Fails<LobbyFullError>(lobby.AddBot(Alice, Bot1, Passive));

            Assert.AreEqual(4, error.MaxPlayers);
        }

        [Test]
        public void Bots_Take_Seats_Away_From_Players()
        {
            var lobby = new LobbyBuilder().WithMaxPlayers(2).WithBots(Bot1).Build();

            Check.Fails<LobbyFullError>(lobby.Join(Bob, "Bob"));
        }

        [Test]
        public void A_Bot_Cannot_Be_Added_Twice_Under_The_Same_Account()
        {
            var lobby = new LobbyBuilder().WithBots(Bot1).Build();

            Check.Fails<AlreadySeatedError>(lobby.AddBot(Alice, Bot1, Passive));
        }

        [Test]
        public void A_Bot_Cannot_Be_Added_Once_The_Match_Is_Starting()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).AllReady().Build();
            Check.Ok(lobby.Start(Alice, TestModes.Skirmish, MatchId.New(), 1));

            var error = Check.Fails<LobbyNotOpenError>(lobby.AddBot(Alice, Bot1, Passive));

            Assert.AreEqual(LobbyStatus.Starting, error.Status);
        }

        [Test]
        public void A_Resume_Lobby_Takes_No_Extra_Bots()
        {
            var lobby = Check.Ok(Lobby.CreateForResume(LobbyId.New(), Alice, "Alice", TestSaved.AliceVsBob()));

            Check.Fails<SettingsLockedError>(lobby.AddBot(Alice, Bot1, Passive));
        }

        #endregion

        #region Removing

        [Test]
        public void RemoveBot_Frees_The_Slot_And_Raises_BotRemoved()
        {
            var lobby = new LobbyBuilder().WithBots(Bot1).Build();

            Check.Ok(lobby.RemoveBot(Alice, Bot1));

            Assert.IsFalse(lobby.Slots[1].IsOccupied);
            Assert.IsFalse(lobby.Slots[1].IsBot);
            var removed = (BotRemoved)lobby.DequeueEvents().Single();
            Assert.AreEqual(Bot1, removed.Account);
            Assert.AreEqual(1, removed.SlotIndex);
        }

        [Test]
        public void A_Player_Can_Take_The_Seat_A_Removed_Bot_Left()
        {
            var lobby = new LobbyBuilder().WithBots(Bot1).Build();
            lobby.RemoveBot(Alice, Bot1);

            Check.Ok(lobby.Join(Bob, "Bob"));

            Assert.AreEqual(Bob, lobby.Slots[1].Occupant);
            Assert.IsFalse(lobby.Slots[1].IsBot);
            Assert.IsFalse(lobby.Slots[1].Ready, "a player, unlike a bot, starts out not ready");
        }

        [Test]
        public void Only_The_Host_Can_Remove_A_Bot()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).WithBots(Bot1).Build();

            Check.Fails<NotHostError>(lobby.RemoveBot(Bob, Bot1));
            Assert.IsTrue(lobby.Slots[2].IsBot);
        }

        [Test]
        public void RemoveBot_Refuses_A_Human()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();

            var error = Check.Fails<NotABotError>(lobby.RemoveBot(Alice, Bob));

            Assert.AreEqual(Bob, error.Account);
            Assert.AreEqual(Bob, lobby.Slots[1].Occupant);
        }

        [Test]
        public void RemoveBot_Refuses_Someone_Who_Is_Not_Seated()
        {
            var lobby = Skirmish();

            Check.Fails<NotSeatedError>(lobby.RemoveBot(Alice, Bot1));
        }

        [Test]
        public void Kicking_A_Bot_Removes_It_Without_Anyone_Having_Left()
        {
            var lobby = new LobbyBuilder().WithBots(Bot1).Build();

            Check.Ok(lobby.Kick(Alice, Bot1));

            Assert.IsFalse(lobby.Slots[1].IsOccupied);
            Assert.IsInstanceOf<BotRemoved>(lobby.DequeueEvents().Single());
        }

        [Test]
        public void A_Resume_Lobby_Keeps_The_Bots_Of_The_Saved_Match()
        {
            var lobby = Check.Ok(Lobby.CreateForResume(LobbyId.New(), Alice, "Alice", TestSaved.AliceVsBot()));

            Check.Fails<SettingsLockedError>(lobby.RemoveBot(Alice, Bot1));
            Assert.IsTrue(lobby.Slots[1].IsBot);
        }

        #endregion

        #region Teams

        [Test]
        public void The_Host_Can_Put_A_Bot_On_A_Team()
        {
            var lobby = new LobbyBuilder().WithBots(Bot1).Build();
            lobby.DequeueEvents();

            Check.Ok(lobby.ChangeBotTeam(Alice, Bot1, 3, TestModes.Skirmish));

            Assert.AreEqual(3, lobby.Slots[1].TeamId);
            var changed = (TeamChanged)lobby.DequeueEvents().Single();
            Assert.AreEqual(Bot1, changed.Account);
            Assert.AreEqual(3, changed.TeamId);
            Assert.IsTrue(lobby.Slots[1].Ready, "a bot stays ready");
        }

        [Test]
        public void Only_The_Host_Can_Move_A_Bot_Between_Teams()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).WithBots(Bot1).Build();

            Check.Fails<NotHostError>(lobby.ChangeBotTeam(Bob, Bot1, 0, TestModes.Skirmish));
        }

        [Test]
        public void Bot_Teams_Are_Locked_When_The_Mode_Fixes_The_Teams()
        {
            var lobby = new LobbyBuilder().WithMode(TestModes.Duel).WithBots(Bot1).Build();

            Check.Fails<TeamsLockedError>(lobby.ChangeBotTeam(Alice, Bot1, 0, TestModes.Duel));
        }

        [Test]
        public void A_Bot_Team_Must_Exist()
        {
            var lobby = new LobbyBuilder().WithBots(Bot1).Build();

            Check.Fails<InvalidTeamError>(lobby.ChangeBotTeam(Alice, Bot1, 4, TestModes.Skirmish));
            Check.Fails<InvalidTeamError>(lobby.ChangeBotTeam(Alice, Bot1, -1, TestModes.Skirmish));
        }

        [Test]
        public void ChangeBotTeam_Refuses_A_Human()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).Build();

            Check.Fails<NotABotError>(lobby.ChangeBotTeam(Alice, Bob, 3, TestModes.Skirmish));
        }

        #endregion

        #region Bots do not act for themselves

        [Test]
        public void A_Bot_Account_Cannot_Perform_Player_Actions()
        {
            var lobby = new LobbyBuilder().WithBots(Bot1).Build();

            Check.Fails<NotSeatedError>(lobby.SetReady(Bot1, false));
            Check.Fails<NotSeatedError>(lobby.ChangeTeam(Bot1, 3, TestModes.Skirmish));
            Check.Fails<NotSeatedError>(lobby.Leave(Bot1));

            Assert.IsTrue(lobby.Slots[1].IsBot, "still seated");
            Assert.IsTrue(lobby.Slots[1].Ready, "still ready");
            Assert.AreEqual(1, lobby.Slots[1].TeamId, "team untouched");
        }

        #endregion

        #region Starting

        [Test]
        public void The_Host_And_A_Bot_Can_Start_Without_Anyone_Readying_Up()
        {
            var lobby = new LobbyBuilder().WithBots(Bot1).Build();

            Check.Ok(lobby.Start(Alice, TestModes.Skirmish, MatchId.New(), 1));
        }

        [Test]
        public void Bots_Count_Toward_The_Minimum_Of_Players()
        {
            var alone = Skirmish();
            var error = Check.Fails<TooFewPlayersError>(alone.Start(Alice, TestModes.Skirmish, MatchId.New(), 1));
            Assert.AreEqual(1, error.Actual);

            var withBot = new LobbyBuilder().WithBots(Bot1).Build();
            Check.Ok(withBot.Start(Alice, TestModes.Skirmish, MatchId.New(), 1));
        }

        [Test]
        public void The_Seats_Of_The_Match_Say_Which_Seat_Is_A_Bot()
        {
            var lobby = new LobbyBuilder().WithBots(Bot1).Build();
            lobby.Start(Alice, TestModes.Skirmish, MatchId.New(), 1);

            var seats = ((LobbyStarted)lobby.DequeueEvents().Single()).Configuration.Seats;

            Assert.AreEqual(2, seats.Count);
            Assert.AreEqual(Alice, seats[0].Account);
            Assert.IsFalse(seats[0].IsBot);
            Assert.AreEqual(Bot1, seats[1].Account);
            Assert.AreEqual(2, seats[1].PlayerId);
            Assert.IsTrue(seats[1].IsBot);
            Assert.AreEqual(Passive.Id, seats[1].Bot);
            Assert.AreEqual("Passive bot", seats[1].DisplayName);
        }

        [Test]
        public void A_Bot_On_The_Hosts_Team_Does_Not_Make_A_Second_Team()
        {
            var lobby = new LobbyBuilder().WithBots(Bot1).Build();
            lobby.ChangeBotTeam(Alice, Bot1, 0, TestModes.Skirmish);

            var error = Check.Fails<NotEnoughTeamsError>(lobby.Start(Alice, TestModes.Skirmish, MatchId.New(), 1));

            Assert.AreEqual(1, error.Actual);
        }

        [Test]
        public void Only_Players_Are_Listed_As_Not_Ready()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).WithBots(Bot1).Build();

            var error = Check.Fails<PlayersNotReadyError>(lobby.Start(Alice, TestModes.Skirmish, MatchId.New(), 1));

            CollectionAssert.AreEqual(new[] { Bob }, error.Accounts);
        }

        #endregion

        #region Host

        [Test]
        public void When_The_Host_Leaves_The_Next_Human_Hosts_Even_If_A_Bot_Sits_Before_Them()
        {
            var lobby = new LobbyBuilder().WithBots(Bot1).Build(); // alice, bot
            Check.Ok(lobby.Join(Bob, "Bob"));                     // alice, bot, bob
            lobby.DequeueEvents();

            Check.Ok(lobby.Leave(Alice));

            Assert.AreEqual(Bob, lobby.Host);
            Assert.AreEqual(LobbyStatus.Open, lobby.Status);
            Assert.IsTrue(lobby.DequeueEvents().OfType<HostChanged>().Any(e => e.NewHost.Equals(Bob)));
        }

        [Test]
        public void The_Lobby_Closes_When_Only_Bots_Are_Left()
        {
            var lobby = new LobbyBuilder().WithBots(Bot1, Bot2).Build();
            lobby.DequeueEvents();

            Check.Ok(lobby.Leave(Alice));

            Assert.AreEqual(LobbyStatus.Closed, lobby.Status);
            var events = lobby.DequeueEvents();
            Assert.IsTrue(events.OfType<LobbyClosed>().Any());
            Assert.IsFalse(events.OfType<HostChanged>().Any(), "a bot never becomes host");
        }

        #endregion

        #region Table changes

        [Test]
        public void Bots_Stay_Ready_When_The_Lobby_Reopens_After_A_Match()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).WithBots(Bot1).AllReady().Build();
            var match = MatchId.New();
            lobby.Start(Alice, TestModes.Skirmish, match, 1);
            lobby.MarkMatchCreated(match);

            Check.Ok(lobby.MarkMatchEnded(match));

            Assert.IsFalse(lobby.Slots[1].Ready, "the player confirms again");
            Assert.IsTrue(lobby.Slots[2].Ready, "the bot is always ready");
        }

        [Test]
        public void Bots_Survive_A_Settings_Change_That_Moves_Their_Slot()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).WithBots(Bot1).AllReady().Build(); // alice, bob, bot
            lobby.Leave(Bob);                                                                    // alice, _, bot

            Check.Ok(lobby.ChangeSettings(Alice, TestModes.SettingsFor(TestModes.Skirmish, 3), TestModes.Skirmish));

            Assert.AreEqual(Bot1, lobby.Slots[1].Occupant, "slots are compacted");
            Assert.IsTrue(lobby.Slots[1].IsBot);
            Assert.AreEqual(Passive.Id, lobby.Slots[1].Bot);
            Assert.IsTrue(lobby.Slots[1].Ready);
        }

        [Test]
        public void A_Settings_Change_Makes_Players_Confirm_Again_But_Not_Bots()
        {
            var lobby = new LobbyBuilder().WithPlayers(Bob).WithBots(Bot1).AllReady().Build();

            Check.Ok(lobby.ChangeSettings(Alice, TestModes.SettingsFor(TestModes.Skirmish, 3), TestModes.Skirmish));

            Assert.IsFalse(lobby.Slots[1].Ready);
            Assert.IsTrue(lobby.Slots[2].Ready);
        }

        #endregion

        #region Resume

        [Test]
        public void A_Resume_Lobby_Seats_The_Bots_Of_The_Saved_Match_Right_Away()
        {
            var lobby = Check.Ok(Lobby.CreateForResume(LobbyId.New(), Alice, "Alice", TestSaved.AliceVsBot()));

            Assert.AreEqual(Alice, lobby.Slots[0].Occupant);
            Assert.AreEqual(Bot1, lobby.Slots[1].Occupant);
            Assert.IsTrue(lobby.Slots[1].IsBot);
            Assert.AreEqual(Passive.Id, lobby.Slots[1].Bot);
            Assert.AreEqual(1, lobby.Slots[1].TeamId);
            Assert.IsTrue(lobby.Slots[1].Ready);

            var added = lobby.DequeueEvents().OfType<BotAdded>().Single();
            Assert.AreEqual(Bot1, added.Account);
            Assert.AreEqual(1, added.SlotIndex);
        }

        [Test]
        public void A_Resume_Lobby_With_Bots_Only_Waits_For_The_Humans()
        {
            var lobby = Check.Ok(Lobby.CreateForResume(LobbyId.New(), Alice, "Alice", TestSaved.AliceVsBot()));

            Check.Ok(lobby.Start(Alice, TestModes.Duel, MatchId.New(), 1));

            Assert.IsInstanceOf<LobbyResumeRequested>(lobby.DequeueEvents().Last());
        }

        [Test]
        public void A_Bot_Seat_Of_A_Saved_Match_Cannot_Host_The_Resume_Lobby()
        {
            var result = Lobby.CreateForResume(LobbyId.New(), Bot1, "Bot", TestSaved.AliceVsBot());

            Check.Fails<NotReservedForResumeError, Lobby>(result);
        }

        #endregion
    }
}
