using System.Collections.Generic;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Gameplay.Systems
{
    public interface IExecutableAbility
    {
        /// <summary>
        /// Decides what casting the ability would do. Pure: must not mutate <paramref name="state"/>.
        /// </summary>
        GameResult Execute(
            IReadOnlyGameState state,
            int playerId,
            int unitId,
            IReadOnlyDictionary<string, int> units,
            IReadOnlyDictionary<string, HexCoord> tiles
        );
    }
}
