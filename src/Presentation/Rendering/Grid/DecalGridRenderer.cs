using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Rendering
{
    #nullable enable
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering.Universal;

    public class DecalGridRenderer : GridRendererBase
    {
        [Header("Decal Setup")]
        [SerializeField] private DecalProjector decalProjector = null!;
    
        [Header("Grid Configuration")]
        [SerializeField] private float borderWidth = 0.05f;

        // Shader Property IDs (Cached for performance)
        private static readonly int HighlightPosID = Shader.PropertyToID("_HighlightPos");
        private static readonly int HexSizeID = Shader.PropertyToID("_HexSize");
        private static readonly int BorderWidthID = Shader.PropertyToID("_BorderWidth");
        private static readonly int SelectedUnitID = Shader.PropertyToID("_SelectedUnit");
        private static readonly int RangeTextureID = Shader.PropertyToID("_RangeTexture");
        private static readonly int MapMinBoundsID = Shader.PropertyToID("_MapMinBounds");
        private static readonly int PulseColorID = Shader.PropertyToID("_PulseColor");
        private static readonly int RangeColorID = Shader.PropertyToID("_RangeColor");
        private static readonly int RangeBorderColorID = Shader.PropertyToID("_RangeBorderColor");

        private Material? runtimeMaterial;
        private Texture2D? rangeTexture;

        public override void Initialize(IReadOnlyGameState state)
        {
            if (decalProjector.material != null)
            {
                runtimeMaterial = new Material(decalProjector.material);
                decalProjector.material = runtimeMaterial;
            }
            else
            {
                Debug.LogError("[DecalGridRenderer] Decal Projector is missing a Material!", this);
            }

            ClearVisuals();
        }

        public override Vector3 GridToWorld(HexCoord coords)
        {
            float q = coords.Q;
            float r = coords.R;
            float size = radius; 

            float xPos = size * 1.5f * q;
            float zPos = size * Mathf.Sqrt(3f) * (r + q * 0.5f);

            return new Vector3(xPos, 0f, zPos);
        }

        public override bool TryGetTile(HexCoord coords, out Vector3 worldPos)
        {
            worldPos = GridToWorld(coords);
            return true; 
        }

        public override void UpdateVisuals(
            HexCoord? hoverCoord, 
            ISet<HexCoord> selectedCoords, 
            IGridRangeProvider? rangeProvider)
        {
            if (runtimeMaterial == null) return;

            // Push baseline parameters to the shader graph
            runtimeMaterial.SetFloat(HexSizeID, radius);
            runtimeMaterial.SetFloat(BorderWidthID, borderWidth);

            // Handle Hover Position
            if (hoverCoord.HasValue)
            {
                runtimeMaterial.SetVector(HighlightPosID, new Vector4(hoverCoord.Value.Q, hoverCoord.Value.R, 0, 0));
            }
            else
            {
                runtimeMaterial.SetVector(HighlightPosID, new Vector4(-9999f, -9999f, 0, 0));
            }

            // Handle Selected Unit Position
            HexCoord? primarySelected = null;
            foreach (var coord in selectedCoords)
            {
                primarySelected = coord;
                break;
            }

            if (primarySelected.HasValue)
            {
                runtimeMaterial.SetVector(SelectedUnitID, new Vector4(primarySelected.Value.Q, primarySelected.Value.R, 0, 0));
            }
            else
            {
                runtimeMaterial.SetVector(SelectedUnitID, new Vector4(-9999f, -9999f, 0, 0));
            }

            // Handle Range via Optimized Texture Mapping & Range Provider abstraction
            if (rangeProvider != null)
            {
                var coords = rangeProvider.GetCoordinates();
                bool hasCoords = false;

                int minQ = int.MaxValue, maxQ = int.MinValue;
                int minR = int.MaxValue, maxR = int.MinValue;

                foreach (var coord in coords)
                {
                    hasCoords = true;
                    if (coord.Q < minQ) minQ = coord.Q;
                    if (coord.Q > maxQ) maxQ = coord.Q;
                    if (coord.R < minR) minR = coord.R;
                    if (coord.R > maxR) maxR = coord.R;
                }

                if (hasCoords)
                {
                    int texWidth = (maxQ - minQ) + 1;
                    int texHeight = (maxR - minR) + 1;

                    if (rangeTexture == null || rangeTexture.width != texWidth || rangeTexture.height != texHeight)
                    {
                        rangeTexture = new Texture2D(texWidth, texHeight, TextureFormat.RGBA32, false)
                        {
                            filterMode = FilterMode.Point,
                            wrapMode = TextureWrapMode.Clamp
                        };
                    }

                    Color32[] pixels = new Color32[texWidth * texHeight];
                    System.Array.Fill(pixels, new Color32(0, 0, 0, 0));

                    // Let the provider fill the pixels based on its internal logic
                    rangeProvider.PopulateTexturePixels(pixels, texWidth, minQ, minR);

                    rangeTexture.SetPixels32(pixels);
                    rangeTexture.Apply();

                    // Send texture, bounds, and dynamic mode colors to Shader Graph
                    runtimeMaterial.SetTexture(RangeTextureID, rangeTexture);
                    runtimeMaterial.SetVector(MapMinBoundsID, new Vector2(minQ, minR));
                    runtimeMaterial.SetColor(RangeColorID, rangeProvider.MovementColor);
                    runtimeMaterial.SetColor(RangeBorderColorID, rangeProvider.MovementBorderColor);
                    runtimeMaterial.SetVector(PulseColorID, new Vector3(0f, 1.0f, 0f));
                    return;
                }
            }

            // Fallback / Clear state if no range provider is active
            runtimeMaterial.SetTexture(RangeTextureID, Texture2D.blackTexture);
            runtimeMaterial.SetVector(MapMinBoundsID, Vector2.zero);
            runtimeMaterial.SetVector(PulseColorID, new Vector3(1f, 1f, 1f));
        }

        private void ClearVisuals()
        {
            if (runtimeMaterial == null) return;
            runtimeMaterial.SetVector(HighlightPosID, new Vector4(-9999f, -9999f, 0, 0));
            runtimeMaterial.SetVector(SelectedUnitID, new Vector4(-9999f, -9999f, 0, 0));
            runtimeMaterial.SetVector(MapMinBoundsID, Vector2.zero);
            runtimeMaterial.SetTexture(RangeTextureID, Texture2D.blackTexture);
        }
    }
}
