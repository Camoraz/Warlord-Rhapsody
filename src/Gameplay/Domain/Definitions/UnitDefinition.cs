using System.Collections.Generic;
using UnityEngine;

namespace WarlordRhapsody.Gameplay.Domain
{
    public enum UnitClass
    {
        Infantry,
        Ranged,
        Skirmisher
    }

    [CreateAssetMenu(menuName = "Game/Unit Definition", fileName = "NewUnit")]
    public class UnitDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string id; // unit name identifier
    
        [TextArea]
        public string description;
    
        public UnitClass unitClass;

        [Header("Stats")]
        public int armor;
        public int totalHealth;
        public int totalStamina;
        [Tooltip("Stamina recovered at the start of this unit's turn, capped at totalStamina.")]
        public int staminaRecovery;
        [Tooltip("Stamina per tile moved, added to the terrain's cost.")]
        public int moveCost;
        public int moveCap;
        public int speed;

        [Header("Abilities")]
        // contains IDs for AbilityDefinition
        public List<string> abilities;

        [Header("Presentation")]
        public GameObject prefab;
        public Sprite icon;
        public float walkSpeed = 1f;
    }
}
