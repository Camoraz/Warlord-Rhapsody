using UnityEngine;

namespace WarlordRhapsody.Presentation.Rendering
{
    public class SelectionController : MonoBehaviour
    {
        public static SelectionController Instance;

        public int SelectedUnitId;

        private void Awake()
        {
            Instance = this;
        }

        public void ChangeSelectedUnit(int id)
        {
            SelectedUnitId = id;
        }
    }
}
