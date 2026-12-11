using UnityEngine.Scripting.APIUpdating;
using System;
using UnityEngine;

namespace WarlordRhapsody.Gameplay.Ability
{
    [MovedFrom(false, sourceNamespace: "")]
    [Serializable]
    public class SelectEnemyStep : AbilityStep, IHasRangeConstraint
    {
        public RangeDefinition range;

        string IHasRangeConstraint.OutputKey => outputKey;
        RangeDefinition IHasRangeConstraint.Range => range;

        public SelectEnemyStep()
        {
            outputKey = "targetUnit";
        }
    }
}
