using System.Collections.Generic;
using UnityEngine;

namespace WarlordRhapsody.Gameplay.Domain
{
    public static class UnitDB
    {
        private static Dictionary<string, UnitDefinition> lookup;

        public static void Init()
        {
            lookup = new Dictionary<string, UnitDefinition>();

            var units = Resources.LoadAll<UnitDefinition>("Units");

            foreach (var unit in units)
            {
                if (lookup.ContainsKey(unit.id))
                {
                    Debug.LogError($"Duplicate Unit ID: {unit.id}");
                    continue;
                }

                lookup[unit.id] = unit;
            }

            Debug.Log($"Loaded {units.Length} units");
        }

        /// <summary>
        /// Silent lookup, meant for validation: a miss is an expected outcome (e.g. an invalid
        /// action), not an error worth logging.
        /// </summary>
        public static bool TryGet(string id, out UnitDefinition unit)
        {
            if (lookup == null)
                Init();

            if (string.IsNullOrEmpty(id))
            {
                unit = null;
                return false;
            }

            return lookup.TryGetValue(id, out unit);
        }

        /// <summary>
        /// Lookup for ids that are expected to exist. Logs and returns null on a miss.
        /// </summary>
        public static UnitDefinition Get(string id)
        {
            if (!TryGet(id, out var unit))
            {
                Debug.LogError($"Unit not found: {id}");
                return null;
            }

            return unit;
        }

        // for populating during testing
        public static void Register(string id, UnitDefinition definition)
        {
            lookup ??= new Dictionary<string, UnitDefinition>();

            lookup[id] = definition;
        }

        /// <summary>
        /// Clears the lookup dictionary so it re-initializes on the next access.
        /// </summary>
        public static void Reset()
        {
            lookup = null;
        }
    }
}
