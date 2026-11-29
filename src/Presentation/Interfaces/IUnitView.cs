using System.Collections.Generic;
using UnityEngine;
using System.Collections;

public interface IUnitView
{
    // Movement coroutine taking the world-space path
    IEnumerator FollowPath(List<Vector3> worldPath);

    // Visual updates
    void Damage(int leftAmount, int damageAmount);
    void Initialize(UnitDefinition def);
    
    void ShowTurn();
    void HideTurn();

    // Pos getters (used for camera follow)
    Transform Transform { get; }
    GameObject GameObject { get; }
}