using System.Collections.Generic;
using UnityEngine;

namespace WarlordRhapsody.Gameplay.Ability
{
    public static class AbilityDB
    {
        private static Dictionary<string, AbilityDefinition> lookup;

        public static void Init()
        {
            lookup = new Dictionary<string, AbilityDefinition>();

            var abilities = Resources.LoadAll<AbilityDefinition>("Abilities");

            foreach (var ability in abilities)
            {
                if (lookup.ContainsKey(ability.NameId))
                {
                    Debug.LogError($"Duplicate Ability ID: {ability.NameId}");
                    continue;
                }

                lookup[ability.NameId] = ability;
            }

            Debug.Log($"Loaded {abilities.Length} abilities.");
        }

        public static AbilityDefinition Get(string id)
        {
            if (lookup == null)
                Init();

            if (!lookup.TryGetValue(id, out var ability))
            {
                Debug.LogError($"Ability not found: {id}");
                return null;
            }

            return ability;
        }
    }
}
