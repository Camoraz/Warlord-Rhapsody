using System.Collections.Generic;
using UnityEngine;
using System;
using System.Runtime.InteropServices;

public class UIViewSystem : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private UnitInfoPanelController unitInfoPanel;

    public void ShowUnitInfo(IReadOnlyUnitState unit, Transform unitModel)
    {
        if (unitInfoPanel == null) return;

        unitInfoPanel.SetUnit(unit, unitModel);
    }

    public void HideUnitInfo()
    {
        if (unitInfoPanel == null) return;

        unitInfoPanel.SetUnit(null, null);
    }

    public void SetQueue(IReadOnlyList<IReadOnlyUnitState> queue)
    {
        unitInfoPanel.SetQueue(queue);
    }

    public void InitializeSubmitAction(Action endTurn)
    {
        unitInfoPanel.InitializeSubmitAction(endTurn);
    }

    public void InitializeLockCamera(Action<int> lockCamera)
    {
        unitInfoPanel.InitializeLockCamera(lockCamera);
    }

    public void ShowUnitAbilities()
    {
        unitInfoPanel.SetAbilityPanelVisible(true);
    }
    
    public void HideUnitAbilities()
    {
        unitInfoPanel.SetAbilityPanelVisible(false);
    }
}
