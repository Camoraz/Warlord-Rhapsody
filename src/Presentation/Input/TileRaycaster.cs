using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Input
{
    #nullable enable
    using UnityEngine;
    using UnityEngine.InputSystem;
    using System.Diagnostics.CodeAnalysis;

    [ExcludeFromCodeCoverage]
    public class TileRaycaster : MonoBehaviour
    {
        [SerializeField] private LayerMask terrainLayer;
    
        [SerializeField] private MonoBehaviour coordinateMapperComponent = null!;
        private IGridCoordinateMapper? coordinateMapper;

        public HexCoord? CurrentTilePos { get; private set; }

        private Camera cam = null!;
        private Vector2 lastMousePos;

        void Awake()
        {
            cam = Camera.main;
            coordinateMapper = coordinateMapperComponent as IGridCoordinateMapper;

            if (coordinateMapper == null)
            {
                Debug.LogError($"[TileRaycaster] Assigned component does not implement IGridCoordinateMapper!", this);
            }
        }

        void Update()
        {
            if (coordinateMapper == null) return;

            Vector2 mousePos = Mouse.current.position.ReadValue();
            if (mousePos == lastMousePos) return;

            lastMousePos = mousePos;

            Ray ray = cam.ScreenPointToRay(mousePos);

            if (Physics.Raycast(ray, out RaycastHit hit, 500f, terrainLayer))
            {
                CurrentTilePos = coordinateMapper.WorldToGrid(hit.point);
            }
            else
            {
                CurrentTilePos = null;
            }
        }
    }
}
