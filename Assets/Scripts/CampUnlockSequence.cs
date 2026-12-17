using System;
using System.Collections.Generic;
using UnityEngine;

public class CampUnlockSequence : MonoBehaviour
{
    [Serializable]
    private class UnlockStep
    {
        public string displayName;
        public string saveId;
        public UpgradePad.UpgradeKind upgradeKind;
        [Min(0)] public int requiredCurrency;
        public Vector3 padPosition;
        public Vector3 featurePosition;
        [Min(0)] public int counterCapacityIncrease;
        [Min(0)] public int salePriceIncrease;
        [Min(1f)] public float areaExpansionMultiplier = 1.5f;
        [Min(0)] public int additionalAnimalCount = 4;
        [Min(0.1f)] public float targetRespawnIntervalMultiplier = 0.6f;
        [Min(1)] public int hunterCarryCapacityIncrease = 2;
    }

    [SerializeField] private UnlockStep[] unlockSteps =
    {
        new UnlockStep
        {
            displayName = "TEZGAH YÜKSELTMESİ",
            saveId = "stall-upgrade",
            upgradeKind = UpgradePad.UpgradeKind.StallUpgrade,
            requiredCurrency = 100,
            padPosition = new Vector3(2.5f, 0.08f, 14.5f),
            featurePosition = new Vector3(0f, 0f, 0f),
            counterCapacityIncrease = 8,
            salePriceIncrease = 5
        },
        new UnlockStep
        {
            displayName = "KASİYER İSTASYONU",
            saveId = "cashier-station",
            upgradeKind = UpgradePad.UpgradeKind.CashierStation,
            requiredCurrency = 200,
            padPosition = new Vector3(4.5f, 0.08f, 14.5f),
            featurePosition = new Vector3(-0.09f, 0f, 13.4f)
        },
        new UnlockStep
        {
            displayName = "AVCI KAMPI",
            saveId = "hunter-camp",
            upgradeKind = UpgradePad.UpgradeKind.HunterCamp,
            requiredCurrency = 350,
            padPosition = new Vector3(6.5f, 0.08f, 14.5f),
            featurePosition = new Vector3(2.8f, 0f, 3.3f)
        },
        new UnlockStep
        {
            displayName = "İKİNCİ YARDIMCI AVCI",
            saveId = "second-hunter",
            upgradeKind = UpgradePad.UpgradeKind.SecondHunter,
            requiredCurrency = 450,
            padPosition = new Vector3(8.5f, 0.08f, 14.5f),
            featurePosition = new Vector3(3.9f, 0f, 3.3f)
        },
        new UnlockStep
        {
            displayName = "AVLANMA ALANI GENİŞLETME",
            saveId = "hunting-area-expansion",
            upgradeKind = UpgradePad.UpgradeKind.HuntingAreaExpansion,
            requiredCurrency = 500,
            padPosition = new Vector3(2.5f, 0.08f, 19f),
            featurePosition = new Vector3(-0.09f, 0f, 3.3f),
            areaExpansionMultiplier = 1.5f,
            additionalAnimalCount = 4,
            targetRespawnIntervalMultiplier = 0.6f
        },
        new UnlockStep
        {
            displayName = "YARDIMCI AVCI GELİŞTİRMESİ",
            saveId = "hunter-carry-upgrade",
            upgradeKind = UpgradePad.UpgradeKind.HunterCarryUpgrade,
            requiredCurrency = 650,
            padPosition = new Vector3(6.8f, 0.08f, 17f),
            featurePosition = new Vector3(2.8f, 0f, 3.3f),
            hunterCarryCapacityIncrease = 2
        },
        new UnlockStep
        {
            displayName = "PİŞİRME İSTASYONU",
            saveId = "cooking-station",
            upgradeKind = UpgradePad.UpgradeKind.CookingStation,
            requiredCurrency = 800,
            padPosition = new Vector3(3f, 0.08f, 17f),
            featurePosition = new Vector3(5f, 0f, 17.3f)
        }
    };

    [Header("Sırt Kapasitesi")]
    [SerializeField, Min(0)] private int capacityUpgradeCost = 50;
    [SerializeField, Min(1)] private int capacityIncrease = 5;
    [SerializeField, Min(0)] private int capacityCostIncreasePerLevel = 50;
    [SerializeField, Min(1)] private int capacityUpgradeMaximumPurchases = 2;

    [Header("Ödeme ve Görünüm")]
    [SerializeField, Min(0.1f)] private float interactionRadius = 1.5f;
    [SerializeField, Min(0f)] private float paymentInterval = 0.02f;
    [SerializeField] private Vector3 padScale = new Vector3(1.35f, 0.12f, 1.35f);

    [Header("Yardımcı Avcı")]
    [SerializeField] private GameObject hunterVisualPrefab;
    [SerializeField] private GameObject hunterWeaponPrefab;
    [SerializeField] private Vector3 hunterGateCollectionPosition = new Vector3(-5.2f, 0f, 3.3f);
    [SerializeField] private Vector3 hunterGateWaypointPosition = new Vector3(-4.1f, 0f, 3.3f);
    [SerializeField, Min(1)] private int hunterGateStorageCapacity = 12;
    [SerializeField, Min(1f)] private float hunterGateStorageCapacityMultiplier = 2f;
    [SerializeField, Min(1)] private int hunterCarryCapacity = 3;
    [SerializeField, Min(0.1f)] private float hunterMoveSpeed = 2.8f;
    [SerializeField, Min(0.1f)] private float hunterAttackRange = 1.2f;
    [SerializeField, Min(0.05f)] private float hunterAttackInterval = 0.4f;
    [SerializeField, Min(1)] private int hunterAttackDamage = 1;
    [SerializeField, Min(0.1f)] private float hunterPickupRange = 0.8f;
    [SerializeField, Min(0.1f)] private float hunterStorageItemSpacing = 0.42f;

    [Header("Pişirme ve Pişmiş Et Standı")]
    [SerializeField] private GameObject cookingTableVisualPrefab;
    [SerializeField] private Vector3 cookedSalesStandPosition = new Vector3(8.5f, 0.05f, 17.3f);
    [SerializeField, Min(1)] private int cookedMeatSalePrice = 30;
    [SerializeField, Min(1)] private int cookedStandCapacity = 12;
    [SerializeField, Min(1)] private int cookedStandQueueLimit = 6;
    [SerializeField, Min(0.1f)] private float cookedCustomerArrivalInterval = 0.8f;
    [SerializeField, Min(0.1f)] private float cookedCustomerWalkSpeed = 3.2f;
    [SerializeField, Min(0.1f)] private float cookingDepositRadius = 1.8f;
    [SerializeField, Min(0.1f)] private float cookingDuration = 0.8f;
    [SerializeField, Min(1)] private int maximumRawMeatAtStation = 6;

    private void Start()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        PlayerStacker playerStacker = FindAnyObjectByType<PlayerStacker>();
        GameManager gameManager = FindAnyObjectByType<GameManager>();
        ParabolicTransfer transfer = FindAnyObjectByType<ParabolicTransfer>();
        DeliveryZone deliveryZone = FindAnyObjectByType<DeliveryZone>();
        HuntingArea huntingArea = FindAnyObjectByType<HuntingArea>();
        UpgradePad capacityPad = GetComponent<UpgradePad>();

        if (playerStacker == null || gameManager == null || transfer == null
            || deliveryZone == null || capacityPad == null)
        {
            Debug.LogError(
                "CampUnlockSequence requires PlayerStacker, GameManager, ParabolicTransfer, DeliveryZone, and an UpgradePad on the same object.",
                this);
            return;
        }

        capacityPad.Configure(
            UpgradePad.UpgradeKind.StackCapacity,
            "SIRT KAPASİTESİ",
            capacityUpgradeCost,
            true,
            capacityIncrease,
            0,
            0,
            capacityCostIncreasePerLevel,
            paymentInterval,
            interactionRadius,
            capacityUpgradeMaximumPurchases,
            deliveryZone,
            null,
            "stack-capacity");
        capacityPad.RestoreSavedProgress();

        if (unlockSteps == null || unlockSteps.Length == 0)
        {
            Debug.LogError("CampUnlockSequence requires at least one configured unlock step.", this);
            return;
        }

        foreach (UnlockStep step in unlockSteps)
        {
            if (step == null || string.IsNullOrWhiteSpace(step.displayName))
            {
                Debug.LogError("Every camp unlock step must have a display name.", this);
                return;
            }
        }

        GameObject padGroup = new GameObject("CampUnlockPads");
        UpgradePad[] pads = new UpgradePad[unlockSteps.Length];
        HunterMeatStorage hunterStorage = null;
        List<HelperHunterAI> helperHunters = new List<HelperHunterAI>();
        for (int i = 0; i < unlockSteps.Length; i++)
        {
            UnlockStep step = unlockSteps[i];
            if (step.upgradeKind == UpgradePad.UpgradeKind.SecondHunter && hunterStorage == null)
            {
                Debug.LogError(
                    "The second helper hunter must be configured after the hunter camp so it can share its meat storage.",
                    this);
                return;
            }

            GameObject target = CreateFeature(
                step,
                huntingArea,
                playerStacker,
                transfer,
                hunterStorage);
            if (target != null)
            {
                helperHunters.AddRange(target.GetComponentsInChildren<HelperHunterAI>(true));
                if (step.upgradeKind == UpgradePad.UpgradeKind.HunterCamp)
                {
                    hunterStorage = target.GetComponentInChildren<HunterMeatStorage>(true);
                }
            }

            UpgradePad pad = CreatePad(padGroup.transform, step);
            pad.Configure(
                step.upgradeKind,
                step.displayName,
                step.requiredCurrency,
                false,
                capacityIncrease,
                step.counterCapacityIncrease,
                step.salePriceIncrease,
                0,
                paymentInterval,
                interactionRadius,
                0,
                deliveryZone,
                target,
                step.saveId);
            if (step.upgradeKind == UpgradePad.UpgradeKind.SecondHunter)
            {
                pad.ConfigureSecondHunterStorage(hunterStorage, hunterGateStorageCapacityMultiplier);
            }

            if (step.upgradeKind == UpgradePad.UpgradeKind.HuntingAreaExpansion
                || step.upgradeKind == UpgradePad.UpgradeKind.HunterCarryUpgrade)
            {
                pad.ConfigureProgressionTargets(
                    huntingArea,
                    helperHunters.ToArray(),
                    step.areaExpansionMultiplier,
                    step.additionalAnimalCount,
                    step.hunterCarryCapacityIncrease,
                    step.targetRespawnIntervalMultiplier);
            }

            pad.RestoreSavedProgress();
            pads[i] = pad;

            if (step.upgradeKind == UpgradePad.UpgradeKind.CashierStation && target != null)
            {
                Transform character = target.transform.Find("CashierCharacter");
                if (character != null)
                {
                    deliveryZone.SetCashierCharacter(character.gameObject);
                }
            }
        }

        for (int i = 0; i < pads.Length - 1; i++)
        {
            pads[i].SetNextPad(pads[i + 1]);
        }

        for (int i = 0; i < pads.Length; i++)
        {
            if (!GameProgressSave.IsUnlocked(unlockSteps[i].saveId))
            {
                pads[i].gameObject.SetActive(true);
                break;
            }
        }
    }

    private UpgradePad CreatePad(Transform parent, UnlockStep step)
    {
        GameObject padObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        padObject.name = "UnlockPad_" + step.displayName;
        padObject.transform.SetParent(parent, true);
        padObject.transform.position = step.padPosition;
        padObject.transform.localScale = padScale;
        padObject.SetActive(false);

        Collider padCollider = padObject.GetComponent<Collider>();
        if (padCollider != null)
        {
            padCollider.isTrigger = true;
        }

        SetColor(padObject.GetComponent<Renderer>(), new Color(0.2f, 0.66f, 0.7f));
        return padObject.AddComponent<UpgradePad>();
    }

    private GameObject CreateFeature(
        UnlockStep step,
        HuntingArea huntingArea,
        PlayerStacker playerStacker,
        ParabolicTransfer transfer,
        HunterMeatStorage sharedHunterStorage)
    {
        if (step.upgradeKind == UpgradePad.UpgradeKind.StallUpgrade
            || step.upgradeKind == UpgradePad.UpgradeKind.HuntingAreaExpansion
            || step.upgradeKind == UpgradePad.UpgradeKind.HunterCarryUpgrade)
        {
            return null;
        }

        string featureName = step.upgradeKind == UpgradePad.UpgradeKind.CashierStation
            ? "CashierStation"
            : step.upgradeKind == UpgradePad.UpgradeKind.HunterCamp
                ? "HelperHunterCamp"
                : step.upgradeKind == UpgradePad.UpgradeKind.SecondHunter
                    ? "SecondHelperHunter"
                : step.upgradeKind == UpgradePad.UpgradeKind.CookingStation
                    ? "GrillCookingStation"
                    : step.displayName;

        GameObject feature = new GameObject(featureName);
        feature.transform.position = step.featurePosition;
        feature.SetActive(false);

        if (step.upgradeKind == UpgradePad.UpgradeKind.CashierStation)
        {
            GameObject character = CreateFeaturePart(
                feature.transform,
                "CashierCharacter",
                PrimitiveType.Capsule,
                new Vector3(0f, 0.8f, 0f),
                new Vector3(0.55f, 0.8f, 0.55f),
                new Color(0.35f, 0.72f, 0.86f));
            character.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            CreateFeaturePart(
                character.transform,
                "CashierHead",
                PrimitiveType.Sphere,
                new Vector3(0f, 0.8f, 0f),
                new Vector3(0.55f, 0.55f, 0.55f),
                new Color(0.91f, 0.73f, 0.55f));
        }
        else if (step.upgradeKind == UpgradePad.UpgradeKind.HunterCamp
                 || step.upgradeKind == UpgradePad.UpgradeKind.SecondHunter)
        {
            bool isSecondHunter = step.upgradeKind == UpgradePad.UpgradeKind.SecondHunter;
            GameObject hunter = new GameObject(isSecondHunter ? "HelperHunter2" : "HelperHunter");
            hunter.transform.SetParent(feature.transform, false);
            hunter.transform.localPosition = new Vector3(isSecondHunter ? 0.9f : 0f, 0f, 0f);
            if (hunterVisualPrefab != null)
            {
                GameObject visual = Instantiate(hunterVisualPrefab, hunter.transform, false);
                visual.name = "HunterVisual";
                if (visual.GetComponent<FootstepDust>() == null)
                {
                    visual.AddComponent<FootstepDust>();
                }
            }
            else
            {
                CreateFeaturePart(
                    hunter.transform,
                    "HunterPrototype",
                    PrimitiveType.Capsule,
                    Vector3.up * 0.8f,
                    new Vector3(0.55f, 0.8f, 0.55f),
                    isSecondHunter ? new Color(0.35f, 0.62f, 0.3f) : new Color(0.78f, 0.48f, 0.25f));
            }

            HunterWeapon weapon = hunter.AddComponent<HunterWeapon>();
            weapon.Configure(hunterWeaponPrefab);
            if (isSecondHunter)
            {
                CreateFeaturePart(
                    hunter.transform,
                    "HunterAccent",
                    PrimitiveType.Sphere,
                    new Vector3(0f, 1.78f, 0f),
                    Vector3.one * 0.22f,
                    new Color(0.2f, 0.62f, 0.42f));
            }

            CreateFeaturePart(
                hunter.transform,
                "HuntDestination",
                PrimitiveType.Cylinder,
                new Vector3(0f, 0.04f, 1.6f),
                new Vector3(0.35f, 0.025f, 0.35f),
                new Color(0.95f, 0.78f, 0.2f));

            HunterMeatStorage storage = sharedHunterStorage;
            if (!isSecondHunter)
            {
                GameObject storageObject = new GameObject("GateMeatCollectionPoint");
                storageObject.transform.SetParent(feature.transform, false);
                storageObject.transform.position = hunterGateCollectionPosition;
                BoxCollider storageTrigger = storageObject.AddComponent<BoxCollider>();
                storageTrigger.isTrigger = true;
                storageTrigger.size = new Vector3(1.8f, 0.8f, 1.4f);
                storageTrigger.center = Vector3.up * 0.3f;

                CreateFeaturePart(
                    storageObject.transform,
                    "CollectionPointMarker",
                    PrimitiveType.Cylinder,
                    Vector3.up * 0.04f,
                    new Vector3(1.2f, 0.06f, 0.9f),
                    new Color(0.78f, 0.62f, 0.28f));

                storage = storageObject.AddComponent<HunterMeatStorage>();
                storage.Configure(hunterGateStorageCapacity, transfer, hunterStorageItemSpacing);
            }

            HelperHunterAI hunterAI = hunter.AddComponent<HelperHunterAI>();
            hunterAI.Configure(
                huntingArea,
                storage,
                playerStacker,
                transfer,
                hunterMoveSpeed,
                hunterAttackRange,
                hunterAttackInterval,
                hunterAttackDamage,
                hunterPickupRange,
                hunterCarryCapacity,
                hunterGateWaypointPosition);
            if (hunterVisualPrefab == null)
            {
                hunter.AddComponent<FootstepDust>();
            }
        }
        else if (step.upgradeKind == UpgradePad.UpgradeKind.CookingStation)
        {
            CreateFeaturePart(
                feature.transform,
                "GrillTable",
                PrimitiveType.Cube,
                new Vector3(0f, 0.42f, 0f),
                new Vector3(1.5f, 0.16f, 0.9f),
                new Color(0.43f, 0.27f, 0.17f));
            if (cookingTableVisualPrefab != null)
            {
                GameObject tableVisual = Instantiate(cookingTableVisualPrefab, feature.transform, false);
                tableVisual.name = "KayKitGrillTable";
                tableVisual.transform.localPosition = Vector3.zero;
                tableVisual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                tableVisual.transform.localScale = Vector3.one * 0.55f;
                Transform oldTable = feature.transform.Find("GrillTable");
                if (oldTable != null)
                {
                    oldTable.gameObject.SetActive(false);
                }
            }

            CreateFeaturePart(
                feature.transform,
                "GrillSurface",
                PrimitiveType.Cylinder,
                new Vector3(0f, 0.58f, 0f),
                new Vector3(0.72f, 0.08f, 0.58f),
                new Color(0.22f, 0.24f, 0.25f));

            GameObject inputMarker = CreateFeaturePart(
                feature.transform,
                "RawMeatInputMarker",
                PrimitiveType.Cylinder,
                new Vector3(-1.25f, 0.08f, 0f),
                new Vector3(0.65f, 0.08f, 0.65f),
                new Color(0.75f, 0.32f, 0.2f));
            Transform inputPoint = CreatePoint(
                feature.transform,
                "RawMeatInputPoint",
                inputMarker.transform.position + Vector3.up * 0.15f);

            GameObject cookedStandObject = new GameObject("CookedMeatSalesStand");
            cookedStandObject.transform.SetParent(feature.transform, true);
            cookedStandObject.transform.position = cookedSalesStandPosition;
            CreateFeaturePart(
                cookedStandObject.transform,
                "CookedMeatCounter",
                PrimitiveType.Cube,
                new Vector3(0f, 0.42f, 0f),
                new Vector3(2.6f, 0.15f, 1.4f),
                new Color(0.42f, 0.25f, 0.14f));
            if (cookingTableVisualPrefab != null)
            {
                GameObject tableVisual = Instantiate(cookingTableVisualPrefab, cookedStandObject.transform, false);
                tableVisual.name = "KayKitSalesTable";
                tableVisual.transform.localPosition = Vector3.zero;
                tableVisual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                tableVisual.transform.localScale = Vector3.one * 0.65f;
                Transform oldCounter = cookedStandObject.transform.Find("CookedMeatCounter");
                if (oldCounter != null)
                {
                    oldCounter.gameObject.SetActive(false);
                }
            }

            Transform customerQueue = CreatePoint(
                cookedStandObject.transform,
                "CustomerQueueStart",
                cookedSalesStandPosition + Vector3.back * 3.2f);
            Transform customerEntry = CreatePoint(
                cookedStandObject.transform,
                "CustomerEntryPoint",
                cookedSalesStandPosition + Vector3.back * 3.2f + Vector3.right * 4f);
            Transform customerExit = CreatePoint(
                cookedStandObject.transform,
                "CustomerExitPoint",
                cookedSalesStandPosition + Vector3.back * 3.2f + Vector3.left * 4f);

            DeliveryZone cookedSalesStand = cookedStandObject.AddComponent<DeliveryZone>();
            cookedSalesStand.ConfigureCookedStand(
                cookedMeatSalePrice,
                cookedStandCapacity,
                cookedStandQueueLimit,
                cookedCustomerArrivalInterval,
                cookedCustomerWalkSpeed,
                customerEntry,
                customerQueue,
                customerExit,
                transfer);

            CookingStation cookingStation = feature.AddComponent<CookingStation>();
            cookingStation.Configure(
                playerStacker,
                cookedSalesStand,
                transfer,
                inputPoint,
                cookingDepositRadius,
                cookingDuration,
                maximumRawMeatAtStation);
            feature.AddComponent<WarmthBeacon>();
        }

        return feature;
    }

    private static Transform CreatePoint(Transform parent, string pointName, Vector3 worldPosition)
    {
        GameObject point = new GameObject(pointName);
        point.transform.SetParent(parent, true);
        point.transform.position = worldPosition;
        return point.transform;
    }

    private GameObject CreateFeaturePart(
        Transform parent,
        string partName,
        PrimitiveType primitiveType,
        Vector3 localPosition,
        Vector3 localScale,
        Color color)
    {
        GameObject part = GameObject.CreatePrimitive(primitiveType);
        part.name = partName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        Collider partCollider = part.GetComponent<Collider>();
        if (partCollider != null)
        {
            partCollider.enabled = false;
        }

        SetColor(part.GetComponent<Renderer>(), color);
        return part;
    }

    private static void SetColor(Renderer targetRenderer, Color color)
    {
        if (targetRenderer == null)
        {
            return;
        }

        MaterialPropertyBlock properties = new MaterialPropertyBlock();
        targetRenderer.GetPropertyBlock(properties);
        properties.SetColor("_BaseColor", color);
        properties.SetColor("_Color", color);
        targetRenderer.SetPropertyBlock(properties);
    }
}
