using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;
using WarlordRhapsody.Presentation.Input;
using WarlordRhapsody.Presentation.UI;

namespace WarlordRhapsody.Presentation.Rendering
{
    #nullable enable
    using System.Collections.Generic;
    using UnityEngine;

    public class LocalInputPresenter : MonoBehaviour, ILocalView
    {
        [SerializeField] private GridRendererBase gridRenderer = null!;
        [SerializeField] private UIViewSystem UISystem = null!;
        [SerializeField] private UnitViewSystem unitSystem = null!;
        [SerializeField] private CameraController cameraController = null!;
    
        public HexCoord? CurrentHover { get; private set; }
        private readonly HashSet<HexCoord> selectedCoords = new();
    
        // Presentation layer holds the active range provider
        private IGridRangeProvider? currentRangeProvider;

        void Start()
        {
            UISystem.InitializeLockCamera(id => LockCameraUnit(id));
        }

        public void SetHoverTile(HexCoord? coords)
        {
            if (CurrentHover == coords) return;
            CurrentHover = coords;
            RequestVisualRefresh();
        }

        public void ClearHover()
        {
            if (CurrentHover == null) return;
            CurrentHover = null;
            RequestVisualRefresh();
        }

        public void SetSelectHighlight(HexCoord coords)
        {
            selectedCoords.Add(coords);
            RequestVisualRefresh();
        }

        public void ClearSelectHighlight(HexCoord coords)
        {
            selectedCoords.Remove(coords);
            RequestVisualRefresh();
        }

        public void ClearAllSelections()
        {
            selectedCoords.Clear();
            RequestVisualRefresh();
        }

        // Domain method implementation: Wraps MovementMap into its Presentation Provider
        public void SetMovementRange(MovementMap? movementMap)
        {
            currentRangeProvider = movementMap != null ? new MovementRangeProvider(movementMap) : null;
            RequestVisualRefresh();
        }

        // Domain method implementation: Wraps Attack data into its Presentation Provider
        public void SetAttackRange(ISet<HexCoord> attackTiles, ISet<HexCoord> validTargets)
        {
            currentRangeProvider = new AttackRangeProvider(attackTiles, validTargets);
            RequestVisualRefresh();
        }

        public void ClearRange()
        {
            currentRangeProvider = null;
            RequestVisualRefresh();
        }

        private void RequestVisualRefresh()
        {
            gridRenderer.UpdateVisuals(CurrentHover, selectedCoords, currentRangeProvider);
        }

        public void ShowUnitInfo(IReadOnlyUnitState state) => UISystem.ShowUnitInfo(state, unitSystem.GetUnit(state.Id).Transform);
        public void HideUnitInfo() => UISystem.HideUnitInfo();
    
        public void LockCameraUnit(int unitId)
        {
            var unit = unitSystem.GetUnit(unitId);
            if (unit != null)
                cameraController.SetFollowTransform(unit.Transform);
        }

        public void RemoveCameraLock()
        {
            cameraController.SetFollowTransform(null);
        }
    }
}
