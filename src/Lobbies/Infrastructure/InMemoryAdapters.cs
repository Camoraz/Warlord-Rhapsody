using System;
using System.Collections.Generic;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Application;
using WarlordRhapsody.Lobbies.Domain;

namespace WarlordRhapsody.Lobbies.Infrastructure
{
    // In-process adapters for local play and tests. A networked build replaces them (a database
    // repository, a message-bus publisher) without touching Domain or Application.

    public sealed class InMemoryLobbyRepository : ILobbyRepository
    {
        private readonly Dictionary<LobbyId, Lobby> store = new();

        public bool TryGet(LobbyId id, out Lobby lobby) => store.TryGetValue(id, out lobby);

        public void Save(Lobby lobby) => store[lobby.Id] = lobby;
    }

    public sealed class RandomIdSource : IIdSource
    {
        private readonly Random random = new();

        public LobbyId NewLobbyId() => LobbyId.New();
        public MatchId NewMatchId() => MatchId.New();
        public int NewSeed() => random.Next();
        public AccountId NewBotAccount() => new AccountId("bot:" + Guid.NewGuid().ToString("N"));
    }
    
    /// <summary>
    /// Synchronous publisher: handlers run inside Publish, after the lobby has been saved, so a
    /// handler may safely call back into <see cref="LobbyService"/>.
    ///
    /// Every subscription returns an <see cref="IDisposable"/>. Whoever subscribes owns that handle
    /// and must dispose it when its own lifetime ends (a session runtime, a scene flow, a bridge);
    /// a publisher that outlives its subscribers would otherwise keep calling dead handlers.
    /// A disposed handler is never called again, not even for events that were already queued or
    /// for the event being delivered right now.
    /// </summary>
    public sealed class LobbyEventPublisher : ILobbyEventPublisher
    {
        private readonly Queue<ILobbyEvent> _eventQueue = new();
        private bool _isDispatching;

        private readonly Dictionary<Type, List<Subscription>> handlers = new();
        private readonly List<Subscription> catchAll = new();

        /// <summary>Calls <paramref name="handler"/> for every published event of exactly type <typeparamref name="T"/>.</summary>
        public IDisposable Subscribe<T>(Action<T> handler) where T : ILobbyEvent
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            if (!handlers.TryGetValue(typeof(T), out var list))
                handlers[typeof(T)] = list = new List<Subscription>();

            var subscription = new Subscription(e => handler((T)e), list);
            list.Add(subscription);
            return subscription;
        }

        /// <summary>
        /// Calls <paramref name="handler"/> for every published event, whatever its type. For
        /// relays (server bus to client bus, bus to network). For each event, the handlers
        /// subscribed to its exact type run first, then the catch-all ones.
        /// </summary>
        public IDisposable SubscribeAll(Action<ILobbyEvent> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            var subscription = new Subscription(handler, catchAll);
            catchAll.Add(subscription);
            return subscription;
        }

        public void Publish(IReadOnlyList<ILobbyEvent> events)
        {
            foreach (var e in events)
                _eventQueue.Enqueue(e);

            if (_isDispatching)
                return;

            _isDispatching = true;
            try
            {
                while (_eventQueue.Count > 0)
                    Deliver(_eventQueue.Dequeue());
            }
            finally
            {
                _isDispatching = false;
            }
        }

        private void Deliver(ILobbyEvent e)
        {
            // Snapshots: handlers may subscribe or unsubscribe while we iterate. A handler added
            // now only sees later events; a handler removed now is skipped (see Subscription.Invoke).
            if (handlers.TryGetValue(e.GetType(), out var list))
                foreach (var subscription in list.ToArray())
                    subscription.Invoke(e);

            if (catchAll.Count > 0)
                foreach (var subscription in catchAll.ToArray())
                    subscription.Invoke(e);
        }

        private sealed class Subscription : IDisposable
        {
            private readonly Action<ILobbyEvent> callback;
            private readonly List<Subscription> owner;
            private bool active = true;

            public Subscription(Action<ILobbyEvent> callback, List<Subscription> owner)
            {
                this.callback = callback;
                this.owner = owner;
            }

            public void Invoke(ILobbyEvent e)
            {
                if (active)
                    callback(e);
            }

            public void Dispose()
            {
                if (!active)
                    return;

                active = false;
                owner.Remove(this);
            }
        }
    }
}
