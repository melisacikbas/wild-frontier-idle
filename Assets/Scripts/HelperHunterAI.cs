using System.Collections.Generic;
using UnityEngine;

public class HelperHunterAI : MonoBehaviour
{
    [SerializeField] private HuntingArea huntingArea;
    [SerializeField] private HunterMeatStorage meatStorage;
    [SerializeField] private PlayerStacker playerStacker;
    [SerializeField] private ParabolicTransfer parabolicTransfer;
    [SerializeField] private Transform carryPoint;
    [SerializeField, Min(0.1f)] private float moveSpeed = 2.2f;
    [SerializeField, Min(0.1f)] private float attackRange = 1.2f;
    [SerializeField, Min(0.05f)] private float attackInterval = 0.65f;
    [SerializeField, Min(1)] private int attackDamage = 1;
    [SerializeField, Min(0.1f)] private float pickupRange = 0.8f;
    [SerializeField, Min(1)] private int carryCapacity = 3;
    [SerializeField, Min(0.1f)] private float storageArrivalRange = 0.55f;
    [SerializeField, Min(0.01f)] private float carryItemSpacing = 0.28f;

    private readonly List<StackableItem> carriedItems = new List<StackableItem>();
    private HuntTarget currentTarget;
    private float nextAttackTime;

    private void Awake()
    {
        EnsureCarryPoint();
        moveSpeed = Mathf.Max(0.1f, moveSpeed);
        attackRange = Mathf.Max(0.1f, attackRange);
        attackInterval = Mathf.Max(0.05f, attackInterval);
        attackDamage = Mathf.Max(1, attackDamage);
        pickupRange = Mathf.Max(0.1f, pickupRange);
        carryCapacity = Mathf.Max(1, carryCapacity);

        if (huntingArea == null)
        {
            huntingArea = FindAnyObjectByType<HuntingArea>();
        }

        if (playerStacker == null)
        {
            playerStacker = FindAnyObjectByType<PlayerStacker>();
        }

        if (parabolicTransfer == null)
        {
            parabolicTransfer = FindAnyObjectByType<ParabolicTransfer>();
        }

        if (meatStorage == null || huntingArea == null || playerStacker == null || parabolicTransfer == null)
        {
            Debug.LogError(
                "HelperHunterAI requires a HuntingArea, HunterMeatStorage, PlayerStacker, and ParabolicTransfer.",
                this);
        }
    }

    private void Update()
    {
        if (huntingArea == null || meatStorage == null || playerStacker == null || parabolicTransfer == null)
        {
            return;
        }

        RemoveDestroyedCarriedItems();
        if (carriedItems.Count > 0
            && (carriedItems.Count >= carryCapacity || meatStorage.FreeCapacity <= carriedItems.Count))
        {
            ReturnToStorage();
            return;
        }

        if (carriedItems.Count == 0 && meatStorage.FreeCapacity == 0)
        {
            currentTarget = null;
            MoveTo(meatStorage.transform.position);
            return;
        }

        StackableItem closestDrop = huntingArea.FindClosestMeatDrop(transform.position);
        if (closestDrop != null)
        {
            currentTarget = null;
            if (IsWithinPlanarRange(closestDrop.transform.position, pickupRange))
            {
                CollectDrop(closestDrop);
            }
            else
            {
                MoveTo(closestDrop.transform.position);
            }

            return;
        }

        if (currentTarget == null || currentTarget.IsDefeated)
        {
            currentTarget = huntingArea.FindClosestTarget(transform.position);
        }

        if (currentTarget == null)
        {
            return;
        }

        if (!IsWithinPlanarRange(currentTarget.transform.position, attackRange))
        {
            MoveTo(currentTarget.transform.position);
            return;
        }

        Face(currentTarget.transform.position);
        if (Time.time >= nextAttackTime)
        {
            nextAttackTime = Time.time + attackInterval;
            currentTarget.ApplyDamage(attackDamage);
        }
    }

    public void Configure(
        HuntingArea area,
        HunterMeatStorage storage,
        PlayerStacker player,
        ParabolicTransfer transfer,
        float travelSpeed,
        float targetAttackRange,
        float targetAttackInterval,
        int targetAttackDamage,
        float meatPickupRange,
        int maxCarryCapacity)
    {
        huntingArea = area;
        meatStorage = storage;
        playerStacker = player;
        parabolicTransfer = transfer;
        moveSpeed = Mathf.Max(0.1f, travelSpeed);
        attackRange = Mathf.Max(0.1f, targetAttackRange);
        attackInterval = Mathf.Max(0.05f, targetAttackInterval);
        attackDamage = Mathf.Max(1, targetAttackDamage);
        pickupRange = Mathf.Max(0.1f, meatPickupRange);
        carryCapacity = Mathf.Max(1, maxCarryCapacity);
    }

    public void IncreaseCarryCapacity(int amount)
    {
        if (amount <= 0)
        {
            Debug.LogError("Hunter carry capacity upgrade must add at least one item.", this);
            return;
        }

        carryCapacity += amount;
    }

    private void CollectDrop(StackableItem item)
    {
        if (item == null || carriedItems.Count >= carryCapacity || !item.CanBePickedUp)
        {
            return;
        }

        Vector3 localPosition = Vector3.up * (carriedItems.Count * carryItemSpacing);
        if (item.CollectTo(carryPoint, localPosition, parabolicTransfer))
        {
            carriedItems.Add(item);
        }
    }

    private void ReturnToStorage()
    {
        if (!IsWithinPlanarRange(meatStorage.transform.position, storageArrivalRange))
        {
            MoveTo(meatStorage.transform.position);
            return;
        }

        for (int i = 0; i < carriedItems.Count;)
        {
            StackableItem item = carriedItems[i];
            if (item == null)
            {
                carriedItems.RemoveAt(i);
                continue;
            }

            if (!meatStorage.TryStore(item))
            {
                break;
            }

            carriedItems.RemoveAt(i);
        }
    }

    private void RemoveDestroyedCarriedItems()
    {
        carriedItems.RemoveAll(item => item == null);
    }

    private void MoveTo(Vector3 destination)
    {
        Face(destination);
        destination.y = transform.position.y;
        transform.position = Vector3.MoveTowards(
            transform.position,
            destination,
            moveSpeed * Time.deltaTime);
    }

    private void Face(Vector3 destination)
    {
        Vector3 direction = destination - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    private bool IsWithinPlanarRange(Vector3 position, float range)
    {
        Vector3 offset = position - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude <= range * range;
    }

    private void EnsureCarryPoint()
    {
        if (carryPoint != null)
        {
            return;
        }

        Transform existingPoint = transform.Find("CarryPoint");
        if (existingPoint != null)
        {
            carryPoint = existingPoint;
            return;
        }

        GameObject point = new GameObject("CarryPoint");
        point.transform.SetParent(transform, false);
        point.transform.localPosition = Vector3.up * 0.9f;
        carryPoint = point.transform;
    }
}
