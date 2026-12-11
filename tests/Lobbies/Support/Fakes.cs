using System;
using System.Collections.Generic;
using System.Linq;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Application;
using WarlordRhapsody.Lobbies.Domain;

namespace WarlordRhapsody.Lobbies.Tests
{
    /// <summary>Deterministic ids and seeds: 1, 2, 3... so tests can assert exact values.</summary>
    public sealed class SequentialIdSource : IIdSource
    {
        private int counter;
        private int seed = 1000;
        private int botCounter;

        public LobbyId LastLobbyId { get; private set; }
        public MatchId LastMatchId { get; private set; }
        public int LastSeed { get; private set; }
        public AccountId LastBotAccount { get; private set; }

        public LobbyId NewLobbyId() => LastLobbyId = new LobbyId(NextGuid());
        public MatchId NewMatchId() => LastMatchId = new MatchId(NextGuid());
        public int NewSeed() => LastSeed = ++seed;
        public AccountId NewBotAccount() => LastBotAccount = new AccountId($"bot:{++botCounter}");

        private Guid NextGuid() => new Guid(++counter, 0, 0, new byte[8]);
    }

    /// <summary>
    /// Records every published event. Optionally forwards to a real publisher so integration tests
    /// can have both a recording and subscribers (a fake "Matches" context, for instance).
    /// </summary>
    public sealed class RecordingPublisher : ILobbyEventPublisher
    {
        private readonly ILobbyEventPublisher inner;

        public RecordingPublisher(ILobbyEventPublisher inner = null) => this.inner = inner;

        public List<ILobbyEvent> Events { get; } = new List<ILobbyEvent>();
        public int PublishCalls { get; private set; }

        /// <summary>Runs when Publish is called, before forwarding. Use it to assert ordering ("saved first").</summary>
        public Action<IReadOnlyList<ILobbyEvent>> OnPublish { get; set; }

        public void Publish(IReadOnlyList<ILobbyEvent> events)
        {
            PublishCalls++;
            OnPublish?.Invoke(events);
            Events.AddRange(events);
            inner?.Publish(events);
        }

        public IEnumerable<T> Of<T>() where T : ILobbyEvent => Events.OfType<T>();
        public T Single<T>() where T : ILobbyEvent => Events.OfType<T>().Single();
        public void Clear() => Events.Clear();
    }

    public sealed class FakeSavedMatchCatalog : ISavedMatchCatalog
    {
        private readonly Dictionary<MatchId, SavedMatchInfo> saved = new Dictionary<MatchId, SavedMatchInfo>();

        public FakeSavedMatchCatalog Add(SavedMatchInfo info)
        {
            saved[info.MatchId] = info;
            return this;
        }

        public bool TryGet(MatchId id, out SavedMatchInfo info) => saved.TryGetValue(id, out info);
    }
}
