using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    #nullable enable

    using System.Collections.Generic;

    /// <summary>
    /// Outcome of deciding a <see cref="GameAction"/>: either it was accepted and produced
    /// <see cref="EventBeat"/>s, or it was rejected with an error.
    /// </summary>
    public abstract record GameResult
    {
        private GameResult() { }

        /// <summary>
        /// Accepted, with everything that happens at one instant: the events form a single beat.
        /// This is what almost every action wants. No events means no beats.
        /// </summary>
        public static GameResult Ok(IEnumerable<GameEvent> events) =>
            OkBeats(new EventBeat(events));

        /// <inheritdoc cref="Ok(IEnumerable{GameEvent})"/>
        public static GameResult Ok(params GameEvent[] events) =>
            OkBeats(new EventBeat(events));

        /// <summary>
        /// Accepted, with several beats that resolve one after the other. Empty beats are
        /// dropped, so a beat always has at least one event.
        /// </summary>
        public static GameResult OkBeats(IEnumerable<EventBeat> beats)
        {
            var kept = new List<EventBeat>();
            foreach (var beat in beats)
                if (!beat.IsEmpty)
                    kept.Add(beat);

            return new Accepted(ReadOnlyCopy.List(kept));
        }

        /// <inheritdoc cref="OkBeats(IEnumerable{EventBeat})"/>
        public static GameResult OkBeats(params EventBeat[] beats) =>
            OkBeats((IEnumerable<EventBeat>)beats);

        public static GameResult Fail(GameError error) =>
            new Rejected(error);

        public sealed record Accepted : GameResult
        {
            /// <summary>The resolution timeline, in order. Never contains an empty beat.</summary>
            public IReadOnlyList<EventBeat> Beats { get; }

            /// <summary>All events of all beats, in order. For code that does not care about timing.</summary>
            public IEnumerable<GameEvent> AllEvents()
            {
                foreach (var beat in Beats)
                    foreach (var e in beat.Events)
                        yield return e;
            }

            internal Accepted(IReadOnlyList<EventBeat> beats) => Beats = beats;
        }

        public sealed record Rejected : GameResult
        {
            public GameError Error { get; }

            internal Rejected(GameError error) => Error = error;
        }
    }
}
