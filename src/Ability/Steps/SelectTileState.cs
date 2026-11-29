using System;
using UnityEngine;

[Serializable]
public class SelectTileStep : AbilityStep, IHasRangeConstraint
{
    public RangeDefinition range;

    string IHasRangeConstraint.OutputKey => outputKey;
    RangeDefinition IHasRangeConstraint.Range => range;

    public SelectTileStep()
    {
        outputKey = "targetTile";
    }
}