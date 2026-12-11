using System;
using System.Collections.Generic;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    /// <summary>
    /// Turns lethal damage into <see cref="UnitDiedEvent"/>s. Stateful per action resolution
    /// so multiple lethal hits queued in the same beat only emit one death event per unit.
    /// </summary>
    public sealed class DeathSystem : IEventReactor
    {
        private readonly HashSet<int> _emittedDeaths = new();

        public IReadOnlyList<GameEvent> React(IReadOnlyGameState state, GameEvent appliedEvent)
        {
            if (appliedEvent is not UnitDamagedEvent damage)
                return Array.Empty<GameEvent>();

            if (_emittedDeaths.Contains(damage.TargetUnitId))
                return Array.Empty<GameEvent>();

            if (!state.TryGetEntity<IReadOnlyUnitState>(damage.TargetUnitId, out var target) || target.Health > 0)
                return Array.Empty<GameEvent>();

            _emittedDeaths.Add(target.Id);
            return new GameEvent[]
            {
                new UnitDiedEvent(target.Id, target.OwnerId, target.Position, damage.SourceUnitId)
            };
        }
    }
}
