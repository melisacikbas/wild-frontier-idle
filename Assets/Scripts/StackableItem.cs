using System;
using System.Collections;
using UnityEngine;

public enum StackableResourceType
{
    Any,
    Meat,
    Currency,
    CookedMeat
}

public class StackableItem : MonoBehaviour
{
    [SerializeField] private StackableResourceType resourceType = StackableResourceType.Meat;
    [SerializeField, Min(1)] private int currencyValue = 1;
    [SerializeField, Min(0.01f)] private float stackFollowSmoothTime = 0.09f;
    [SerializeField, Min(0f)] private float stackRotationSpeed = 14f;
    [SerializeField, Min(0f)] private float stackLeanDegrees = 7f;
    [SerializeField, Min(0f)] private float spawnBounceHeight = 0.28f;
    [SerializeField, Min(0.01f)] private float spawnBounceDuration = 0.22f;
    public event Action<StackableItem> Collected;

    public StackableResourceType ResourceType => resourceType;
    public int CurrencyValue => Mathf.Max(1, currencyValue);
    public bool CanBePickedUp => !isCollecting;
    public bool IsSettled => isStacked && movementRoutine == null;

    private bool isCollecting;
    private bool isStacked;
    private Coroutine movementRoutine;
    private Coroutine bounceRoutine;
    private Collider[] itemColliders;
    private Renderer[] itemRenderers;
    private Rigidbody itemRigidbody;
    private bool[] initialColliderStates;
    private MaterialPropertyBlock propertyBlock;
    private Transform stackTarget;
    private Vector3 stackLocalPosition;
    private Vector3 stackPositionVelocity;

    private void Awake()
    {
        itemColliders = GetComponents<Collider>();
        initialColliderStates = new bool[itemColliders.Length];
        for (int i = 0; i < itemColliders.Length; i++)
        {
            initialColliderStates[i] = itemColliders[i].enabled;
        }

        itemRenderers = GetComponentsInChildren<Renderer>(true);
        itemRigidbody = GetComponent<Rigidbody>();
        propertyBlock = new MaterialPropertyBlock();
    }

    private void LateUpdate()
    {
        if (!isStacked || stackTarget == null)
        {
            return;
        }

        Vector3 targetPosition = stackTarget.TransformPoint(stackLocalPosition);
        transform.position = Vector3.SmoothDamp(
            transform.position,
            targetPosition,
            ref stackPositionVelocity,
            stackFollowSmoothTime,
            Mathf.Infinity,
            Time.deltaTime);

        Vector3 lag = targetPosition - transform.position;
        Quaternion lean = Quaternion.Euler(
            -Mathf.Clamp(lag.z * stackLeanDegrees, -stackLeanDegrees, stackLeanDegrees),
            0f,
            Mathf.Clamp(lag.x * stackLeanDegrees, -stackLeanDegrees, stackLeanDegrees));
        Quaternion targetRotation = stackTarget.rotation * lean;
        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            1f - Mathf.Exp(-stackRotationSpeed * Time.deltaTime));
    }

    public void SetResourceType(StackableResourceType type, int value = 1)
    {
        resourceType = type;
        currencyValue = Mathf.Max(1, value);

        bool applyTint = type == StackableResourceType.Currency
                         || type == StackableResourceType.CookedMeat;
        Color tint = type == StackableResourceType.Currency
            ? new Color(1f, 0.72f, 0.18f)
            : new Color(0.58f, 0.27f, 0.13f);
        foreach (Renderer itemRenderer in itemRenderers)
        {
            if (applyTint)
            {
                itemRenderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor("_BaseColor", tint);
                propertyBlock.SetColor("_Color", tint);
                itemRenderer.SetPropertyBlock(propertyBlock);
            }
            else
            {
                itemRenderer.SetPropertyBlock(null);
            }
        }
    }

    public void PlaySpawnBounce()
    {
        if (bounceRoutine == null && !isCollecting)
        {
            bounceRoutine = StartCoroutine(SpawnBounce());
        }
    }

    public void PlaySpawnArc(Vector3 startPosition, Vector3 landingPosition, float arcHeight, float duration)
    {
        if (bounceRoutine != null)
        {
            StopCoroutine(bounceRoutine);
        }

        isCollecting = true;
        transform.position = startPosition;
        foreach (Collider itemCollider in itemColliders)
        {
            itemCollider.enabled = false;
        }

        bounceRoutine = StartCoroutine(SpawnArc(startPosition, landingPosition, arcHeight, duration));
    }

    public void SetCurrencyValue(int value)
    {
        currencyValue = Mathf.Max(1, value);
    }

    public bool CollectTo(
        Transform target,
        Vector3 localPosition,
        ParabolicTransfer transfer,
        bool playFeedback = true)
    {
        if (isCollecting || target == null)
        {
            return false;
        }

        if (transfer == null)
        {
            Debug.LogError("StackableItem cannot collect without a ParabolicTransfer component.", this);
            return false;
        }

        isCollecting = true;
        isStacked = false;
        stackTarget = target;
        stackLocalPosition = localPosition;
        transform.SetParent(null, true);
        if (bounceRoutine != null)
        {
            StopCoroutine(bounceRoutine);
            bounceRoutine = null;
        }

        foreach (Collider itemCollider in itemColliders)
        {
            itemCollider.enabled = false;
        }

        if (itemRigidbody != null)
        {
            itemRigidbody.isKinematic = true;
            itemRigidbody.detectCollisions = false;
        }

        if (playFeedback)
        {
            FeedbackEvents.ReportItemCollected(this, target);
        }
        Collected?.Invoke(this);
        movementRoutine = StartCoroutine(MoveAlongArc(transfer, target, localPosition, true, false));
        return true;
    }

    public bool DeliverTo(
        Transform deliveryPoint,
        Vector3 localPosition,
        ParabolicTransfer transfer)
    {
        if (!isCollecting || deliveryPoint == null)
        {
            return false;
        }

        if (transfer == null)
        {
            Debug.LogError("StackableItem cannot deliver without a ParabolicTransfer component.", this);
            return false;
        }

        if (movementRoutine != null)
        {
            StopCoroutine(movementRoutine);
        }

        isStacked = false;
        stackTarget = null;
        transform.SetParent(null, true);
        movementRoutine = StartCoroutine(MoveAlongArc(transfer, deliveryPoint, localPosition, false, false));
        return true;
    }

    public bool DeliverToPickupShelf(
        Transform shelf,
        Vector3 localPosition,
        ParabolicTransfer transfer)
    {
        if (!isCollecting || shelf == null)
        {
            return false;
        }

        if (transfer == null)
        {
            Debug.LogError("StackableItem cannot reach a pickup shelf without a ParabolicTransfer component.", this);
            return false;
        }

        if (movementRoutine != null)
        {
            StopCoroutine(movementRoutine);
        }

        isStacked = false;
        stackTarget = null;
        transform.SetParent(null, true);
        movementRoutine = StartCoroutine(MoveAlongArc(transfer, shelf, localPosition, false, true));
        return true;
    }

    public void SetStackPosition(Transform target, Vector3 localPosition)
    {
        if (target == null)
        {
            return;
        }

        stackTarget = target;
        stackLocalPosition = localPosition;
    }

    public void SetShelfStackPosition(Transform target, Vector3 localPosition)
    {
        if (target == null)
        {
            return;
        }

        if (movementRoutine != null)
        {
            StopCoroutine(movementRoutine);
            movementRoutine = null;
        }

        stackTarget = target;
        stackLocalPosition = localPosition;
        isStacked = true;
        stackPositionVelocity = Vector3.zero;
    }

    public bool ReturnToStack(
        Transform target,
        Vector3 localPosition,
        ParabolicTransfer transfer)
    {
        if (target == null)
        {
            return false;
        }

        if (transfer == null)
        {
            Debug.LogError("StackableItem cannot return to its stack without a ParabolicTransfer component.", this);
            return false;
        }

        if (movementRoutine != null)
        {
            StopCoroutine(movementRoutine);
        }

        stackTarget = target;
        stackLocalPosition = localPosition;
        isCollecting = true;
        isStacked = false;
        transform.SetParent(null, true);
        stackPositionVelocity = Vector3.zero;
        movementRoutine = StartCoroutine(MoveAlongArc(transfer, target, localPosition, true, false));
        return true;
    }

    private IEnumerator MoveAlongArc(
        ParabolicTransfer transfer,
        Transform target,
        Vector3 localPosition,
        bool joiningStack,
        bool enablePickupAfterDelivery)
    {
        yield return transfer.Animate(transform, target, localPosition, transform.rotation);

        if (target == null)
        {
            Destroy(gameObject);
            movementRoutine = null;
            yield break;
        }

        if (joiningStack)
        {
            transform.SetParent(null, true);
            transform.position = target.TransformPoint(localPosition);
            isStacked = true;
            stackTarget = target;
            stackLocalPosition = localPosition;
            stackPositionVelocity = Vector3.zero;
        }
        else
        {
            transform.SetParent(target, true);
            transform.localPosition = localPosition;
            transform.rotation = target.rotation;
            isStacked = true;
            stackTarget = target;
            stackLocalPosition = localPosition;
            stackPositionVelocity = Vector3.zero;
            if (enablePickupAfterDelivery)
            {
                isCollecting = false;
                RestorePickupColliders();
                if (itemRigidbody != null)
                {
                    itemRigidbody.isKinematic = true;
                    itemRigidbody.detectCollisions = true;
                }
            }
        }

        movementRoutine = null;
        FeedbackEvents.ReportItemArrived(this);
    }

    private void RestorePickupColliders()
    {
        for (int i = 0; i < itemColliders.Length; i++)
        {
            itemColliders[i].enabled = initialColliderStates[i];
        }
    }

    private IEnumerator SpawnBounce()
    {
        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        float elapsed = 0f;

        while (elapsed < spawnBounceDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / spawnBounceDuration);
            transform.position = startPosition
                                 + Vector3.up * (Mathf.Sin(progress * Mathf.PI) * spawnBounceHeight);
            transform.rotation = startRotation * Quaternion.Euler(0f, 360f * progress, 0f);
            yield return null;
        }

        transform.position = startPosition;
        transform.rotation = startRotation;
        bounceRoutine = null;
    }

    private IEnumerator SpawnArc(Vector3 startPosition, Vector3 landingPosition, float arcHeight, float duration)
    {
        Quaternion startRotation = transform.rotation;
        float elapsed = 0f;
        duration = Mathf.Max(0.05f, duration);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float arc = Mathf.Sin(progress * Mathf.PI) * Mathf.Max(0f, arcHeight);
            transform.position = Vector3.Lerp(startPosition, landingPosition, progress) + Vector3.up * arc;
            transform.rotation = startRotation
                                 * Quaternion.Euler(360f * progress, 540f * progress, 220f * progress);
            yield return null;
        }

        transform.position = landingPosition;
        transform.rotation = startRotation * Quaternion.Euler(360f, 540f, 220f);
        isCollecting = false;
        RestorePickupColliders();
        bounceRoutine = null;
        PlaySpawnBounce();
    }

}
