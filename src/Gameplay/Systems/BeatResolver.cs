using System;
using System.Collections.Generic;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public static class BeatResolver
    {
        private const int MaxEventsPerBeat = 256;

        public static EventBeat Resolve(
            GameState workingState,
            EventBeat rawBeat,
            IReadOnlyList<IEventReactor> reactors)
        {
            var queue = new Queue<GameEvent>(rawBeat.Events);
            var resolvedEvents = new List<GameEvent>(rawBeat.Events.Count);
            int processedCount = 0;

            while (queue.Count > 0)
            {
                if (++processedCount > MaxEventsPerBeat)
                    throw new InvalidOperationException(
                        $"Beat resolution exceeded {MaxEventsPerBeat} events. Check for infinite reactor loops.");

                var current = queue.Dequeue();

                // Commit the event so reactors read the updated state
                resolvedEvents.Add(current);
                GameEventApplier.Apply(workingState, current);

                for (int i = 0; i < reactors.Count; i++)
                {
                    foreach (var followUp in reactors[i].React(workingState, current))
                    {
                        queue.Enqueue(followUp);
                    }
                }
            }

            return new EventBeat(resolvedEvents);
        }
    }
}