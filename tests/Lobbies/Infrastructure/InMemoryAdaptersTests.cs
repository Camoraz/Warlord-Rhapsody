using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;
using WarlordRhapsody.Lobbies.Infrastructure;

namespace WarlordRhapsody.Lobbies.Tests
{
    public class InMemoryAdaptersTests
    {
        #region Repository

        [Test]
        public void Repository_Returns_False_For_An_Unknown_Lobby()
        {
            var repository = new InMemoryLobbyRepository();

            Assert.IsFalse(repository.TryGet(LobbyId.New(), out var lobby));
            Assert.IsNull(lobby);
        }

        [Test]
        public void Repository_Returns_What_Was_Saved()
        {
            var repository = new InMemoryLobbyRepository();
            var lobby = new LobbyBuilder().Build();

            repository.Save(lobby);

            Assert.IsTrue(repository.TryGet(lobby.Id, out var loaded));
            Assert.AreSame(lobby, loaded);
        }

        [Test]
        public void Saving_Twice_Overwrites_Instead_Of_Duplicating()
        {
            var repository = new InMemoryLobbyRepository();
            var id = LobbyId.New();
            var first = new LobbyBuilder().WithId(id).Build();
            var second = new LobbyBuilder().WithId(id).Build();

            repository.Save(first);
            repository.Save(second);

            repository.TryGet(id, out var loaded);
            Assert.AreSame(second, loaded);
        }

        #endregion

        #region Publisher

        private sealed record Other(LobbyId LobbyId) : ILobbyEvent;

        [Test]
        public void Nested_Publish_Delivers_Events_In_FIFO_Order()
        {
            var bus = new LobbyEventPublisher();
            var log = new List<string>();
            var lobbyId = LobbyId.New();
            var matchId = MatchId.New();

            bus.Subscribe<PlayerJoined>(_ =>
            {
                log.Add("first:joined");
                bus.Publish(new ILobbyEvent[] { new MatchLinked(lobbyId, matchId) });
            });
            bus.Subscribe<PlayerJoined>(_ => log.Add("second:joined"));
            bus.Subscribe<MatchLinked>(_ => log.Add("second:linked"));

            bus.Publish(new ILobbyEvent[] { new PlayerJoined(lobbyId, Accounts.Alice, 0) });

            CollectionAssert.AreEqual(
                new[] { "first:joined", "second:joined", "second:linked" },
                log);
        }

        [Test]
        public void Publisher_Recovers_After_A_Handler_Throws()
        {
            var bus = new LobbyEventPublisher();
            var received = new List<LobbyClosed>();
            var id = LobbyId.New();

            bus.Subscribe<PlayerJoined>(_ => throw new System.InvalidOperationException("boom"));
            bus.Subscribe<LobbyClosed>(received.Add);

            Assert.Throws<System.InvalidOperationException>(() =>
                bus.Publish(new ILobbyEvent[] { new PlayerJoined(id, Accounts.Alice, 0) }));

            bus.Publish(new ILobbyEvent[] { new LobbyClosed(id) });

            Assert.AreEqual(1, received.Count);
        }

        [Test]
        public void Publisher_Delivers_Events_To_Subscribers_Of_That_Type_Only()
        {
            var bus = new LobbyEventPublisher();
            var joined = new List<PlayerJoined>();
            var closed = new List<LobbyClosed>();
            bus.Subscribe<PlayerJoined>(joined.Add);
            bus.Subscribe<LobbyClosed>(closed.Add);
            var id = LobbyId.New();

            bus.Publish(new ILobbyEvent[] { new PlayerJoined(id, Accounts.Alice, 0), new Other(id) });

            Assert.AreEqual(1, joined.Count);
            Assert.IsEmpty(closed);
        }

        [Test]
        public void Publisher_Calls_Handlers_In_Subscription_Order_And_Events_In_Order()
        {
            var bus = new LobbyEventPublisher();
            var log = new List<string>();
            bus.Subscribe<PlayerJoined>(e => log.Add($"first:{e.SlotIndex}"));
            bus.Subscribe<PlayerJoined>(e => log.Add($"second:{e.SlotIndex}"));
            var id = LobbyId.New();

            bus.Publish(new ILobbyEvent[]
            {
                new PlayerJoined(id, Accounts.Alice, 0),
                new PlayerJoined(id, Accounts.Bob, 1),
            });

            CollectionAssert.AreEqual(new[] { "first:0", "second:0", "first:1", "second:1" }, log);
        }

        [Test]
        public void Publishing_With_No_Subscribers_Is_A_No_Op()
        {
            var bus = new LobbyEventPublisher();

            Assert.DoesNotThrow(() => bus.Publish(new ILobbyEvent[] { new LobbyClosed(LobbyId.New()) }));
        }

        [Test]
        public void A_Handler_Can_Subscribe_While_An_Event_Is_Being_Published()
        {
            var bus = new LobbyEventPublisher();
            int late = 0;
            bus.Subscribe<LobbyClosed>(_ => bus.Subscribe<LobbyClosed>(__ => late++));

            Assert.DoesNotThrow(() => bus.Publish(new ILobbyEvent[] { new LobbyClosed(LobbyId.New()) }));
            Assert.AreEqual(0, late, "a handler added mid-publish only sees later events");
        }

        // ---- unsubscribing ----

        [Test]
        public void A_Disposed_Subscription_Stops_Receiving()
        {
            var bus = new LobbyEventPublisher();
            var received = new List<LobbyClosed>();
            var subscription = bus.Subscribe<LobbyClosed>(received.Add);
            var id = LobbyId.New();

            bus.Publish(new ILobbyEvent[] { new LobbyClosed(id) });
            subscription.Dispose();
            bus.Publish(new ILobbyEvent[] { new LobbyClosed(id) });

            Assert.AreEqual(1, received.Count);
        }

        [Test]
        public void Disposing_A_Subscription_Twice_Is_Harmless()
        {
            var bus = new LobbyEventPublisher();
            var subscription = bus.Subscribe<LobbyClosed>(_ => { });

            subscription.Dispose();

            Assert.DoesNotThrow(() => subscription.Dispose());
        }

        [Test]
        public void Disposing_One_Subscription_Leaves_The_Others_Alone()
        {
            var bus = new LobbyEventPublisher();
            var log = new List<string>();
            var first = bus.Subscribe<LobbyClosed>(_ => log.Add("first"));
            bus.Subscribe<LobbyClosed>(_ => log.Add("second"));

            first.Dispose();
            bus.Publish(new ILobbyEvent[] { new LobbyClosed(LobbyId.New()) });

            CollectionAssert.AreEqual(new[] { "second" }, log);
        }

        [Test]
        public void A_Handler_Disposed_While_Events_Are_Queued_Does_Not_See_The_Rest()
        {
            var bus = new LobbyEventPublisher();
            var seen = new List<int>();
            var id = LobbyId.New();
            System.IDisposable subscription = null;
            subscription = bus.Subscribe<PlayerJoined>(e =>
            {
                seen.Add(e.SlotIndex);
                subscription.Dispose();
            });

            bus.Publish(new ILobbyEvent[]
            {
                new PlayerJoined(id, Accounts.Alice, 0),
                new PlayerJoined(id, Accounts.Bob, 1),
            });

            CollectionAssert.AreEqual(new[] { 0 }, seen);
        }

        [Test]
        public void A_Handler_Disposed_By_An_Earlier_Handler_Is_Skipped_For_That_Same_Event()
        {
            var bus = new LobbyEventPublisher();
            var log = new List<string>();
            System.IDisposable victim = null;
            bus.Subscribe<LobbyClosed>(_ =>
            {
                log.Add("killer");
                victim.Dispose();
            });
            victim = bus.Subscribe<LobbyClosed>(_ => log.Add("victim"));

            bus.Publish(new ILobbyEvent[] { new LobbyClosed(LobbyId.New()) });

            CollectionAssert.AreEqual(new[] { "killer" }, log);
        }

        [Test]
        public void Subscribing_A_Null_Handler_Throws()
        {
            var bus = new LobbyEventPublisher();

            Assert.Throws<System.ArgumentNullException>(() => bus.Subscribe<LobbyClosed>(null));
            Assert.Throws<System.ArgumentNullException>(() => bus.SubscribeAll(null));
        }

        // ---- catch-all subscriptions ----

        [Test]
        public void SubscribeAll_Receives_Every_Event_Type_In_Order()
        {
            var bus = new LobbyEventPublisher();
            var seen = new List<System.Type>();
            bus.SubscribeAll(e => seen.Add(e.GetType()));
            var id = LobbyId.New();

            bus.Publish(new ILobbyEvent[] { new PlayerJoined(id, Accounts.Alice, 0), new Other(id), new LobbyClosed(id) });

            CollectionAssert.AreEqual(new[] { typeof(PlayerJoined), typeof(Other), typeof(LobbyClosed) }, seen);
        }

        [Test]
        public void SubscribeAll_Runs_After_The_Handlers_Of_The_Events_Own_Type()
        {
            var bus = new LobbyEventPublisher();
            var log = new List<string>();
            bus.SubscribeAll(_ => log.Add("all"));
            bus.Subscribe<LobbyClosed>(_ => log.Add("typed"));

            bus.Publish(new ILobbyEvent[] { new LobbyClosed(LobbyId.New()) });

            CollectionAssert.AreEqual(new[] { "typed", "all" }, log);
        }

        [Test]
        public void A_Disposed_SubscribeAll_Stops_Receiving()
        {
            var bus = new LobbyEventPublisher();
            int count = 0;
            var subscription = bus.SubscribeAll(_ => count++);

            bus.Publish(new ILobbyEvent[] { new LobbyClosed(LobbyId.New()) });
            subscription.Dispose();
            bus.Publish(new ILobbyEvent[] { new LobbyClosed(LobbyId.New()) });

            Assert.AreEqual(1, count);
        }

        #endregion

        #region Ids

        [Test]
        public void RandomIdSource_Produces_Distinct_Valid_Ids()
        {
            var source = new RandomIdSource();

            var lobbies = Enumerable.Range(0, 50).Select(_ => source.NewLobbyId()).Distinct().Count();
            var matches = Enumerable.Range(0, 50).Select(_ => source.NewMatchId()).Distinct().Count();

            Assert.AreEqual(50, lobbies);
            Assert.AreEqual(50, matches);
        }

        #endregion
    }
}
