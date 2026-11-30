using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using System.Collections.Generic;
using System;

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

    // Queue container
    private VisualElement unitQueue;
    [SerializeField] private VisualTreeAsset queueItemTemplate;

    [SerializeField] private VisualTreeAsset abilityItem;

    // Track items
    private readonly Dictionary<IReadOnlyUnitState, VisualElement> queueMap = new();

    private PanelRenderer panelRenderer;

    [Header("Portrait Camera Settings")]
    [SerializeField] private float portraitHeightOffset = 1.5f;
    [SerializeField] private float portraitDistanceOffset = 1.0f;
    public Camera portraitCamera;
    

    void OnEnable()
    {
        panelRenderer = GetComponent<PanelRenderer>();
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
                EndTurn();
            };
        }

        SetPanelVisible(false);
        SetAbilityPanelVisible(true);
    }

    public void InitializeSubmitAction(Action endTurn)
    {
        EndTurn = endTurn;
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
        if (unit == null)
        {
            SetPanelVisible(false);
            
            if (portraitCamera != null) portraitCamera.gameObject.SetActive(false);
            return;
        }

        SetPanelVisible(true);
        if (portraitCamera != null) portraitCamera.gameObject.SetActive(true);

        var def = unit.Definition;

        // Localized name
        string key = $"units.{def.id}";
        if (unitName != null)
        {
            var localized = LocalizationSettings.StringDatabase.GetLocalizedString("Unit Data", key);
            unitName.text = localized;
        }

        // Health & Stamina UI
        healthBar.highValue = def.totalHealth;
        healthBar.value = unit.Health;
        healthBar.title = $"{unit.Health} / {def.totalHealth}";

        staminaBar.highValue = def.totalStamina;
        staminaBar.value = unit.Stamina;
        staminaBar.title = $"{unit.Stamina} / {def.totalStamina}";

        // Position portrait camera
        // Position portrait camera
        if (portraitCamera != null && unitModelTransform != null)
        {
            Vector3 targetPosition = unitModelTransform.position + (Vector3.up * portraitHeightOffset);
            Vector3 cameraPosition = targetPosition + (unitModelTransform.forward * portraitDistanceOffset);
            
            portraitCamera.transform.position = cameraPosition;
            portraitCamera.transform.LookAt(targetPosition);
        }
    }

    // Queue

    private VisualElement CreateQueueItem(IReadOnlyUnitState unit)
    {
        VisualElement item = queueItemTemplate.Instantiate();

        Image portrait = item.Q<Image>("Portrait");
        portrait.sprite = unit.Definition.icon;

        item.RegisterCallback<ClickEvent>(_ =>
        {
            LockCameraUnit(unit.Id);
        });

        return item;
    }


    public void SetQueue(IReadOnlyList<IReadOnlyUnitState> units)
    {
        if (unitQueue == null) return;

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
