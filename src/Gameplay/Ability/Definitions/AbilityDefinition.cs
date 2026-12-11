using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Gameplay.Ability
{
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
        /// The first outcome that rejects the cast rejects all of it. Otherwise the outcomes
        /// resolve side by side: beat N of the cast holds beat N of every outcome. An outcome
        /// that returns a single beat (the usual case) therefore happens at the same instant as
        /// the others, so an ability that hits several targets resolves them all in one beat.
        /// </summary>
        public GameResult Execute(
            IReadOnlyGameState state, int playerId, int unitId,
            IReadOnlyDictionary<string, int> units,
            IReadOnlyDictionary<string, HexCoord> tiles)
        {
            var runtime = new AbilityExecutionContext(state, playerId, unitId, units, tiles, Steps);
            var beats = new List<List<GameEvent>>();

            foreach (var outcome in Outcomes)
            {
                switch (outcome.Resolve(runtime))
                {
                    case GameResult.Rejected rejected:
                        return rejected;

                    case GameResult.Accepted accepted:
                        for (int i = 0; i < accepted.Beats.Count; i++)
                        {
                            if (i == beats.Count)
                                beats.Add(new List<GameEvent>());
                            beats[i].AddRange(accepted.Beats[i].Events);
                        }
                        break;
                }
            }

            return GameResult.OkBeats(beats.Select(events => new EventBeat(events)));
        }
    }
}
