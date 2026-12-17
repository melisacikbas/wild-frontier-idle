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
    private Animator hunterAnimator;
    private HunterWeapon hunterWeapon;
    private float nextAttackTime;
    private Vector3 returnGatePosition;

    private void Awake()
    {
        EnsureCarryPoint();
        hunterAnimator = GetComponentInChildren<Animator>(true);
        hunterWeapon = GetComponentInChildren<HunterWeapon>(true);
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
        SetMovementAnimation(false);
        if (huntingArea == null || meatStorage == null || playerStacker == null || parabolicTransfer == null)
        {
            return;
        }

        RemoveDestroyedCarriedItems();
        if (carriedItems.Count > 0
            && (carriedItems.Count >= carryCapacity || meatStorage.FreeCapacity <= carriedItems.Count))
        {
            ReleaseCurrentTarget();
            ReturnToStorage();
            return;
        }

        if (carriedItems.Count == 0 && meatStorage.FreeCapacity == 0)
        {
            ReleaseCurrentTarget();
            MoveTo(meatStorage.transform.position);
            return;
        }

        StackableItem closestDrop = huntingArea.FindClosestMeatDrop(transform.position);
        if (closestDrop != null)
        {
            ReleaseCurrentTarget();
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
            ReleaseCurrentTarget();
            currentTarget = huntingArea.FindTargetForHunter(this);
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
            hunterWeapon?.Swing();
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
        int maxCarryCapacity,
        Vector3 gateWaypoint)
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
        returnGatePosition = gateWaypoint;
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

    private void OnDisable()
    {
        ReleaseCurrentTarget();
    }

    private void ReleaseCurrentTarget()
    {
        if (currentTarget != null && huntingArea != null)
        {
            huntingArea.ReleaseTarget(currentTarget, this);
        }

        currentTarget = null;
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
        float arrivalRange = GetStorageArrivalRange();
        if (returnGatePosition.sqrMagnitude > 0.001f
            && !IsWithinPlanarRange(returnGatePosition, arrivalRange))
        {
            MoveTo(returnGatePosition);
            return;
        }

        if (!IsWithinPlanarRange(meatStorage.transform.position, arrivalRange))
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

    private float GetStorageArrivalRange()
    {
        if (meatStorage == null || returnGatePosition.sqrMagnitude <= 0.001f)
        {
            return storageArrivalRange;
        }

        Vector3 gatePosition = returnGatePosition;
        Vector3 storagePosition = meatStorage.transform.position;
        gatePosition.y = 0f;
        storagePosition.y = 0f;
        float gateToStorageDistance = Vector3.Distance(gatePosition, storagePosition);
        return Mathf.Max(storageArrivalRange, gateToStorageDistance * 0.5f + 0.05f);
    }

    private void RemoveDestroyedCarriedItems()
    {
        carriedItems.RemoveAll(item => item == null);
    }

    private void MoveTo(Vector3 destination)
    {
        Face(destination);
        destination.y = transform.position.y;
        SetMovementAnimation(Vector3.Distance(transform.position, destination) > 0.05f);
        transform.position = Vector3.MoveTowards(
            transform.position,
            destination,
            moveSpeed * Time.deltaTime);
    }

    private void SetMovementAnimation(bool moving)
    {
        if (hunterAnimator == null)
        {
            return;
        }

        foreach (AnimatorControllerParameter parameter in hunterAnimator.parameters)
        {
            if (parameter.name == "Speed" && parameter.type == AnimatorControllerParameterType.Float)
            {
                hunterAnimator.SetFloat(parameter.nameHash, moving ? moveSpeed : 0f);
            }
            else if (parameter.name == "MotionSpeed" && parameter.type == AnimatorControllerParameterType.Float)
            {
                hunterAnimator.SetFloat(parameter.nameHash, moving ? 1f : 0f);
            }
        }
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
