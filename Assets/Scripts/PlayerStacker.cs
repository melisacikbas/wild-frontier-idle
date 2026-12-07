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
    [SerializeField, Min(0.1f)] private float currencyPickupRadius = 1.5f;
    [SerializeField, Min(0.01f)] private float currencyPickupScanInterval = 0.08f;
    [SerializeField] private GameManager gameManager;

    private readonly List<StackableItem> meatItems = new List<StackableItem>();
    private readonly List<StackableItem> currencyItems = new List<StackableItem>();
    private readonly List<StackableItem> currencyCandidates = new List<StackableItem>();
    private int capacityBonus;
    private float nextCurrencyPickupScan;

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
        if (currencyStackPoint == null || StackedItemCount >= Capacity
            || Time.time < nextCurrencyPickupScan)
        {
            return;
        }

        nextCurrencyPickupScan = Time.time + currencyPickupScanInterval;
        currencyCandidates.Clear();

        StackableItem[] items = FindObjectsByType<StackableItem>();
        Vector3 playerPosition = transform.position;
        float radiusSquared = currencyPickupRadius * currencyPickupRadius;
        foreach (StackableItem item in items)
        {
            if (item == null || item.ResourceType != StackableResourceType.Currency
                || !item.CanBePickedUp || !item.CompareTag("Collectible"))
            {
                continue;
            }

            Vector3 offset = item.transform.position - playerPosition;
            offset.y = 0f;
            if (offset.sqrMagnitude <= radiusSquared)
            {
                currencyCandidates.Add(item);
            }
        }

        currencyCandidates.Sort(CompareHeightDescending);
        foreach (StackableItem item in currencyCandidates)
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
    }

    private static int CompareHeightDescending(StackableItem first, StackableItem second)
    {
        return second.transform.position.y.CompareTo(first.transform.position.y);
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

    public void ReturnToStack(StackableItem item)
    {
        if (item == null)
        {
            return;
        }

        RepositionAllStacks();
        List<StackableItem> stack = GetStack(item.ResourceType);
        Transform target = GetStackPoint(item.ResourceType);
        if (stack == null || target == null || StackedItemCount >= Capacity || stack.Contains(item))
        {
            return;
        }

        item.ReturnToStack(target, GetStackPosition(stack.Count), parabolicTransfer);
        stack.Add(item);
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
        item = stack[topIndex];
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
