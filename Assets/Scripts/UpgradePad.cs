using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class UpgradePad : MonoBehaviour
{
    public enum UpgradeKind
    {
        StackCapacity,
        WeaponPower,
        HelperBot,
        Stall,
        AreaGate,
        StallUpgrade,
        CashierStation,
        HunterCamp,
        CookingStation,
        HuntingAreaExpansion,
        HunterCarryUpgrade,
        SecondHunter
    }

    [SerializeField] private PlayerStacker playerStacker;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private ParabolicTransfer parabolicTransfer;
    [SerializeField] private UpgradeKind upgradeKind = UpgradeKind.StackCapacity;
    [SerializeField] private string displayName = "SIRT KAPASİTESİ";
    [SerializeField, Min(0)] private int requiredCurrency = 200;
    [SerializeField, Min(1)] private int capacityIncrease = 5;
    [SerializeField, Min(0)] private int counterCapacityIncrease = 8;
    [SerializeField, Min(0)] private int salePriceIncrease = 5;
    [SerializeField] private DeliveryZone deliveryZone;
    [SerializeField] private GameObject targetToUnlock;
    [SerializeField] private string progressSaveId;
    [SerializeField] private UpgradePad nextPad;
    [SerializeField] private TextMesh requirementText;
    [SerializeField] private UnityEvent onUpgradeActivated;
    [SerializeField, Min(0.1f)] private float interactionRadius = 1.5f;
    [SerializeField, Min(0f)] private float paymentInterval = 0.035f;
    [SerializeField, Min(0f)] private float upgradeResetDelay = 0.06f;
    [SerializeField, Min(0.01f)] private float paymentItemSpacing = 0.24f;
    [SerializeField] private bool repeatable = true;
    [SerializeField, Min(0)] private int costIncreasePerLevel = 50;
    [SerializeField, Min(0)] private int maximumPurchaseCount;
    [SerializeField, Min(0.1f)] private float ringRadius = 0.82f;
    [SerializeField, Min(8)] private int ringSegments = 48;
    [SerializeField, Min(0.01f)] private float completionEffectDuration = 0.28f;
    [SerializeField] private Color lockedRingColor = new Color(0.16f, 0.22f, 0.25f, 0.9f);
    [SerializeField] private Color readyRingColor = new Color(0.32f, 1f, 0.36f, 1f);
    [SerializeField, Min(0.1f)] private float readyPulseSpeed = 3.2f;

    private int remainingCurrency;
    private int paymentItemCount;
    private int completedPurchases;
    private float nextPaymentAttemptTime;
    private LineRenderer progressRing;
    private LineRenderer outlineRing;
    private bool isActivated;
    private bool isProcessingPayment;
    private bool isPurchaseComplete;
    private bool ownsRequirementText;
    private Material ringMaterial;
    private Renderer[] padRenderers;
    private Collider[] padColliders;
    private HuntingArea huntingArea;
    private HunterMeatStorage hunterMeatStorage;
    private float hunterStorageCapacityMultiplier = 2f;
    private HelperHunterAI[] helperHunters = new HelperHunterAI[0];
    private float huntingAreaExpansionMultiplier = 1.5f;
    private int additionalTargetCount = 2;
    private float targetRespawnIntervalMultiplier = 0.6f;
    private int hunterCarryCapacityIncrease = 2;

    private void Awake()
    {
        requiredCurrency = Mathf.Max(0, requiredCurrency);
        ringRadius = Mathf.Max(0.1f, ringRadius);
        ringSegments = Mathf.Max(8, ringSegments);
        completionEffectDuration = Mathf.Max(0.01f, completionEffectDuration);

        if (playerStacker == null)
        {
            playerStacker = FindAnyObjectByType<PlayerStacker>();
        }

        if (gameManager == null)
        {
            gameManager = FindAnyObjectByType<GameManager>();
        }

        if (parabolicTransfer == null)
        {
            parabolicTransfer = FindAnyObjectByType<ParabolicTransfer>();
        }

        if (playerStacker == null)
        {
            Debug.LogError("UpgradePad could not find a PlayerStacker.", this);
        }

        if (gameManager == null)
        {
            Debug.LogError("UpgradePad could not find a GameManager.", this);
        }

        if (parabolicTransfer == null)
        {
            Debug.LogError("UpgradePad requires a ParabolicTransfer component.", this);
        }

        if (deliveryZone == null)
        {
            deliveryZone = FindAnyObjectByType<DeliveryZone>();
        }

        if (requirementText == null)
        {
            GameObject label = new GameObject("RequirementLabel");
            label.transform.SetParent(transform, false);
            label.transform.localPosition = Vector3.up * 1.05f;
            requirementText = label.AddComponent<TextMesh>();
            requirementText.anchor = TextAnchor.MiddleCenter;
            requirementText.alignment = TextAlignment.Center;
            requirementText.fontSize = 64;
            requirementText.characterSize = 0.075f;
            requirementText.color = Color.white;
            ownsRequirementText = true;
        }

        CreateProgressRing();
        padRenderers = GetComponentsInChildren<Renderer>(true);
        padColliders = GetComponentsInChildren<Collider>(true);
        Renderer padRenderer = GetComponent<Renderer>();
        if (padRenderer != null)
        {
            MaterialPropertyBlock properties = new MaterialPropertyBlock();
            padRenderer.GetPropertyBlock(properties);
            Color padColor = lockedRingColor;
            properties.SetColor("_BaseColor", padColor);
            properties.SetColor("_Color", padColor);
            padRenderer.SetPropertyBlock(properties);
        }

        remainingCurrency = requiredCurrency;
        RefreshRequirementText();
    }

    private void OnEnable()
    {
        if (gameManager == null)
        {
            gameManager = FindAnyObjectByType<GameManager>();
        }

        if (gameManager != null)
        {
            gameManager.StatsChanged -= HandleStatsChanged;
            gameManager.StatsChanged += HandleStatsChanged;
        }

        UpdateAffordabilityVisual();
    }

    private void OnDisable()
    {
        if (gameManager != null)
        {
            gameManager.StatsChanged -= HandleStatsChanged;
        }
    }

    private void LateUpdate()
    {
        if (requirementText == null)
        {
            return;
        }

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            requirementText.transform.rotation = mainCamera.transform.rotation;
        }
    }

    private void Update()
    {
        UpdateAffordabilityVisual();
        if (isPurchaseComplete || isProcessingPayment || playerStacker == null || gameManager == null
            || Time.time < nextPaymentAttemptTime || !IsPlayerInRange())
        {
            return;
        }

        StartCoroutine(ProcessPayments());
    }

    private IEnumerator ProcessPayments()
    {
        isProcessingPayment = true;

        while (playerStacker != null && gameManager != null && IsPlayerInRange())
        {
            if (remainingCurrency == 0)
            {
                ActivateUpgrade();
                yield return StartCoroutine(PlayCompletionEffect());
                completedPurchases++;
                if (!string.IsNullOrWhiteSpace(progressSaveId))
                {
                    if (repeatable)
                    {
                        GameProgressSave.SaveUpgradeLevel(progressSaveId, completedPurchases);
                    }
                    else
                    {
                        GameProgressSave.SaveUpgradeLevel(progressSaveId, 1);
                        GameProgressSave.SetUnlocked(progressSaveId);
                    }
                }

                if (maximumPurchaseCount > 0 && completedPurchases >= maximumPurchaseCount)
                {
                    isPurchaseComplete = true;
                    SetPadVisible(false);
                    gameObject.SetActive(false);
                    yield break;
                }

                if (!repeatable)
                {
                    if (upgradeResetDelay > 0f)
                    {
                        yield return new WaitForSeconds(upgradeResetDelay);
                    }

                    if (nextPad != null)
                    {
                        nextPad.gameObject.SetActive(true);
                    }

                    gameObject.SetActive(false);
                    yield break;
                }

                SetPadVisible(false);
                isActivated = false;

                requiredCurrency += costIncreasePerLevel;
                remainingCurrency = requiredCurrency;
                RefreshRequirementText();
                if (upgradeResetDelay > 0f)
                {
                    yield return new WaitForSeconds(upgradeResetDelay);
                }

                SetPadVisible(true);
                continue;
            }

            if (!playerStacker.TryTakeNextItem(StackableResourceType.Currency, out StackableItem item))
            {
                yield return new WaitForSeconds(0.08f);
                continue;
            }

            int amountToSpend = Mathf.Min(item.CurrencyValue, remainingCurrency);
            if (gameManager.Currency < amountToSpend)
            {
                if (!playerStacker.ReturnToStack(item))
                {
                    Debug.LogError("Currency could not be returned after a balance mismatch.", item);
                }

                nextPaymentAttemptTime = Time.time + 0.25f;
                break;
            }

            int change = item.CurrencyValue - amountToSpend;
            if (change == 0
                && !item.DeliverTo(transform, GetPaymentPosition(paymentItemCount), parabolicTransfer))
            {
                Debug.LogWarning("Currency bundle could not be transferred to the upgrade pad.", item);
                if (!playerStacker.ReturnToStack(item))
                {
                    Debug.LogError("Currency could not be returned after a failed transfer.", item);
                }

                break;
            }

            if (!gameManager.TrySpendCurrency(amountToSpend))
            {
                if (!playerStacker.ReturnToStack(item))
                {
                    Debug.LogError("Currency could not be returned after a failed payment.", item);
                }

                nextPaymentAttemptTime = Time.time + 0.25f;
                break;
            }

            FeedbackEvents.ReportUpgradePaid(transform, amountToSpend);
            remainingCurrency -= amountToSpend;
            if (change > 0)
            {
                item.SetCurrencyValue(change);
                if (!playerStacker.ReturnToStack(item))
                {
                    Debug.LogError("Currency change could not be returned to the player stack.", item);
                }
            }
            else
            {
                paymentItemCount = (paymentItemCount + 1) % 8;
                Destroy(item.gameObject, parabolicTransfer.FlightDuration + 0.02f);
            }

            RefreshRequirementText();

            if (paymentInterval > 0f)
            {
                yield return new WaitForSeconds(paymentInterval);
            }
        }

        isProcessingPayment = false;
    }

    private bool IsPlayerInRange()
    {
        Vector3 playerPosition = playerStacker.transform.position;
        Vector3 padPosition = transform.position;
        playerPosition.y = 0f;
        padPosition.y = 0f;
        return Vector3.Distance(playerPosition, padPosition) <= interactionRadius;
    }

    private void ActivateUpgrade()
    {
        isActivated = true;

        if (upgradeKind == UpgradeKind.StackCapacity)
        {
            playerStacker.IncreaseCapacity(capacityIncrease);
        }
        else if (upgradeKind == UpgradeKind.StallUpgrade)
        {
            if (deliveryZone == null)
            {
                Debug.LogError("Stall upgrade requires a DeliveryZone.", this);
            }
            else
            {
                deliveryZone.UpgradeStall(counterCapacityIncrease, salePriceIncrease);
            }
        }
        else if (upgradeKind == UpgradeKind.CashierStation)
        {
            if (deliveryZone == null)
            {
                Debug.LogError("Cashier station requires a DeliveryZone.", this);
            }
            else
            {
                deliveryZone.EnableCashier();
            }
        }
        else if (upgradeKind == UpgradeKind.HuntingAreaExpansion)
        {
            if (huntingArea == null)
            {
                Debug.LogError("Hunting area expansion requires a HuntingArea.", this);
            }
            else
            {
                huntingArea.ExpandHuntingArea(
                    huntingAreaExpansionMultiplier,
                    additionalTargetCount,
                    targetRespawnIntervalMultiplier);
            }
        }
        else if (upgradeKind == UpgradeKind.HunterCarryUpgrade)
        {
            if (helperHunters == null || helperHunters.Length == 0)
            {
                Debug.LogError("Hunter carry upgrade requires a HelperHunterAI.", this);
            }
            else
            {
                foreach (HelperHunterAI hunter in helperHunters)
                {
                    if (hunter != null)
                    {
                        hunter.IncreaseCarryCapacity(hunterCarryCapacityIncrease);
                    }
                }
            }
        }
        else if (upgradeKind == UpgradeKind.SecondHunter)
        {
            if (hunterMeatStorage == null)
            {
                Debug.LogError("Second hunter unlock requires the hunter meat storage.", this);
            }
            else
            {
                hunterMeatStorage.MultiplyCapacity(hunterStorageCapacityMultiplier);
            }
        }

        if (targetToUnlock != null)
        {
            targetToUnlock.SetActive(true);
            FeedbackEvents.ReportZoneUnlocked(targetToUnlock.transform);
        }
        else if (upgradeKind == UpgradeKind.HuntingAreaExpansion && huntingArea != null)
        {
            FeedbackEvents.ReportZoneUnlocked(huntingArea.transform, false);
        }
        else if (upgradeKind != UpgradeKind.StackCapacity
                 && upgradeKind != UpgradeKind.StallUpgrade
                 && upgradeKind != UpgradeKind.CashierStation
                 && upgradeKind != UpgradeKind.SecondHunter
                 && upgradeKind != UpgradeKind.HuntingAreaExpansion
                 && upgradeKind != UpgradeKind.HunterCarryUpgrade)
        {
            Debug.LogWarning("Assign a target object or activation listener for this upgrade.", this);
        }

        onUpgradeActivated?.Invoke();
        RefreshRequirementText();
    }

    public void Configure(
        UpgradeKind kind,
        string title,
        int cost,
        bool isRepeatable,
        int capacityIncreaseAmount,
        int counterIncreaseAmount,
        int priceIncreaseAmount,
        int nextCostIncrease,
        float paymentRate,
        float playerInteractionRadius,
        int purchaseLimit,
        DeliveryZone delivery,
        GameObject unlockTarget,
        string saveId)
    {
        upgradeKind = kind;
        displayName = title;
        requiredCurrency = Mathf.Max(0, cost);
        remainingCurrency = requiredCurrency;
        repeatable = isRepeatable;
        capacityIncrease = Mathf.Max(1, capacityIncreaseAmount);
        counterCapacityIncrease = Mathf.Max(0, counterIncreaseAmount);
        salePriceIncrease = Mathf.Max(0, priceIncreaseAmount);
        costIncreasePerLevel = Mathf.Max(0, nextCostIncrease);
        paymentInterval = Mathf.Max(0f, paymentRate);
        interactionRadius = Mathf.Max(0.1f, playerInteractionRadius);
        maximumPurchaseCount = Mathf.Max(0, purchaseLimit);
        deliveryZone = delivery;
        targetToUnlock = unlockTarget;
        progressSaveId = saveId;
        RefreshRequirementText();
    }

    public void RestoreSavedProgress()
    {
        if (string.IsNullOrWhiteSpace(progressSaveId))
        {
            return;
        }

        if (repeatable)
        {
            completedPurchases = GameProgressSave.LoadUpgradeLevel(progressSaveId);
            requiredCurrency += costIncreasePerLevel * completedPurchases;
            remainingCurrency = requiredCurrency;
            for (int i = 0; i < completedPurchases; i++)
            {
                ActivateUpgrade();
            }

            if (maximumPurchaseCount > 0 && completedPurchases >= maximumPurchaseCount)
            {
                isPurchaseComplete = true;
                SetPadVisible(false);
            }
            else
            {
                isActivated = false;
            }
        }
        else if (GameProgressSave.IsUnlocked(progressSaveId))
        {
            ActivateUpgrade();
        }

        RefreshRequirementText();
    }

    public void ConfigureProgressionTargets(
        HuntingArea area,
        HelperHunterAI[] hunters,
        float expansionMultiplier,
        int addedTargets,
        int carryCapacityIncrease,
        float respawnIntervalMultiplier)
    {
        huntingArea = area;
        helperHunters = hunters ?? new HelperHunterAI[0];
        huntingAreaExpansionMultiplier = Mathf.Max(1f, expansionMultiplier);
        additionalTargetCount = Mathf.Max(0, addedTargets);
        hunterCarryCapacityIncrease = Mathf.Max(1, carryCapacityIncrease);
        targetRespawnIntervalMultiplier = Mathf.Clamp(respawnIntervalMultiplier, 0.1f, 1f);
    }

    public void ConfigureSecondHunterStorage(HunterMeatStorage storage, float capacityMultiplier)
    {
        hunterMeatStorage = storage;
        hunterStorageCapacityMultiplier = Mathf.Max(1f, capacityMultiplier);
    }

    public void SetNextPad(UpgradePad pad)
    {
        nextPad = pad;
    }

    private void RefreshRequirementText()
    {
        if (requirementText != null)
        {
            requirementText.text = isActivated
                ? displayName + "\nAÇILDI"
                : displayName + "\n" + remainingCurrency + " -> 0";
        }

        if (progressRing != null)
        {
            float progress = requiredCurrency > 0
                ? 1f - (float)remainingCurrency / requiredCurrency
                : 1f;
            UpdateProgressRing(progress);
        }
    }

    private void CreateProgressRing()
    {
        GameObject ringObject = new GameObject("ProgressRing");
        ringObject.transform.SetParent(transform, false);
        ringObject.transform.localPosition = Vector3.up * 1.1f;

        Shader ringShader = Shader.Find("Sprites/Default");
        if (ringShader == null)
        {
            Debug.LogError("UpgradePad could not find the Sprites/Default shader for its progress ring.", this);
            return;
        }

        ringMaterial = new Material(ringShader);
        LineRenderer outline = ringObject.AddComponent<LineRenderer>();
        outlineRing = outline;
        ConfigureRing(outline, lockedRingColor, ringSegments + 1);
        for (int i = 0; i <= ringSegments; i++)
        {
            float angle = i * Mathf.PI * 2f / ringSegments;
            outline.SetPosition(i, new Vector3(Mathf.Cos(angle) * ringRadius, 0f, Mathf.Sin(angle) * ringRadius));
        }

        GameObject progressObject = new GameObject("Progress");
        progressObject.transform.SetParent(ringObject.transform, false);
        progressRing = progressObject.AddComponent<LineRenderer>();
        ConfigureRing(progressRing, new Color(1f, 0.78f, 0.2f, 1f), ringSegments + 1);
        UpdateProgressRing(0f);
    }

    private void UpdateAffordabilityVisual()
    {
        if (outlineRing == null)
        {
            return;
        }

        bool canAfford = gameManager != null && gameManager.Currency >= remainingCurrency;
        float pulse = canAfford
            ? 0.5f + 0.5f * Mathf.Sin(Time.time * readyPulseSpeed)
            : 0f;
        Color ringColor = canAfford ? readyRingColor : lockedRingColor;
        outlineRing.startColor = ringColor;
        outlineRing.endColor = ringColor;
        outlineRing.startWidth = 0.05f + pulse * 0.025f;
        outlineRing.endWidth = outlineRing.startWidth;

        Renderer padRenderer = GetComponent<Renderer>();
        if (padRenderer != null)
        {
            Color padColor = canAfford
                ? Color.Lerp(lockedRingColor, readyRingColor, 0.55f + pulse * 0.35f)
                : new Color(0.25f, 0.72f, 1f);
            MaterialPropertyBlock properties = new MaterialPropertyBlock();
            padRenderer.GetPropertyBlock(properties);
            properties.SetColor("_BaseColor", padColor);
            properties.SetColor("_Color", padColor);
            padRenderer.SetPropertyBlock(properties);
        }
    }

    private void HandleStatsChanged(int totalCollected, int currency)
    {
        UpdateAffordabilityVisual();
    }

    private void ConfigureRing(LineRenderer line, Color color, int positionCount)
    {
        line.useWorldSpace = false;
        line.loop = false;
        line.positionCount = positionCount;
        line.startWidth = 0.075f;
        line.endWidth = 0.075f;
        line.startColor = color;
        line.endColor = color;
        line.material = ringMaterial;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
    }

    private void UpdateProgressRing(float progress)
    {
        int pointCount = Mathf.Clamp(Mathf.CeilToInt(Mathf.Clamp01(progress) * ringSegments) + 1, 2, ringSegments + 1);
        progressRing.positionCount = pointCount;
        for (int i = 0; i < pointCount; i++)
        {
            float angle = (float)i / ringSegments * Mathf.PI * 2f;
            progressRing.SetPosition(
                i,
                new Vector3(Mathf.Cos(angle) * ringRadius, 0.01f, Mathf.Sin(angle) * ringRadius));
        }
    }

    private IEnumerator PlayCompletionEffect()
    {
        Vector3 initialScale = transform.localScale;
        float elapsed = 0f;

        while (elapsed < completionEffectDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / completionEffectDuration);
            float scale = Mathf.Lerp(1f, 0f, Mathf.SmoothStep(0f, 1f, progress));
            transform.localScale = initialScale * scale;
            yield return null;
        }

        transform.localScale = initialScale;
    }

    private void SetPadVisible(bool visible)
    {
        foreach (Renderer padRenderer in padRenderers)
        {
            if (padRenderer != null)
            {
                padRenderer.enabled = visible;
            }
        }

        foreach (Collider padCollider in padColliders)
        {
            if (padCollider != null)
            {
                padCollider.enabled = visible;
            }
        }
    }

    private Vector3 GetPaymentPosition(int index)
    {
        int cell = index % 4;
        int layer = index / 4;
        float x = ((cell % 2) - 0.5f) * paymentItemSpacing;
        float z = ((cell / 2) - 0.5f) * paymentItemSpacing;
        float y = 0.2f + layer * paymentItemSpacing;
        Vector3 scale = transform.lossyScale;
        return new Vector3(x / scale.x, y / scale.y, z / scale.z);
    }

    private void OnDestroy()
    {
        if (ownsRequirementText && requirementText != null)
        {
            Destroy(requirementText.gameObject);
        }

        if (ringMaterial != null)
        {
            Destroy(ringMaterial);
        }
    }
}
