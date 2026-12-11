using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.Rendering
{
    [RequireComponent(typeof(CharacterPathFollower))]
    public class UnitView : MonoBehaviour, IUnitView
    {
        [SerializeField] private Healthbar healthbar = null!;
        [SerializeField] private GameObject cube = null!;

        private UnitDefinition definition = null!;
        private GameObject instantiatedModel;
        private CharacterPathFollower pathFollower = null!;

        public Transform Transform => transform;
        public GameObject GameObject => gameObject;


        void Awake()
        {
            pathFollower = GetComponent<CharacterPathFollower>();
        }

        void Start()
        {
            if (cube != null)
                cube.SetActive(false);    
        }

        public void Initialize(UnitDefinition def)
        {
            definition = def;

            if (definition == null)
            {
                Debug.LogWarning($"[UnitView] Initialized with a null UnitDefinition on {gameObject.name}");
                return;
            }

            // Instantiate the unit's prefab if it exists in the definition
            if (definition.prefab != null)
            {
                if (instantiatedModel != null)
                {
                    Destroy(instantiatedModel);
                }

                instantiatedModel = Instantiate(definition.prefab, transform);
                instantiatedModel.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
        }

        public IEnumerator FollowPath(List<Vector3> path)
        {
            float speed = definition != null ? definition.walkSpeed : 1f;
            yield return pathFollower.FollowPath(path, speed);
        }

        public void Damage(int leftAmount, int damangeAmount)
        {
            if (healthbar == null || definition == null || definition.totalHealth <= 0)
                return;

            healthbar.SetValue((float)leftAmount / definition.totalHealth);
        }

        public IEnumerator Die()
        {
            if (healthbar != null) healthbar.gameObject.SetActive(false);
            if (cube != null) cube.SetActive(false);

            // TODO: play the definition's death animation / effect instead of a fixed pause.
            yield return new WaitForSeconds(0.4f);

            Destroy(gameObject);
        }

        public void ShowTurn()
        {
            if (cube != null) cube.SetActive(true);
        }

        public void HideTurn()
        {
            if (cube != null) cube.SetActive(false);
        }
    }
}
