using System;

namespace WarlordRhapsody.Gameplay.Ability
{
    [Serializable]
    public struct AttackDefinition
    {
        public int BaseDamage;
        public float PenetrationCoefficient;

        public AttackDefinition(int baseDamage, float penetrationCoefficient)
        {
            BaseDamage = baseDamage;
            PenetrationCoefficient = penetrationCoefficient;
        }
    }
}
