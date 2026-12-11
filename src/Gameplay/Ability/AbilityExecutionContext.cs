
/// <summary>
/// Ephemeral data container for a single ability cast. Populated by steps during input
/// collection, then read by outcomes during <c>Decide</c> without mutating the <see cref="IReadOnlyGameState"/>.
/// </summary>
using System.Collections.Generic;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Ability
{
    public class AbilityExecutionContext
    {
        public IReadOnlyGameState State { get; }
        public int PlayerId { get; }
        public int CasterUnitId { get; }

        public IReadOnlyDictionary<string, int> Units => _units;
        public IReadOnlyDictionary<string, HexCoord> Tiles => _tiles;

        private readonly Dictionary<string, int> _units = new();
        private readonly Dictionary<string, HexCoord> _tiles = new();
        private readonly Dictionary<string, RangeDefinition> _rangeConstraints = new();

        // Shadow counter: Decide peeks GameState.NextEntityId without mutating state;
        // GameState advances only when UnitSpawnedEvents are applied.
        private int _nextEntityId;

        public AbilityExecutionContext(int playerId, int unitId)
        {
            PlayerId = playerId;
            CasterUnitId = unitId;
        }

        public AbilityExecutionContext(
            IReadOnlyGameState state,
            int playerId,
            int unitId,
            IReadOnlyDictionary<string, int> units,
            IReadOnlyDictionary<string, HexCoord> tiles,
            List<AbilityStep> steps)
            : this(playerId, unitId)
        {
            State = state;
            _nextEntityId = state?.NextEntityId ?? 0;

            if (units != null)
            {
                foreach (var (key, value) in units)
                    _units[key] = value;
            }

            if (tiles != null)
            {
                foreach (var (key, value) in tiles)
                    _tiles[key] = value;
            }

            if (steps != null)
            {
                foreach (var step in steps)
                {
                    if (step is IHasRangeConstraint rangedStep)
                        _rangeConstraints[rangedStep.OutputKey] = rangedStep.Range;
                }
            }
        }

        public void SetUnit(string key, int value) => _units[key] = value;
        public void SetTile(string key, HexCoord value) => _tiles[key] = value;

        // Client-supplied keys: missing entries indicate a malformed action -> reject, never throw.
        public bool TryGetUnit(string key, out int unitId) => _units.TryGetValue(key, out unitId);
        public bool TryGetTile(string key, out HexCoord tile) => _tiles.TryGetValue(key, out tile);

        // Definition-guaranteed keys: missing entries indicate a misconfigured ability asset -> throw.
        public int GetUnit(string key) =>
            _units.TryGetValue(key, out var val)
                ? val
                : throw new KeyNotFoundException($"Unit key '{key}' not found in AbilityExecutionContext.");

        public HexCoord GetTile(string key) =>
            _tiles.TryGetValue(key, out var val)
                ? val
                : throw new KeyNotFoundException($"Tile key '{key}' not found in AbilityExecutionContext.");

        public RangeDefinition GetRangeConstraint(string outputKey) =>
            _rangeConstraints.TryGetValue(outputKey, out var range)
                ? range
                : throw new KeyNotFoundException(
                    $"No step defines a range for '{outputKey}'. Known keys: {string.Join(", ", _rangeConstraints.Keys)}");

        public int AllocateEntityId() => _nextEntityId++;
    }
}
