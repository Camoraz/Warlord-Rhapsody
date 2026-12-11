using System.Collections.Generic;
using System;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization;
using UnityEngine.UIElements;
using UnityEngine;
using WarlordRhapsody.Gameplay.Ability;
using WarlordRhapsody.Gameplay.Domain;

namespace WarlordRhapsody.Presentation.UI
{
    public class UnitInfoPanelController : MonoBehaviour
    {
        private Action<int> LockCameraUnit;
        private Image portrait;
        private VisualElement root;
        private VisualElement abilityPanel;
        private Button endTurnButton;
        private VisualElement panel;
        private Label unitName;
        private ProgressBar healthBar;
        private ProgressBar staminaBar;

        private Action EndTurn;
        private Action OnContinueAfterMatch;
        private VisualElement matchResultOverlay;

        // Queue container
        private VisualElement unitQueue;
        [SerializeField] private VisualTreeAsset queueItemTemplate;

        [SerializeField] private VisualTreeAsset abilityItem;

        // Track items
        private readonly Dictionary<IReadOnlyUnitState, VisualElement> queueMap = new();

        // Cached state in case SetUnit / SetQueue is called before OnUIReload runs
        private IReadOnlyUnitState currentUnit;
        private Transform currentUnitTransform;
        private IReadOnlyList<IReadOnlyUnitState> currentQueue;

        private PanelRenderer panelRenderer;

        [Header("Portrait Camera Settings")]
        [SerializeField] private float portraitHeightOffset = 1.5f;
        [SerializeField] private float portraitDistanceOffset = 1.0f;
        public Camera portraitCamera;

        void OnEnable()
        {
            panelRenderer = GetComponent<PanelRenderer>();
            if (panelRenderer != null)
                panelRenderer.RegisterUIReloadCallback(OnUIReload);
        }

        void OnDisable()
        {
            if (panelRenderer != null)
                panelRenderer.UnregisterUIReloadCallback(OnUIReload);
        }

        void OnUIReload(PanelRenderer renderer, VisualElement rootElement, int version)
        {
            root = rootElement;

            panel = root.Q<VisualElement>("InfoPanel");
            unitName = root.Q<Label>("UnitName");
            healthBar = root.Q<ProgressBar>("HealthBar");
            staminaBar = root.Q<ProgressBar>("StaminaBar");

            portrait = root.Q<Image>("Portrait");

            // Queue
            unitQueue = root.Q<VisualElement>("UnitQueue");

            // Ability panel + button
            abilityPanel = root.Q<VisualElement>("AbilityPanel");
            endTurnButton = root.Q<Button>("EndTurnButton");

            // Hook button
            if (endTurnButton != null)
            {
                endTurnButton.clicked += () =>
                {
                    Debug.Log("End Turn clicked");
                    EndTurn?.Invoke();
                };
            }

            SetPanelVisible(false);
            SetAbilityPanelVisible(true);

            // Re-apply any unit or queue state received before UI Toolkit finished loading
            if (currentUnit != null)
                SetUnit(currentUnit, currentUnitTransform);

            if (currentQueue != null)
                SetQueue(currentQueue);
        }

        public void InitializeSubmitAction(Action endTurn)
        {
            EndTurn = endTurn;
        }

        public void InitializeMatchResult(Action onContinue)
        {
            OnContinueAfterMatch = onContinue;
        }

        /// <summary>Full-screen result overlay, built in code so no UXML change is needed.</summary>
        public void ShowMatchResult(string text)
        {
            if (root == null) return;

            matchResultOverlay?.RemoveFromHierarchy();

            var overlay = new VisualElement();
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0;
            overlay.style.right = 0;
            overlay.style.top = 0;
            overlay.style.bottom = 0;
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.style.backgroundColor = new Color(0f, 0f, 0f, 0.65f);

            var label = new Label(text);
            label.style.fontSize = 48;
            label.style.color = Color.white;
            label.style.marginBottom = 24;

            var button = new Button(() => OnContinueAfterMatch?.Invoke()) { text = "Return to lobby" };

            overlay.Add(label);
            overlay.Add(button);
            root.Add(overlay);
            matchResultOverlay = overlay;
        }

        public void InitializeLockCamera(Action<int> lockCamera)
        {
            LockCameraUnit = lockCamera;
        }

        public void SetAbilityPanelVisible(bool visible)
        {
            if (abilityPanel == null) return;

            abilityPanel.style.display = visible
                ? DisplayStyle.Flex
                : DisplayStyle.None;
        }

        private void SetPanelVisible(bool visible)
        {
            if (panel == null) return;
            panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private VisualElement CreateAbilityItem(AbilityDefinition ability)
        {
            VisualElement item = abilityItem.Instantiate();

            Button button = item.Q<Button>("AbilityButton");

            if (button != null)
            {
                button.text = ability.NameId;
                button.style.backgroundImage = new StyleBackground(ability.Icon);

                button.clicked += () =>
                {
                    Debug.Log($"Clicked ability: {ability.NameId}");
                };
            }

            return item;
        }

        // Unit info

        public void SetUnit(IReadOnlyUnitState unit, Transform unitModelTransform)
        {
            currentUnit = unit;
            currentUnitTransform = unitModelTransform;

            if (unit == null)
            {
                SetPanelVisible(false);

                if (portraitCamera != null) portraitCamera.gameObject.SetActive(false);
                return;
            }

            // Position portrait camera
            if (portraitCamera != null)
            {
                portraitCamera.gameObject.SetActive(true);

                if (unitModelTransform != null)
                {
                    Vector3 targetPosition = unitModelTransform.position + (Vector3.up * portraitHeightOffset);
                    Vector3 cameraPosition = targetPosition + (unitModelTransform.forward * portraitDistanceOffset);

                    portraitCamera.transform.position = cameraPosition;
                    portraitCamera.transform.LookAt(targetPosition);
                }
            }

            // UI elements aren't queried until OnUIReload fires; OnUIReload will re-apply currentUnit.
            if (root == null) return;

            SetPanelVisible(true);

            var def = unit.Definition;
            if (def == null) return;

            // Localized name
            if (unitName != null)
            {
                string key = $"units.{def.id}";
                var localized = LocalizationSettings.StringDatabase.GetLocalizedString("Unit Data", key);
                unitName.text = localized;
            }

            // Health & Stamina UI
            if (healthBar != null)
            {
                healthBar.highValue = def.totalHealth;
                healthBar.value = unit.Health;
                healthBar.title = $"{unit.Health} / {def.totalHealth}";
            }

            if (staminaBar != null)
            {
                staminaBar.highValue = def.totalStamina;
                staminaBar.value = unit.Stamina;
                staminaBar.title = $"{unit.Stamina} / {def.totalStamina}";
            }
        }

        // Queue

        private VisualElement CreateQueueItem(IReadOnlyUnitState unit)
        {
            VisualElement item = queueItemTemplate.Instantiate();

            Image portrait = item.Q<Image>("Portrait");
            if (portrait != null && unit.Definition != null)
                portrait.sprite = unit.Definition.icon;

            item.RegisterCallback<ClickEvent>(_ =>
            {
                LockCameraUnit?.Invoke(unit.Id);
            });

            return item;
        }

        public void SetQueue(IReadOnlyList<IReadOnlyUnitState> units)
        {
            currentQueue = units;

            if (unitQueue == null || units == null) return;

            unitQueue.Clear();
            queueMap.Clear();

            foreach (var unit in units)
            {
                var item = CreateQueueItem(unit);
                unitQueue.Add(item);
                queueMap[unit] = item;
            }
        }
    }
}