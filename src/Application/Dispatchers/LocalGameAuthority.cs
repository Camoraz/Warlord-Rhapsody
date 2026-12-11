/**
/// <summary>
/// The imperative shell around the pure game rules: it owns the authoritative state, asks
/// <see cref="GameSystem.Decide"/> what an action would do, applies the resulting events to the
/// state, and tells the listeners.
/// </summary>
using System.Collections.Generic;
using System;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Application
{
    public class LocalGameAuthority : IGameAuthority
    {
        private readonly GameState state;

        private readonly Dictionary<int, IGameEventSink> listeners = new();

        public LocalGameAuthority(GameState initialState)
        {
            state = initialState;
        }

        public void RegisterListener(int playerId, IGameEventSink listener)
        {
            if (!state.HasPlayer(playerId))
                throw new InvalidOperationException($"Unknown player {playerId}");

            listeners[playerId] = listener;
        }

        public void SubmitAction(GameAction action)
        {
            switch (GameSystem.Decide(state, action))
            {
                case GameResult.Rejected rejected:
                    // Nothing happened, so nothing is applied: only the submitter hears about it.
                    if (listeners.TryGetValue(action.PlayerId, out var submitter))
                        submitter.OnActionRejected(rejected.Error);
                    break;

                case GameResult.Accepted accepted:
                    // Apply events (transform own state)
                    foreach (var e in accepted.Events)
                    {
                        GameEventApplier.Apply(state, e);
                    }

                    Dispatch(accepted.Events);
                    break;
            }
        }

        private void Dispatch(IReadOnlyList<GameEvent> events)
        {
            foreach (var (playerId, listener) in listeners)
            {
                var filtered = FilterEventsForPlayer(playerId, events);

                if (filtered.Count > 0)
                {
                    listener.OnEvents(filtered);
                }
            }
        }

        private IReadOnlyList<GameEvent> FilterEventsForPlayer(int playerId, IReadOnlyList<GameEvent> events)
        {
            // return everything for now
            return events;
        }
    }
}

**/