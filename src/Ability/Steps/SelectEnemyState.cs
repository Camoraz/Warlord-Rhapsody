using UnityEngine;
using System;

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