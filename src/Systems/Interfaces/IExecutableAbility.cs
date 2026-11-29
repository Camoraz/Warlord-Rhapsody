using System.Collections.Generic;

public interface IExecutableAbility
{
    /// <summary>
    /// Decides what casting the ability would do. Pure: must not mutate <paramref name="state"/>.
    /// </summary>
    GameResult Execute(
        GameState state,
        int playerId,
        int unitId,
        IReadOnlyDictionary<string, int> units,
        IReadOnlyDictionary<string, HexCoord> tiles
    );
}
