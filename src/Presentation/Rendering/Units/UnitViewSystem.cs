using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;

namespace WarlordRhapsody.Presentation.Rendering
{
    #nullable enable
    using System.Collections.Generic;
    using UnityEngine;
    using System.Collections;
    using System;

    public class UnitViewSystem : MonoBehaviour
    {
        [SerializeField] private GameObject unitPrefab = null!;
        [SerializeField] private GridRendererBase gridRenderer = null!; // Changed from GridViewSystem to GridRendererBase

        private int? currentActiveUnit = null; 

        private readonly Dictionary<int, IUnitView> units = new();

        public IUnitView GetUnit(int id)
        {
            return units[id];
        }

        public void Initialize(IReadOnlyGameState state)
        {
            units.Clear();

            foreach (var entity in state.Entities)
            {
                if (entity is IReadOnlyUnitState unitState)
                {
                    SpawnUnitInternal(unitState.Id, unitState.Position, unitState.Definition);
                }
            }
        }

        public void OnSpawn(UnitSpawnedEvent spawn)
        {
            Debug.Log($"Spawned unit with ID {spawn.UnitId}");
            var definition = UnitDB.Get(spawn.DefinitionId);
            SpawnUnitInternal(spawn.UnitId, spawn.Position, definition);
        }

        private void SpawnUnitInternal(int unitId, HexCoord gridPos, UnitDefinition definition)
        {
            // Uses GridToWorld directly from the abstract renderer base
            Vector3 worldPos = gridRenderer.GridToWorld(gridPos);
            GameObject obj = Instantiate(unitPrefab, worldPos, Quaternion.identity);

            IUnitView view = obj.GetComponent<IUnitView>();
            if (view == null)
            {
                Debug.LogError($"[UnitViewSystem] unitPrefab missing a component implementing IUnitView!");
                Destroy(obj);
                return;
            }

            view.Initialize(definition);
            units[unitId] = view;
        }

        public IEnumerator OnMove(UnitMovedEvent move)
        {
            if (!units.TryGetValue(move.UnitId, out var unit))
            {
                throw new InvalidOperationException(
                    $"[CRITICAL] Missing unitId {move.UnitId}. Existing IDs: [{string.Join(", ", units.Keys)}]");
            }

            List<Vector3> worldPath = new();

            foreach (var tile in move.Path)
            {
                // Maps the path coordinates to world positions using the active renderer
                worldPath.Add(gridRenderer.GridToWorld(tile));
            }

            yield return unit.FollowPath(worldPath);
        }

        public void UpdateUnitTurnHighlight(int? newUnitId)
        {
            if (currentActiveUnit != null && units.TryGetValue(currentActiveUnit.Value, out var oldUnit))
                oldUnit.HideTurn();
            
            if (newUnitId != null && units.TryGetValue(newUnitId.Value, out var newUnit))
                newUnit.ShowTurn();
        
            currentActiveUnit = newUnitId;
        }

        public void OnDamage(UnitDamagedEvent damageEvent, int amountLeft)
        {
            if (!units.TryGetValue(damageEvent.TargetUnitId, out var unit))
            {
                Debug.LogWarning($"[UnitViewSystem] Cannot damage missing unitId {damageEvent.TargetUnitId}");
                return;
            }

            // IUnitView.Damage takes (left, damage); the arguments were swapped before.
            unit.Damage(amountLeft, damageEvent.DamageAmount);
        }

        public IEnumerator OnDeath(UnitDiedEvent died)
        {
            if (!units.TryGetValue(died.UnitId, out var unit))
            {
                Debug.LogWarning($"[UnitViewSystem] Cannot kill missing unitId {died.UnitId}");
                yield break;
            }

            // Forget it first so nothing can look the unit up while it is dying.
            units.Remove(died.UnitId);
            if (currentActiveUnit == died.UnitId)
                currentActiveUnit = null;

            yield return unit.Die();
        }
    }
}
