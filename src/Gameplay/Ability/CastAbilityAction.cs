using System.Collections.Generic;
using System;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Gameplay.Ability
{
    public sealed record CastAbilityAction : UnitAction
    {
        public string AbilityId { get; }
        public IReadOnlyDictionary<string, int> Units { get; }
        public IReadOnlyDictionary<string, HexCoord> Tiles { get; }

        public CastAbilityAction(
            int playerId,
            int unitId,
            string abilityId,
            IReadOnlyDictionary<string, int> units,
            IReadOnlyDictionary<string, HexCoord> tiles)
            : base(playerId, unitId)
        {
            AbilityId = abilityId;

            // Defensive readonly copies.
            // An action must not change once it has been created.
            Units = units != null
                ? ReadOnlyCopy.Dictionary(units)
                : ReadOnlyCopy.Dictionary(new Dictionary<string, int>());
            Tiles = tiles != null
                ? ReadOnlyCopy.Dictionary(tiles)
                : ReadOnlyCopy.Dictionary(new Dictionary<string, HexCoord>());
        }

        public override GameResult Execute(IReadOnlyGameState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state), "State is null");
            }

            AbilityDefinition ability = AbilityDB.Get(AbilityId);

            if (ability == null)
            {
                return GameResult.Fail(new AbilityNotFoundError(AbilityId));
            }

            return ability.Execute(state, PlayerId, UnitId, Units, Tiles);
        }
    }
}
