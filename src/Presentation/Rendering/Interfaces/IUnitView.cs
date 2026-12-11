using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Rendering
{
    public interface IUnitView
    {
        // Movement coroutine taking the world-space path
        IEnumerator FollowPath(List<Vector3> worldPath);

        // Visual updates
        void Damage(int leftAmount, int damageAmount);
        void Initialize(UnitDefinition def);
    
        // Plays the death and removes the view. Finishes once the view is gone.
        IEnumerator Die();

        void ShowTurn();
        void HideTurn();

        // Pos getters (used for camera follow)
        Transform Transform { get; }
        GameObject GameObject { get; }
    }
}
