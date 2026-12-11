using System;
using System.Collections.Generic;
using WarlordRhapsody.Matches.Domain;
using WarlordRhapsody.Application;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Matches.Application
{
    /// <summary>
    /// The <see cref="IGameAuthority"/> of every match, real or sandbox. It is the imperative shell
    /// around a <see cref="MatchSession"/>: the session owns the state, applies and records the
    /// beats and decides the end of the match; this class only forwards actions and tells the
    /// listeners. Clients, input and presentation talk to <see cref="IGameAuthority"/> only.
    /// </summary>
    public sealed class MatchAuthority : IGameAuthority
    {
        private readonly MatchSession session;
        private readonly Dictionary<int, IGameEventSink> listeners = new Dictionary<int, IGameEventSink>();

        public MatchAuthority(MatchSession session)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
        }

        public void RegisterListener(int playerId, IGameEventSink listener)
        {
            if (!session.TryGetAccount(playerId, out _))
                throw new InvalidOperationException($"Unknown player {playerId}");

            listeners[playerId] = listener;
        }

        public void SubmitAction(GameAction action)
        {
            switch (session.Handle(action))
            {
                case GameResult.Rejected rejected:
                    // Nothing happened: only the submitter hears about it.
                    if (listeners.TryGetValue(action.PlayerId, out var submitter))
                        submitter.OnActionRejected(rejected.Error);
                    break;

                case GameResult.Accepted accepted:
                    Dispatch(accepted.Beats);
                    break;
            }
        }

        private void Dispatch(IReadOnlyList<EventBeat> beats)
        {
            foreach (var pair in listeners)
            {
                var filtered = FilterBeatsForPlayer(pair.Key, beats);
                if (filtered.Count > 0)
                    pair.Value.OnBeats(filtered);
            }
        }

        private static IReadOnlyList<EventBeat> FilterBeatsForPlayer(int playerId, IReadOnlyList<EventBeat> beats)
        {
            // Hook for fog of war; everything is visible for now. A filter must keep the beat
            // boundaries and drop beats that end up empty.
            return beats;
        }
    }
}
