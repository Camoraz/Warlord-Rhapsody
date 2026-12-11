using System;
using System.Collections.Generic;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    /// <summary>
    /// A batch of events that occur at the exact same instant (e.g., all hits and deaths
    /// from one AoE blast). The order of events inside a beat is only the order they are
    /// applied in; it carries no meaning for the rules. Victory conditions are evaluated at
    /// beat boundaries, never between the events of one beat, and presentation plays the
    /// events of a beat together and waits for all of them before starting the next beat.
    ///
    /// Immutable, like the events it holds.
    /// </summary>
    public sealed class EventBeat
    {
        public IReadOnlyList<GameEvent> Events { get; }

        public bool IsEmpty => Events.Count == 0;

        public EventBeat(IEnumerable<GameEvent> events)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            Events = ReadOnlyCopy.List(events);
        }

        /// <summary>A beat made of the given events.</summary>
        public static EventBeat Of(params GameEvent[] events) => new EventBeat(events);

        public EventBeat WithAppended(GameEvent extra)
        {
            var next = new List<GameEvent>(Events.Count + 1);
            next.AddRange(Events);
            next.Add(extra);
            return new EventBeat(next);
        }
    }
}
