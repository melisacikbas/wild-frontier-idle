using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CookingStation : MonoBehaviour
{
    [SerializeField] private PlayerStacker playerStacker;
    [SerializeField] private DeliveryZone cookedSalesStand;
    [SerializeField] private ParabolicTransfer parabolicTransfer;
    [SerializeField] private Transform inputPoint;
    [SerializeField, Min(0.1f)] private float inputRadius = 1.8f;
    [SerializeField, Min(0.1f)] private float cookingDuration = 0.8f;
    [SerializeField, Min(1)] private int maximumInputItems = 6;

    private readonly Queue<StackableItem> rawMeatQueue = new Queue<StackableItem>();
    private readonly List<StackableItem> stationItems = new List<StackableItem>();
    private bool isCooking;

    private void Awake()
    {
        inputRadius = Mathf.Max(0.1f, inputRadius);
        cookingDuration = Mathf.Max(0.1f, cookingDuration);
        maximumInputItems = Mathf.Max(1, maximumInputItems);

        if (playerStacker == null)
        {
            playerStacker = FindAnyObjectByType<PlayerStacker>();
        }

        if (parabolicTransfer == null)
        {
            parabolicTransfer = FindAnyObjectByType<ParabolicTransfer>();
        }

        if (playerStacker == null || cookedSalesStand == null
            || parabolicTransfer == null || inputPoint == null)
        {
            Debug.LogError(
                "CookingStation requires a PlayerStacker, cooked sales stand, ParabolicTransfer, and input point.",
                this);
        }
    }

    private void Update()
    {
        if (playerStacker == null || cookedSalesStand == null
            || parabolicTransfer == null || inputPoint == null
            || stationItems.Count >= maximumInputItems
            || !IsPlayerInInputRange()
            || !playerStacker.TryTakeNextItem(StackableResourceType.Meat, out StackableItem rawMeat))
        {
            return;
        }

        if (!rawMeat.DeliverTo(inputPoint, GetInputPosition(stationItems.Count), parabolicTransfer))
        {
            if (!playerStacker.ReturnToStack(rawMeat))
            {
                Debug.LogError("Raw meat could not be returned after the cooking transfer failed.", rawMeat);
            }

            return;
        }

        stationItems.Add(rawMeat);
        rawMeatQueue.Enqueue(rawMeat);
        if (!isCooking)
        {
            StartCoroutine(CookQueue());
        }
    }

    public void Configure(
        PlayerStacker player,
        DeliveryZone salesStand,
        ParabolicTransfer transfer,
        Transform rawInputPoint,
        float depositRadius,
        float cookTime,
        int maxInputItems)
    {
        playerStacker = player;
        cookedSalesStand = salesStand;
        parabolicTransfer = transfer;
        inputPoint = rawInputPoint;
        inputRadius = Mathf.Max(0.1f, depositRadius);
        cookingDuration = Mathf.Max(0.1f, cookTime);
        maximumInputItems = Mathf.Max(1, maxInputItems);
    }

    private IEnumerator CookQueue()
    {
        isCooking = true;
        while (rawMeatQueue.Count > 0)
        {
            StackableItem item = rawMeatQueue.Peek();
            if (item == null)
            {
                rawMeatQueue.Dequeue();
                stationItems.Remove(item);
                continue;
            }

            while (item != null && !item.IsSettled)
            {
                yield return null;
            }

            if (item == null)
            {
                rawMeatQueue.Dequeue();
                stationItems.Remove(item);
                continue;
            }

            yield return new WaitForSeconds(cookingDuration);
            if (item == null)
            {
                rawMeatQueue.Dequeue();
                stationItems.Remove(item);
                continue;
            }

            item.SetResourceType(StackableResourceType.CookedMeat);
            while (item != null && !cookedSalesStand.TryAcceptItem(item))
            {
                yield return new WaitForSeconds(0.25f);
            }

            rawMeatQueue.Dequeue();
            stationItems.Remove(item);
            RepositionInputItems();
        }

        isCooking = false;
    }

    private bool IsPlayerInInputRange()
    {
        Vector3 playerPosition = playerStacker.transform.position;
        Vector3 inputPosition = inputPoint.position;
        playerPosition.y = 0f;
        inputPosition.y = 0f;
        return (playerPosition - inputPosition).sqrMagnitude <= inputRadius * inputRadius;
    }

    private void RepositionInputItems()
    {
        for (int i = 0; i < stationItems.Count; i++)
        {
            if (stationItems[i] != null)
            {
                stationItems[i].SetShelfStackPosition(inputPoint, GetInputPosition(i));
            }
        }
    }

    private static Vector3 GetInputPosition(int index)
    {
        int column = index % 3;
        int layer = index / 3;
        return new Vector3((column - 1) * 0.38f, 0.18f + layer * 0.32f, 0f);
    }
}
