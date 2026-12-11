using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Application;
using WarlordRhapsody.Lobbies.Domain;
using static WarlordRhapsody.Lobbies.Tests.Accounts;

namespace WarlordRhapsody.Lobbies.Tests
{
    /// <summary>The plumbing around bots: the catalog lookup, the generated account, save and publish.</summary>
    public class LobbyBotServiceTests : LobbyServiceFixture
    {
        [Test]
        public void AddBot_Returns_The_Account_Generated_For_The_Bot_And_Publishes_It()
        {
            var lobby = CreateLobby();
            published.Clear();

            var account = Check.Ok(service.AddBot(lobby, Alice, TestBots.Passive.Id));

            Assert.AreEqual(ids.LastBotAccount, account);
            Assert.AreEqual(account, Stored(lobby).Slots[1].Occupant);
            Assert.AreEqual(account, published.Single<BotAdded>().Account);
        }

        [Test]
        public void An_Unknown_Bot_Is_Refused_Before_Anything_Is_Generated_Or_Published()
        {
            var lobby = CreateLobby();
            published.Clear();

            var error = Check.Fails<BotNotFoundError, AccountId>(service.AddBot(lobby, Alice, new BotId("nonexistent")));

            Assert.AreEqual("nonexistent", error.BotId.Value);
            Assert.IsNull(ids.LastBotAccount);
            Assert.IsEmpty(published.Events);
        }

        [Test]
        public void A_Service_Built_Without_A_Bot_Catalog_Offers_No_Bots()
        {
            var noBots = new LobbyService(repository, TestModes.All, savedMatches, ids, published);
            var lobby = Check.Ok(noBots.CreateLobby(Alice, "Alice", TestModes.SettingsFor(TestModes.Skirmish)));

            Check.Fails<BotNotFoundError, AccountId>(noBots.AddBot(lobby, Alice, TestBots.Passive.Id));
        }

        [Test]
        public void A_Refused_AddBot_Saves_And_Publishes_Nothing()
        {
            var lobby = CreateLobby();
            Join(lobby, Bob);
            published.Clear();

            Check.Fails<NotHostError, AccountId>(service.AddBot(lobby, Bob, TestBots.Passive.Id));

            Assert.IsEmpty(published.Events);
            Assert.IsFalse(Stored(lobby).Slots[2].IsOccupied);
        }

        [Test]
        public void RemoveBot_And_ChangeBotTeam_Go_Through_The_Aggregate()
        {
            var lobby = CreateLobby();
            var bot = Check.Ok(service.AddBot(lobby, Alice, TestBots.Passive.Id));

            Check.Ok(service.ChangeBotTeam(lobby, Alice, bot, 3));
            Assert.AreEqual(3, Stored(lobby).Slots[1].TeamId);

            Check.Ok(service.RemoveBot(lobby, Alice, bot));
            Assert.IsFalse(Stored(lobby).Slots[1].IsOccupied);
            Assert.IsTrue(published.Of<BotRemoved>().Any());
        }

        [Test]
        public void A_Lobby_Of_One_Player_And_A_Bot_Starts_A_Match_With_A_Bot_Seat()
        {
            var lobby = CreateLobby();
            var bot = Check.Ok(service.AddBot(lobby, Alice, TestBots.Passive.Id));

            Check.Ok(service.StartMatch(lobby, Alice));

            var seats = published.Single<LobbyStarted>().Configuration.Seats;
            Assert.AreEqual(2, seats.Count);
            Assert.IsFalse(seats[0].IsBot);
            Assert.AreEqual(bot, seats[1].Account);
            Assert.IsTrue(seats[1].IsBot);
        }
    }
}
