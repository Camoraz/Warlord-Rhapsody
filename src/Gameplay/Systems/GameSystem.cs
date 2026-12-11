using System.Collections.Generic;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public static class GameSystem
    {
        /// <summary>
        /// Decides what an action would do to the current state. Pure: it reads <paramref name="state"/>
        /// but never mutates it. Accepted results carry the events to apply (see
        /// <see cref="GameEventApplier"/>); rejected results carry the reason.
        /// </summary>
        public static GameResult Decide(IReadOnlyGameState state, GameAction action)
        {
            if (ActionValidator.Validate(state, action) is { } error)
                return GameResult.Fail(error);

            var rawResult = action.Execute(state);
            if (rawResult is not GameResult.Accepted accepted)
                return rawResult;

            GameState workingState = GameState.From(state);
            IReadOnlyList<IEventReactor> reactors = CreateReactors();
            List<EventBeat> resolvedBeats = new(accepted.Beats.Count);

            foreach (EventBeat rawBeat in accepted.Beats)
            {
                resolvedBeats.Add(BeatResolver.Resolve(workingState, rawBeat, reactors));
            }

            return GameResult.OkBeats(resolvedBeats);
        }

        private static IReadOnlyList<IEventReactor> CreateReactors() => new IEventReactor[]
        {
            new DeathSystem(),
        };
    }
}
