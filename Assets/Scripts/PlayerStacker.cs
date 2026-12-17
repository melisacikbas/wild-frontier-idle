using System.Collections.Generic;
using UnityEngine;

public class PlayerStacker : MonoBehaviour
{
    [SerializeField] private Transform stackPoint;
    [SerializeField] private Transform currencyStackPoint;
    [SerializeField] private ParabolicTransfer parabolicTransfer;
    [SerializeField, Min(0.01f)] private float columnOffset = 0.36f;
    [SerializeField, Min(1)] private int maxCapacity = 25;
    [SerializeField, Min(0)] private int capacityBonusPerUpgrade = 5;
    [SerializeField, Min(0.01f)] private float stackSpacing = 0.28f;
    [SerializeField, Min(0.1f)] private float meatPickupRadius = 2.1f;
    [SerializeField, Min(0.1f)] private float currencyPickupRadius = 2.1f;
    [SerializeField, Min(0.01f)] private float currencyPickupScanInterval = 0.05f;
    [SerializeField] private GameManager gameManager;

    private readonly List<StackableItem> meatItems = new List<StackableItem>();
    private readonly List<StackableItem> currencyItems = new List<StackableItem>();
    private readonly List<StackableItem> pickupCandidates = new List<StackableItem>();
    private int capacityBonus;
    private float nextCurrencyPickupScan;
    private bool wasAtCapacity;

    public int Capacity => maxCapacity + capacityBonus;
    public int StackedItemCount => meatItems.Count + currencyItems.Count;

    private void Reset()
    {
        EnsureStackPoints();
    }

    private void Awake()
    {
        EnsureStackPoints();

        if (gameManager == null)
        {
            gameManager = FindAnyObjectByType<GameManager>();
        }

        if (parabolicTransfer == null)
        {
            parabolicTransfer = FindAnyObjectByType<ParabolicTransfer>();
        }

        if (parabolicTransfer == null)
        {
            Debug.LogError("PlayerStacker requires a ParabolicTransfer component.", this);
        }
    }

    private void Start()
    {
        RestoreSavedCurrencyStack();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (stackPoint == null || !other.CompareTag("Collectible"))
        {
            return;
        }

        StackableItem item = other.GetComponent<StackableItem>();
        if (item == null || item.ResourceType != StackableResourceType.Meat)
        {
            return;
        }

        CollectItem(item);
    }

    private void Update()
    {
        RepositionAllStacks();
        bool isAtCapacity = StackedItemCount >= Capacity;
        if (isAtCapacity != wasAtCapacity)
        {
            wasAtCapacity = isAtCapacity;
            FeedbackEvents.ReportStackCapacityChanged(stackPoint, isAtCapacity);
        }

        if (isAtCapacity || Time.time < nextCurrencyPickupScan)
        {
            return;
        }

        nextCurrencyPickupScan = Time.time + currencyPickupScanInterval;
        pickupCandidates.Clear();

        StackableItem[] items = FindObjectsByType<StackableItem>();
        Vector3 playerPosition = transform.position;
        foreach (StackableItem item in items)
        {
            if (item == null || !item.CanBePickedUp || !item.CompareTag("Collectible")
                || (item.ResourceType != StackableResourceType.Meat
                    && item.ResourceType != StackableResourceType.Currency))
            {
                continue;
            }

            Vector3 offset = item.transform.position - playerPosition;
            offset.y = 0f;
            float pickupRadius = item.ResourceType == StackableResourceType.Meat
                ? meatPickupRadius
                : currencyPickupRadius;
            if (offset.sqrMagnitude <= pickupRadius * pickupRadius)
            {
                pickupCandidates.Add(item);
            }
        }

        pickupCandidates.Sort((first, second) =>
        {
            float firstDistance = (first.transform.position - playerPosition).sqrMagnitude;
            float secondDistance = (second.transform.position - playerPosition).sqrMagnitude;
            return firstDistance.CompareTo(secondDistance);
        });
        foreach (StackableItem item in pickupCandidates)
        {
            if (StackedItemCount >= Capacity)
            {
                break;
            }

            CollectItem(item);
        }
    }

    private void CollectItem(StackableItem item)
    {
        if (item == null || !item.CanBePickedUp)
        {
            return;
        }

        RepositionAllStacks();
        List<StackableItem> stack = GetStack(item.ResourceType);
        Transform target = GetStackPoint(item.ResourceType);
        if (stack == null || target == null || StackedItemCount >= Capacity
            || !item.CollectTo(target, GetStackPosition(stack.Count), parabolicTransfer))
        {
            return;
        }

        stack.Add(item);
        gameManager?.RegisterCollectedItem();
        if (item.ResourceType == StackableResourceType.Currency)
        {
            gameManager?.RegisterCollectedCurrency(item.CurrencyValue);
        }
    }

    public bool TryTakeNextItem(out StackableItem item)
    {
        return TryTakeNextItem(StackableResourceType.Any, out item);
    }

    public bool TryTakeNextItem(StackableResourceType type, out StackableItem item)
    {
        RepositionAllStacks();

        if (type == StackableResourceType.Meat)
        {
            return TryTakeTop(meatItems, stackPoint, out item);
        }

        if (type == StackableResourceType.Currency)
        {
            return TryTakeTop(currencyItems, currencyStackPoint, out item);
        }

        StackableItem meatTop = GetTop(meatItems);
        StackableItem currencyTop = GetTop(currencyItems);
        if (meatTop == null && currencyTop == null)
        {
            item = null;
            return false;
        }

        if (currencyTop != null && (meatTop == null
            || currencyTop.transform.position.y > meatTop.transform.position.y))
        {
            return TryTakeTop(currencyItems, currencyStackPoint, out item);
        }

        return TryTakeTop(meatItems, stackPoint, out item);
    }

    public bool ReturnToStack(StackableItem item)
    {
        if (item == null)
        {
            return false;
        }

        RepositionAllStacks();
        List<StackableItem> stack = GetStack(item.ResourceType);
        Transform target = GetStackPoint(item.ResourceType);
        if (stack == null || target == null || StackedItemCount >= Capacity || stack.Contains(item))
        {
            return false;
        }

        if (!item.ReturnToStack(target, GetStackPosition(stack.Count), parabolicTransfer))
        {
            return false;
        }

        stack.Add(item);
        return true;
    }

    public void IncreaseCapacity(int amount = -1)
    {
        int increase = amount < 0 ? capacityBonusPerUpgrade : amount;
        if (increase <= 0)
        {
            Debug.LogError("Capacity upgrade must increase capacity by at least one.", this);
            return;
        }

        capacityBonus += increase;
    }

    private bool TryTakeTop(List<StackableItem> stack, Transform target, out StackableItem item)
    {
        if (stack.Count == 0)
        {
            item = null;
            return false;
        }

        int topIndex = stack.Count - 1;
        StackableItem topItem = stack[topIndex];
        if (topItem == null || !topItem.IsSettled)
        {
            item = null;
            return false;
        }

        item = topItem;
        stack.RemoveAt(topIndex);
        RepositionStack(stack, target);
        return true;
    }

    private static StackableItem GetTop(List<StackableItem> stack)
    {
        return stack.Count > 0 ? stack[stack.Count - 1] : null;
    }

    private List<StackableItem> GetStack(StackableResourceType type)
    {
        if (type == StackableResourceType.Meat)
        {
            return meatItems;
        }

        if (type == StackableResourceType.Currency)
        {
            return currencyItems;
        }

        return null;
    }

    private Transform GetStackPoint(StackableResourceType type)
    {
        if (type == StackableResourceType.Meat)
        {
            return stackPoint;
        }

        return type == StackableResourceType.Currency ? currencyStackPoint : null;
    }

    private Vector3 GetStackPosition(int index)
    {
        return Vector3.up * (index * stackSpacing);
    }

    private void RepositionAllStacks()
    {
        RepositionStack(meatItems, stackPoint);
        RepositionStack(currencyItems, currencyStackPoint);
    }

    private void RepositionStack(List<StackableItem> stack, Transform target)
    {
        for (int i = 0; i < stack.Count;)
        {
            if (stack[i] == null)
            {
                stack.RemoveAt(i);
                continue;
            }

            stack[i].SetStackPosition(target, GetStackPosition(i));
            i++;
        }
    }

    private void EnsureStackPoints()
    {
        if (stackPoint == null)
        {
            stackPoint = FindOrCreateStackPoint("StackPoint", new Vector3(0f, 1.05f, -0.25f));
        }

        if (currencyStackPoint == null)
        {
            Vector3 currencyPosition = stackPoint.localPosition + Vector3.right * columnOffset;
            currencyStackPoint = FindOrCreateStackPoint("CurrencyStackPoint", currencyPosition);
        }
    }

    private void RestoreSavedCurrencyStack()
    {
        if (gameManager == null || gameManager.Currency <= 0)
        {
            return;
        }

        ResourceSpawner spawner = FindAnyObjectByType<ResourceSpawner>();
        GameObject currencyPrefab = spawner != null ? spawner.ResourcePrefab : null;
        if (currencyPrefab == null)
        {
            Debug.LogError(
                "PlayerStacker cannot restore saved currency because no ResourceSpawner currency prefab is available.",
                this);
            return;
        }

        GameObject currencyObject = Instantiate(currencyPrefab, transform.position, transform.rotation);
        currencyObject.name = "RestoredCurrencyBundle";
        currencyObject.tag = "Collectible";
        StackableItem currencyItem = currencyObject.GetComponent<StackableItem>();
        if (currencyItem == null)
        {
            Debug.LogError("The currency prefab must contain a StackableItem component.", currencyObject);
            Destroy(currencyObject);
            return;
        }

        currencyItem.SetResourceType(StackableResourceType.Currency, gameManager.Currency);
        if (!currencyItem.CollectTo(currencyStackPoint, GetStackPosition(0), parabolicTransfer, false))
        {
            Debug.LogError("PlayerStacker could not restore the saved currency bundle to the player stack.", currencyItem);
            Destroy(currencyObject);
            return;
        }

        currencyItems.Add(currencyItem);
    }

    private Transform FindOrCreateStackPoint(string pointName, Vector3 localPosition)
    {
        Transform existingPoint = transform.Find(pointName);
        if (existingPoint != null)
        {
            return existingPoint;
        }

        GameObject point = new GameObject(pointName);
        point.transform.SetParent(transform, false);
        point.transform.localPosition = localPosition;
        return point.transform;
    }
}
