using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DeliveryZone : MonoBehaviour
{
    private const float FallbackCustomerHalfHeight = 0.85f;

    [SerializeField] private PlayerStacker playerStacker;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private ParabolicTransfer parabolicTransfer;
    [SerializeField] private GameObject currencyPrefab;
    [SerializeField] private GameObject customerPrefab;
    [SerializeField] private StackableResourceType saleResourceType = StackableResourceType.Meat;
    [SerializeField] private bool autoCollectFromPlayer = true;
    [SerializeField] private Transform customerEntryPoint;
    [SerializeField] private Transform customerSpawnPoint;
    [SerializeField] private Transform customerExitPoint;
    [SerializeField] private ParticleSystem satisfactionEffect;
    [SerializeField, Min(0.01f)] private float deliveryRadius = 1.8f;
    [SerializeField, Min(0f)] private float delayBetweenItems = 0.04f;
    [SerializeField, Min(0.01f)] private float itemSpacing = 0.38f;
    [SerializeField, Min(0.01f)] private float customerServiceDuration = 1.1f;
    [SerializeField, Min(1)] private int initialCustomerCount = 3;
    [SerializeField, Min(0.01f)] private float initialCustomerSpacing = 0.45f;
    [SerializeField, Min(0.1f)] private float customerArrivalInterval = 2.8f;
    [SerializeField, Min(0.1f)] private float customerWalkSpeed = 1.6f;
    [SerializeField, Min(1)] private int maximumWaitingCustomers = 6;
    [SerializeField, Min(0.1f)] private float customerQueueSpacing = 0.95f;
    [SerializeField, Min(0f)] private float currencyStackOffset = 1.1f;
    [SerializeField, Min(0.01f)] private float currencyStackSpacing = 0.32f;
    [SerializeField, Min(1)] private int rewardPerItem = 10;
    [SerializeField, Min(1)] private int initialCounterCapacity = 8;
    [SerializeField] private bool cashierEnabled;
    [SerializeField] private GameObject cashierCharacter;

    private readonly Queue<StackableItem> waitingForService = new Queue<StackableItem>();
    private readonly List<Transform> waitingCustomers = new List<Transform>();
    private readonly List<StackableItem> counterSlots = new List<StackableItem>();
    private readonly List<StackableItem> currencyBundles = new List<StackableItem>();
    private readonly List<Transform> saleFeedbackTexts = new List<Transform>();
    private readonly HashSet<Transform> spawnedCustomers = new HashSet<Transform>();
    private readonly HashSet<Transform> customersAtQueue = new HashSet<Transform>();
    private readonly Dictionary<Transform, Coroutine> customerMovements = new Dictionary<Transform, Coroutine>();
    private int currentCounterCapacity;
    private int currentSaleReward;
    private bool isDelivering;
    private bool isServing;

    private void Awake()
    {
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

        if (currencyPrefab == null)
        {
            ResourceSpawner spawner = FindAnyObjectByType<ResourceSpawner>();
            currencyPrefab = spawner != null ? spawner.ResourcePrefab : null;
        }

        if (playerStacker == null)
        {
            Debug.LogError("DeliveryZone could not find a PlayerStacker.", this);
        }

        if (gameManager == null)
        {
            Debug.LogError("DeliveryZone could not find a GameManager.", this);
        }

        if (parabolicTransfer == null)
        {
            Debug.LogError("DeliveryZone requires a ParabolicTransfer component.", this);
        }

        if (currencyPrefab == null)
        {
            Debug.LogError("DeliveryZone requires a currency prefab or ResourceSpawner.", this);
        }

        currentCounterCapacity = Mathf.Max(1, initialCounterCapacity);
        currentSaleReward = Mathf.Max(1, rewardPerItem);
        if (cashierCharacter != null)
        {
            cashierCharacter.SetActive(cashierEnabled);
        }
    }

    private void Start()
    {
        StartCoroutine(CustomerArrivalLoop());
    }

    private void Update()
    {
        if (!autoCollectFromPlayer || isDelivering || playerStacker == null || !IsPlayerInRange()
            || FindFirstFreeCounterSlot() < 0
            || !playerStacker.TryTakeNextItem(saleResourceType, out StackableItem item))
        {
            return;
        }

        StartCoroutine(DeliverStack(item));
    }

    private void LateUpdate()
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            return;
        }

        for (int i = saleFeedbackTexts.Count - 1; i >= 0; i--)
        {
            Transform feedback = saleFeedbackTexts[i];
            if (feedback == null)
            {
                saleFeedbackTexts.RemoveAt(i);
                continue;
            }

            feedback.rotation = mainCamera.transform.rotation;
        }
    }

    private void OnDestroy()
    {
        foreach (StackableItem item in currencyBundles)
        {
            if (item != null)
            {
                item.Collected -= HandleCurrencyBundleCollected;
            }
        }

        foreach (Transform customer in spawnedCustomers)
        {
            if (customer != null)
            {
                Destroy(customer.gameObject);
            }
        }
    }

    private bool IsPlayerInRange()
    {
        Vector3 playerPosition = playerStacker.transform.position;
        Vector3 zonePosition = transform.position;
        playerPosition.y = 0f;
        zonePosition.y = 0f;
        return Vector3.Distance(playerPosition, zonePosition) < deliveryRadius;
    }

    private IEnumerator DeliverStack(StackableItem item)
    {
        isDelivering = true;

        while (item != null)
        {
            int slotIndex = FindFirstFreeCounterSlot();
            if (slotIndex < 0)
            {
                break;
            }

            Vector3 localPosition = GetDeliveryPosition(slotIndex);
            if (item.DeliverTo(transform, localPosition, parabolicTransfer))
            {
                if (slotIndex == counterSlots.Count)
                {
                    counterSlots.Add(item);
                }
                else
                {
                    counterSlots[slotIndex] = item;
                }

                waitingForService.Enqueue(item);
                if (!isServing)
                {
                    StartCoroutine(ServeCustomers());
                }
            }
            else
            {
                Debug.LogWarning("StackableItem could not be delivered to the counter.", item);
            }

            if (delayBetweenItems > 0f)
            {
                yield return new WaitForSeconds(delayBetweenItems);
            }

            if (FindFirstFreeCounterSlot() < 0 || playerStacker == null
                || !playerStacker.TryTakeNextItem(saleResourceType, out item))
            {
                break;
            }
        }

        isDelivering = false;
    }

    private IEnumerator ServeCustomers()
    {
        isServing = true;

        while (waitingForService.Count > 0)
        {
            while (waitingForService.Count > 0
                   && (waitingCustomers.Count == 0 || !customersAtQueue.Contains(waitingCustomers[0])))
            {
                yield return null;
            }

            if (waitingForService.Count == 0)
            {
                break;
            }

            while (waitingForService.Count > 0 && !cashierEnabled
                   && (playerStacker == null || !IsPlayerInRange()))
            {
                yield return null;
            }

            if (waitingForService.Count == 0)
            {
                break;
            }

            yield return new WaitForSeconds(customerServiceDuration);

            if (waitingForService.Count == 0 || waitingCustomers.Count == 0)
            {
                continue;
            }

            StackableItem item = waitingForService.Dequeue();
            Transform customer = waitingCustomers[0];
            waitingCustomers.RemoveAt(0);
            RepositionWaitingCustomers();

            if (item == null)
            {
                if (customer != null)
                {
                    MoveCustomerTo(customer, GetCustomerExitPosition(), true);
                }

                continue;
            }

            Vector3 spawnPosition = customer.position;
            MoveCustomerTo(customer, GetCustomerExitPosition(), true);

            if (satisfactionEffect != null)
            {
                satisfactionEffect.transform.position = spawnPosition + Vector3.up;
                satisfactionEffect.Play();
            }
            else
            {
                ShowFallbackFeedback(spawnPosition);
            }

            if (gameManager != null)
            {
                gameManager.RegisterDeliveredItem(currentSaleReward);
            }

            SpawnCurrencyBundle();
            ClearCounterSlot(item);
            Destroy(item.gameObject);
        }

        isServing = false;
    }

    private IEnumerator CustomerArrivalLoop()
    {
        for (int i = 0; i < initialCustomerCount && waitingCustomers.Count < maximumWaitingCustomers; i++)
        {
            SpawnWaitingCustomer();
            if (initialCustomerSpacing > 0f)
            {
                yield return new WaitForSeconds(initialCustomerSpacing);
            }
        }

        while (true)
        {
            yield return new WaitForSeconds(customerArrivalInterval);
            if (waitingCustomers.Count < maximumWaitingCustomers)
            {
                SpawnWaitingCustomer();
            }
        }
    }

    private void SpawnWaitingCustomer()
    {
        if (waitingCustomers.Count >= maximumWaitingCustomers)
        {
            return;
        }

        int queueIndex = waitingCustomers.Count;
        Vector3 entryPosition = GetCustomerEntryPosition();
        GameObject customer;
        if (customerPrefab != null)
        {
            customer = Instantiate(customerPrefab, entryPosition, transform.rotation);
        }
        else
        {
            customer = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            customer.name = "WaitingCustomer";
            customer.transform.position = entryPosition;
            customer.transform.localScale = new Vector3(0.45f, 0.85f, 0.45f);

            Collider customerCollider = customer.GetComponent<Collider>();
            if (customerCollider != null)
            {
                customerCollider.isTrigger = true;
            }

            Renderer customerRenderer = customer.GetComponent<Renderer>();
            if (customerRenderer != null)
            {
                MaterialPropertyBlock properties = new MaterialPropertyBlock();
                customerRenderer.GetPropertyBlock(properties);
                Color color = new Color(0.3f, 0.68f, 0.82f);
                properties.SetColor("_BaseColor", color);
                properties.SetColor("_Color", color);
                customerRenderer.SetPropertyBlock(properties);
            }
        }

        waitingCustomers.Add(customer.transform);
        spawnedCustomers.Add(customer.transform);
        MoveCustomerTo(customer.transform, GetCustomerQueuePosition(queueIndex), false);
    }

    private Vector3 GetCustomerEntryPosition()
    {
        Vector3 position = customerEntryPoint != null
            ? customerEntryPoint.position
            : transform.position + transform.forward * 3f + transform.right * 4f;
        if (customerPrefab == null)
        {
            position.y += FallbackCustomerHalfHeight;
        }

        return position;
    }

    private Vector3 GetCustomerQueuePosition(int index)
    {
        Vector3 firstPosition = customerSpawnPoint != null
            ? customerSpawnPoint.position
            : transform.position - transform.forward * 2f;
        Vector3 position = firstPosition + transform.right * (index * customerQueueSpacing);
        if (customerPrefab == null)
        {
            position.y += FallbackCustomerHalfHeight;
        }

        return position;
    }

    private Vector3 GetCustomerExitPosition()
    {
        Vector3 position = customerExitPoint != null
            ? customerExitPoint.position
            : transform.position + transform.forward * 2f + transform.right * 5f;
        if (customerPrefab == null)
        {
            position.y += FallbackCustomerHalfHeight;
        }

        return position;
    }

    private void RepositionWaitingCustomers()
    {
        for (int i = 0; i < waitingCustomers.Count; i++)
        {
            if (waitingCustomers[i] != null)
            {
                MoveCustomerTo(waitingCustomers[i], GetCustomerQueuePosition(i), false);
            }
        }
    }

    private void MoveCustomerTo(Transform customer, Vector3 destination, bool destroyOnArrival)
    {
        if (customer == null)
        {
            return;
        }

        if (customerMovements.TryGetValue(customer, out Coroutine currentMovement))
        {
            StopCoroutine(currentMovement);
            customerMovements.Remove(customer);
        }

        customersAtQueue.Remove(customer);
        if ((customer.position - destination).sqrMagnitude <= 0.0025f)
        {
            customer.position = destination;
            if (!destroyOnArrival)
            {
                customersAtQueue.Add(customer);
            }

            if (destroyOnArrival)
            {
                customersAtQueue.Remove(customer);
                spawnedCustomers.Remove(customer);
                Destroy(customer.gameObject);
            }

            return;
        }

        customerMovements.Add(customer, StartCoroutine(WalkCustomerTo(customer, destination, destroyOnArrival)));
    }

    private IEnumerator WalkCustomerTo(Transform customer, Vector3 destination, bool destroyOnArrival)
    {
        while (customer != null && (customer.position - destination).sqrMagnitude > 0.0025f)
        {
            Vector3 direction = destination - customer.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f)
            {
                customer.rotation = Quaternion.LookRotation(direction);
            }

            customer.position = Vector3.MoveTowards(
                customer.position,
                destination,
                customerWalkSpeed * Time.deltaTime);
            yield return null;
        }

        if (customer != null)
        {
            customer.position = destination;
            customerMovements.Remove(customer);
            if (destroyOnArrival)
            {
                customersAtQueue.Remove(customer);
                spawnedCustomers.Remove(customer);
                Destroy(customer.gameObject);
            }
            else
            {
                customersAtQueue.Add(customer);
            }
        }
    }

    private void ShowFallbackFeedback(Vector3 position)
    {
        GameObject feedback = new GameObject("SaleFeedback");
        feedback.transform.position = position + Vector3.up * 1.2f;

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            feedback.transform.rotation = mainCamera.transform.rotation;
        }

        TextMesh text = feedback.AddComponent<TextMesh>();
        text.text = "SOLD!";
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontSize = 48;
        text.characterSize = 0.1f;
        text.color = new Color(0.35f, 1f, 0.55f);
        saleFeedbackTexts.Add(feedback.transform);
        Destroy(feedback, 0.45f);
    }

    private void SpawnCurrencyBundle()
    {
        if (currencyPrefab == null)
        {
            return;
        }

        Vector3 localPosition = GetCurrencyPosition(currencyBundles.Count);
        Vector3 position = transform.TransformPoint(localPosition);
        GameObject currency = Instantiate(currencyPrefab, position, transform.rotation);
        StackableItem item = currency.GetComponent<StackableItem>();
        if (item == null)
        {
            Debug.LogError("Currency prefab must contain a StackableItem component.", currency);
            Destroy(currency);
            return;
        }

        currency.name = "CurrencyBundle";
        currency.tag = "Collectible";
        item.SetResourceType(StackableResourceType.Currency, currentSaleReward);
        item.Collected += HandleCurrencyBundleCollected;
        currencyBundles.Add(item);
        RepositionCurrencyBundles();
    }

    private void HandleCurrencyBundleCollected(StackableItem item)
    {
        if (item != null)
        {
            item.Collected -= HandleCurrencyBundleCollected;
            currencyBundles.Remove(item);
        }

        RepositionCurrencyBundles();
    }

    private void RepositionCurrencyBundles()
    {
        for (int i = 0; i < currencyBundles.Count;)
        {
            StackableItem item = currencyBundles[i];
            if (item == null)
            {
                currencyBundles.RemoveAt(i);
                continue;
            }

            item.SetShelfStackPosition(transform, GetCurrencyPosition(i));
            i++;
        }
    }

    private Vector3 GetCurrencyPosition(int index)
    {
        Vector3 worldPosition = transform.position + transform.right * currencyStackOffset
                                + Vector3.up * (0.175f + index * currencyStackSpacing);
        return transform.InverseTransformPoint(worldPosition);
    }

    private int FindFirstFreeCounterSlot()
    {
        for (int i = 0; i < counterSlots.Count; i++)
        {
            if (counterSlots[i] == null)
            {
                return i;
            }
        }

        return counterSlots.Count < currentCounterCapacity ? counterSlots.Count : -1;
    }

    public bool TryAcceptItem(StackableItem item)
    {
        if (item == null || item.ResourceType != saleResourceType || parabolicTransfer == null)
        {
            return false;
        }

        int slotIndex = FindFirstFreeCounterSlot();
        if (slotIndex < 0 || !item.DeliverTo(transform, GetDeliveryPosition(slotIndex), parabolicTransfer))
        {
            return false;
        }

        if (slotIndex == counterSlots.Count)
        {
            counterSlots.Add(item);
        }
        else
        {
            counterSlots[slotIndex] = item;
        }

        waitingForService.Enqueue(item);
        if (!isServing)
        {
            StartCoroutine(ServeCustomers());
        }

        return true;
    }

    public void ConfigureCookedStand(
        int salePrice,
        int counterCapacity,
        int waitingCustomerLimit,
        float arrivalInterval,
        float walkSpeed,
        Transform entryPoint,
        Transform queuePoint,
        Transform exitPoint,
        ParabolicTransfer transfer)
    {
        saleResourceType = StackableResourceType.CookedMeat;
        autoCollectFromPlayer = false;
        rewardPerItem = Mathf.Max(1, salePrice);
        currentSaleReward = rewardPerItem;
        initialCounterCapacity = Mathf.Max(1, counterCapacity);
        currentCounterCapacity = initialCounterCapacity;
        maximumWaitingCustomers = Mathf.Max(1, waitingCustomerLimit);
        customerArrivalInterval = Mathf.Max(0.1f, arrivalInterval);
        customerWalkSpeed = Mathf.Max(0.1f, walkSpeed);
        customerEntryPoint = entryPoint;
        customerSpawnPoint = queuePoint;
        customerExitPoint = exitPoint;
        parabolicTransfer = transfer;
        cashierEnabled = true;
    }

    public void UpgradeStall(int capacityIncrease, int salePriceIncrease)
    {
        if (capacityIncrease < 0 || salePriceIncrease < 0)
        {
            Debug.LogError("Stall upgrades cannot reduce counter capacity or sale price.", this);
            return;
        }

        currentCounterCapacity += capacityIncrease;
        currentSaleReward += salePriceIncrease;
    }

    public void EnableCashier()
    {
        cashierEnabled = true;
        if (cashierCharacter != null)
        {
            cashierCharacter.SetActive(true);
        }

        if (!isServing && waitingForService.Count > 0)
        {
            StartCoroutine(ServeCustomers());
        }
    }

    public void SetCashierCharacter(GameObject character)
    {
        cashierCharacter = character;
        if (cashierCharacter != null)
        {
            cashierCharacter.SetActive(cashierEnabled);
        }
    }

    private void ClearCounterSlot(StackableItem item)
    {
        int slotIndex = counterSlots.IndexOf(item);
        if (slotIndex >= 0)
        {
            counterSlots.RemoveAt(slotIndex);
            RepositionCounterItems();
        }
    }

    private void RepositionCounterItems()
    {
        for (int i = 0; i < counterSlots.Count;)
        {
            StackableItem item = counterSlots[i];
            if (item == null)
            {
                counterSlots.RemoveAt(i);
                continue;
            }

            item.SetShelfStackPosition(transform, GetDeliveryPosition(i));
            i++;
        }
    }

    private Vector3 GetDeliveryPosition(int deliveredIndex)
    {
        int cell = deliveredIndex % 4;
        int layer = deliveredIndex / 4;
        float x = ((cell % 2) - 0.5f) * itemSpacing;
        float z = ((cell / 2) - 0.5f) * itemSpacing;
        float y = 0.675f + layer * itemSpacing;
        Vector3 scale = transform.lossyScale;

        return new Vector3(x / scale.x, y / scale.y, z / scale.z);
    }
}
