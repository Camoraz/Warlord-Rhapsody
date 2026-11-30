using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "NewAbility", menuName = "Game/Ability Definition")]
public class AbilityDefinition : ScriptableObject, IExecutableAbility
{
    [Header("Identity")]
    public string NameId;
    public Sprite Icon;
    public int StaminaCost;

    [Header("Behavior")]

    [SerializeReference, SubclassSelector]
    public List<AbilityStep> Steps;

    [SerializeReference, SubclassSelector]
    public List<AbilityOutcome> Outcomes;

    /// <summary>
    /// Decides the cast. Pure: nothing here mutates <paramref name="state"/>.
    /// The first outcome that rejects the cast rejects all of it; otherwise the events of every
    /// outcome are returned in order.
    /// </summary>
    public GameResult Execute(
        IReadOnlyGameState state, int playerId, int unitId,
        IReadOnlyDictionary<string, int> units,
        IReadOnlyDictionary<string, HexCoord> tiles)
    {
        var runtime = new AbilityExecutionContext(state, playerId, unitId, units, tiles, Steps);
        var events = new List<GameEvent>();

        foreach (var outcome in Outcomes)
        {
            switch (outcome.Resolve(runtime))
            {
                case GameResult.Rejected rejected:
                    return rejected;

                case GameResult.Accepted accepted:
                    events.AddRange(accepted.Events);
                    break;
            }
        }

        return GameResult.Ok(events);
    }
}
