using System.Collections.Generic;
using UnityEngine;

public class HunterMeatStorage : MonoBehaviour
{
    [SerializeField, Min(1)] private int maxCapacity = 12;
    [SerializeField, Min(0.1f)] private float itemSpacing = 0.42f;
    [SerializeField, Min(0.01f)] private float stackHeight = 0.32f;
    [SerializeField] private ParabolicTransfer parabolicTransfer;

    private readonly List<StackableItem> storedItems = new List<StackableItem>();

    public int FreeCapacity
    {
        get
        {
            RemoveDestroyedItems();
            return Mathf.Max(0, maxCapacity - storedItems.Count);
        }
    }

    private void Awake()
    {
        maxCapacity = Mathf.Max(1, maxCapacity);
        if (parabolicTransfer == null)
        {
            parabolicTransfer = FindAnyObjectByType<ParabolicTransfer>();
        }
    }

    public void Configure(int capacity, ParabolicTransfer transfer, float spacing)
    {
        maxCapacity = Mathf.Max(1, capacity);
        parabolicTransfer = transfer;
        itemSpacing = Mathf.Max(0.1f, spacing);
    }

    public void MultiplyCapacity(float multiplier)
    {
        if (multiplier < 1f)
        {
            Debug.LogError("Hunter meat storage capacity multiplier must be at least one.", this);
            return;
        }

        maxCapacity = Mathf.Max(maxCapacity, Mathf.CeilToInt(maxCapacity * multiplier));
    }

    public bool TryStore(StackableItem item)
    {
        if (item == null || item.ResourceType != StackableResourceType.Meat)
        {
            return false;
        }

        RemoveDestroyedItems();
        if (storedItems.Count >= maxCapacity || parabolicTransfer == null)
        {
            return false;
        }

        int slot = storedItems.Count;
        storedItems.Add(item);
        item.Collected += HandleItemCollected;
        if (item.DeliverToPickupShelf(transform, GetSlotPosition(slot), parabolicTransfer))
        {
            return true;
        }

        item.Collected -= HandleItemCollected;
        storedItems.Remove(item);
        return false;
    }

    private void HandleItemCollected(StackableItem item)
    {
        if (item != null)
        {
            item.Collected -= HandleItemCollected;
            storedItems.Remove(item);
        }

        RepositionStoredItems();
    }

    private void RepositionStoredItems()
    {
        RemoveDestroyedItems();
        for (int i = 0; i < storedItems.Count; i++)
        {
            storedItems[i].SetShelfStackPosition(transform, GetSlotPosition(i));
        }
    }

    private void RemoveDestroyedItems()
    {
        storedItems.RemoveAll(item => item == null);
    }

    private Vector3 GetSlotPosition(int index)
    {
        const int columns = 3;
        const int rows = 2;
        int column = index % columns;
        int row = (index / columns) % rows;
        int layer = index / (columns * rows);
        return new Vector3(
            (column - 1) * itemSpacing,
            0.18f + layer * stackHeight,
            (row - 0.5f) * itemSpacing);
    }

    private void OnDestroy()
    {
        foreach (StackableItem item in storedItems)
        {
            if (item != null)
            {
                item.Collected -= HandleItemCollected;
            }
        }
    }
}
