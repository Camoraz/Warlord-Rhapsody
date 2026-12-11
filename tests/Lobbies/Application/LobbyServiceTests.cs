using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Application;
using WarlordRhapsody.Lobbies.Domain;
using static WarlordRhapsody.Lobbies.Tests.Accounts;

namespace WarlordRhapsody.Lobbies.Tests
{
    /// <summary>
    /// The service has no rules of its own: these tests check the plumbing. Load, call, then (only
    /// on success) save and publish; and the errors that only exist at this layer.
    /// </summary>
    public class LobbyServiceTests : LobbyServiceFixture
    {
        #region Creation

        [Test]
        public void CreateLobby_Saves_The_Lobby_And_Returns_Its_Id()
        {
            var id = CreateLobby();

            Assert.AreEqual(ids.LastLobbyId, id);
            Assert.AreEqual(Alice, Stored(id).Host);
        }

        [Test]
        public void CreateLobby_Publishes_The_Creation_Events()
        {
            CreateLobby();

            Assert.AreEqual(new[] { typeof(LobbyCreated), typeof(PlayerJoined) },
                published.Events.Select(e => e.GetType()).ToArray());
        }

        [Test]
        public void CreateLobby_Saves_Before_It_Publishes()
        {
            bool savedWhenPublished = false;
            published.OnPublish = events => savedWhenPublished = repository.TryGet(ids.LastLobbyId, out var stored);

            CreateLobby();

            Assert.IsTrue(savedWhenPublished, "Subscribers must be able to load the lobby they were told about");
        }

        [Test]
        public void CreateLobby_With_An_Unknown_Mode_Is_Refused_And_Leaves_No_Trace()
        {
            var settings = new LobbySettings(new ModeId("nope"), TestModes.Map, 4);

            var error = Check.Fails<ModeNotFoundError, LobbyId>(service.CreateLobby(Alice, "Alice", settings));

            Assert.AreEqual(new ModeId("nope"), error.ModeId);
            Assert.IsFalse(repository.TryGet(ids.LastLobbyId ?? LobbyId.New(), out _));
            Assert.IsEmpty(published.Events);
        }

        [Test]
        public void CreateLobby_Propagates_Domain_Refusals()
        {
            var settings = TestModes.SettingsFor(TestModes.Skirmish, maxPlayers: 99);

            Check.Fails<InvalidSettingsError, LobbyId>(service.CreateLobby(Alice, "Alice", settings));

            Assert.IsEmpty(published.Events);
        }

        [Test]
        public void CreateResumeLobby_With_An_Unknown_Saved_Match_Is_Refused()
        {
            var missing = MatchId.New();

            var error = Check.Fails<SavedMatchNotFoundError, LobbyId>(service.CreateResumeLobby(Alice, "Alice", missing));

            Assert.AreEqual(missing, error.MatchId);
        }

        [Test]
        public void CreateResumeLobby_Builds_The_Lobby_From_The_Saved_Match()
        {
            var saved = TestSaved.AliceVsBob();
            savedMatches.Add(saved);

            var id = Check.Ok(service.CreateResumeLobby(Alice, "Alice", saved.MatchId));

            Assert.IsTrue(Stored(id).IsResume);
            Assert.AreEqual(saved.MatchId, Stored(id).Resume.MatchId);
        }

        [Test]
        public void CreateResumeLobby_Propagates_Domain_Refusals()
        {
            var saved = TestSaved.AliceVsBob();
            savedMatches.Add(saved);

            Check.Fails<NotReservedForResumeError, LobbyId>(service.CreateResumeLobby(Cara, "Cara", saved.MatchId));
        }

        #endregion

        #region Load / save / publish plumbing

        [Test]
        public void Every_Use_Case_Reports_A_Missing_Lobby()
        {
            var missing = LobbyId.New();
            var calls = new Dictionary<string, Func<Result>>
            {
                ["Join"] = () => service.Join(missing, Bob, "Bob"),
                ["Leave"] = () => service.Leave(missing, Bob),
                ["Kick"] = () => service.Kick(missing, Alice, Bob),
                ["SetReady"] = () => service.SetReady(missing, Bob, true),
                ["ChangeTeam"] = () => service.ChangeTeam(missing, Bob, 1),
                ["ChangeSettings"] = () => service.ChangeSettings(missing, Alice, TestModes.SettingsFor(TestModes.Skirmish)),
                ["StartMatch"] = () => service.StartMatch(missing, Alice),
                ["OnMatchCreated"] = () => service.OnMatchCreated(missing, MatchId.New()),
                ["OnMatchStartFailed"] = () => service.OnMatchStartFailed(missing),
                ["OnMatchEnded"] = () => service.OnMatchEnded(missing, MatchId.New()),
            };

            foreach (var call in calls)
            {
                var error = Check.Fails<LobbyNotFoundError>(call.Value());
                Assert.AreEqual(missing, error.LobbyId, call.Key);
            }
            Assert.IsEmpty(published.Events);
        }

        [Test]
        public void A_Successful_Use_Case_Publishes_Its_Events()
        {
            var id = CreateLobby();
            published.Clear();

            Check.Ok(service.Join(id, Bob, "Bob"));

            Assert.AreEqual(Bob, published.Single<PlayerJoined>().Account);
        }

        [Test]
        public void A_Refused_Use_Case_Publishes_Nothing_And_Saves_Nothing()
        {
            var id = CreateLobby();
            Join(id, Bob);
            published.Clear();
            int callsBefore = published.PublishCalls;

            Check.Fails<AlreadySeatedError>(service.Join(id, Bob, "Bob"));

            Assert.IsEmpty(published.Events);
            Assert.AreEqual(callsBefore, published.PublishCalls);
            Assert.AreEqual(2, Stored(id).Slots.Count(s => s.IsOccupied));
        }

        [Test]
        public void Events_Are_Published_Once_Not_Re_Published_By_Later_Calls()
        {
            var id = CreateLobby();
            Join(id, Bob);
            published.Clear();

            Check.Ok(service.SetReady(id, Bob, true));

            Assert.AreEqual(1, published.Events.Count);
            Assert.IsInstanceOf<ReadyChanged>(published.Events[0]);
        }

        [Test]
        public void Domain_Refusals_Come_Back_Unchanged()
        {
            var id = CreateLobby();
            Join(id, Bob);

            Check.Fails<NotHostError>(service.Kick(id, Bob, Alice));
            Check.Fails<CannotKickHostError>(service.Kick(id, Alice, Alice));
        }

        #endregion

        #region Mode lookups

        [Test]
        public void ChangeSettings_Validates_Against_The_New_Mode()
        {
            var id = CreateLobby(TestModes.Skirmish);

            Check.Ok(service.ChangeSettings(id, Alice, TestModes.SettingsFor(TestModes.Coop, 3)));

            Assert.AreEqual(TestModes.Coop.Id, Stored(id).Settings.ModeId);
        }

        [Test]
        public void ChangeSettings_To_An_Unknown_Mode_Is_Refused_And_Keeps_The_Old_Settings()
        {
            var id = CreateLobby();
            var before = Stored(id).Settings;
            published.Clear();

            Check.Fails<ModeNotFoundError>(service.ChangeSettings(id, Alice,
                new LobbySettings(new ModeId("nope"), TestModes.Map, 4)));

            Assert.AreEqual(before, Stored(id).Settings);
            Assert.IsEmpty(published.Events);
        }

        [Test]
        public void ChangeTeam_Uses_The_Lobbys_Current_Mode()
        {
            var duel = CreateLobby(TestModes.Duel);
            Join(duel, Bob);
            var skirmish = CreateLobby(TestModes.Skirmish);
            Join(skirmish, Bob);

            Check.Fails<TeamsLockedError>(service.ChangeTeam(duel, Bob, 0));
            Check.Ok(service.ChangeTeam(skirmish, Bob, 0));
        }

        [Test]
        public void Operations_That_Need_The_Mode_Fail_If_The_Lobbys_Mode_Disappeared()
        {
            var id = CreateLobby(TestModes.Skirmish);
            Join(id, Bob);
            var withoutSkirmish = BuildService(new Dictionary<ModeId, ModeDescriptor>
            {
                [TestModes.Duel.Id] = TestModes.Duel,
            });

            Check.Fails<ModeNotFoundError>(withoutSkirmish.ChangeTeam(id, Bob, 0));
            Check.Fails<ModeNotFoundError>(withoutSkirmish.StartMatch(id, Alice));
        }

        #endregion

        #region Starting and match callbacks

        [Test]
        public void StartMatch_Takes_The_Match_Id_And_Seed_From_The_Id_Source()
        {
            var id = CreateLobby();
            Join(id, Bob);
            Ready(id, Bob);

            Check.Ok(service.StartMatch(id, Alice));

            var config = published.Single<LobbyStarted>().Configuration;
            Assert.AreEqual(ids.LastMatchId, config.MatchId);
            Assert.AreEqual(ids.LastSeed, config.Seed);
            Assert.AreEqual(LobbyStatus.Starting, Stored(id).Status);
        }

        [Test]
        public void StartMatch_Refusal_Does_Not_Consume_State()
        {
            var id = CreateLobby(); // alone: too few players
            published.Clear();

            Check.Fails<TooFewPlayersError>(service.StartMatch(id, Alice));

            Assert.AreEqual(LobbyStatus.Open, Stored(id).Status);
            Assert.IsEmpty(published.Events);
        }

        [Test]
        public void Match_Callbacks_Drive_The_Lobby_Through_Its_Lifecycle()
        {
            var id = CreateLobby();
            Join(id, Bob);
            Ready(id, Bob);
            service.StartMatch(id, Alice);
            var match = ids.LastMatchId;

            Check.Ok(service.OnMatchCreated(id, match));
            Assert.AreEqual(LobbyStatus.InMatch, Stored(id).Status);

            Check.Ok(service.OnMatchEnded(id, match));
            Assert.AreEqual(LobbyStatus.Open, Stored(id).Status);
        }

        [Test]
        public void OnMatchStartFailed_Reopens_The_Lobby()
        {
            var id = CreateLobby();
            Join(id, Bob);
            Ready(id, Bob);
            service.StartMatch(id, Alice);

            Check.Ok(service.OnMatchStartFailed(id));

            Assert.AreEqual(LobbyStatus.Open, Stored(id).Status);
            Assert.IsNotEmpty(published.Of<LobbyReopened>());
        }

        [Test]
        public void Callbacks_Out_Of_Order_Are_Refused()
        {
            var id = CreateLobby();

            Check.Fails<UnexpectedMatchStateError>(service.OnMatchCreated(id, MatchId.New()));
            Check.Fails<UnexpectedMatchStateError>(service.OnMatchStartFailed(id));
            Check.Fails<UnexpectedMatchStateError>(service.OnMatchEnded(id, MatchId.New()));
        }

        #endregion
    }
}
