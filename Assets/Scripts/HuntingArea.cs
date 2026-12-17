using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HuntingArea : MonoBehaviour
{
    [SerializeField] private GameObject targetPrefab;
    [SerializeField] private GameObject meatDropPrefab;
    [SerializeField] private PlayerStacker playerStacker;
    [SerializeField] private Transform huntingFence;
    [SerializeField, Min(1)] private int maxActiveTargets = 4;
    [SerializeField, Min(1)] private int maxActiveMeatDrops = 24;
    [SerializeField, Min(0.1f)] private float respawnDelay = 3f;
    [SerializeField, Min(0.1f)] private float minimumRespawnDelay = 0.5f;
    [SerializeField] private Vector2 areaSize = new Vector2(3.2f, 4f);
    [SerializeField, Min(0.1f)] private float targetHeight = 0.45f;
    [SerializeField, Min(0f)] private float meatDropGroundClearance = 0.02f;
    [SerializeField, Min(0.1f)] private float fallbackTargetSize = 0.75f;
    [SerializeField] private Color fallbackTargetColor = new Color(0.82f, 0.2f, 0.13f);

    private readonly HashSet<HuntTarget> activeTargets = new HashSet<HuntTarget>();
    private readonly Dictionary<HuntTarget, HelperHunterAI> targetAssignments =
        new Dictionary<HuntTarget, HelperHunterAI>();
    private readonly List<HuntTarget> availableTargetCandidates = new List<HuntTarget>();
    private readonly HashSet<StackableItem> activeMeatDrops = new HashSet<StackableItem>();
    private readonly Queue<MeatDropRequest> pendingMeatDrops = new Queue<MeatDropRequest>();
    private Coroutine pendingMeatDropRoutine;
    private bool hasStarted;

    private struct MeatDropRequest
    {
        public Vector3 origin;
        public float scatterRadius;

        public MeatDropRequest(Vector3 dropOrigin, float radius)
        {
            origin = dropOrigin;
            scatterRadius = radius;
        }
    }

    private void Start()
    {
        maxActiveTargets = Mathf.Max(1, maxActiveTargets);
        maxActiveMeatDrops = Mathf.Max(1, maxActiveMeatDrops);
        respawnDelay = Mathf.Max(0.1f, respawnDelay);

        if (playerStacker == null)
        {
            playerStacker = FindAnyObjectByType<PlayerStacker>();
        }

        if (meatDropPrefab == null)
        {
            ResourceSpawner spawner = FindAnyObjectByType<ResourceSpawner>();
            meatDropPrefab = spawner != null ? spawner.ResourcePrefab : null;
        }

        if (playerStacker == null)
        {
            Debug.LogError("HuntingArea could not find a PlayerStacker.", this);
            return;
        }

        if (meatDropPrefab == null)
        {
            Debug.LogError("HuntingArea requires a meat drop prefab or ResourceSpawner.", this);
            return;
        }

        hasStarted = true;
        for (int i = 0; i < maxActiveTargets; i++)
        {
            SpawnTarget();
        }

        StartCoroutine(MaintainTargetPopulation());
    }

    private void OnDestroy()
    {
        foreach (HuntTarget target in activeTargets)
        {
            if (target != null)
            {
                Destroy(target.gameObject);
            }
        }

        foreach (StackableItem item in activeMeatDrops)
        {
            if (item != null)
            {
                item.Collected -= HandleMeatCollected;
            }
        }
    }

    public void NotifyTargetDefeated(HuntTarget target)
    {
        if (target != null)
        {
            activeTargets.Remove(target);
            targetAssignments.Remove(target);
        }
    }

    public void ExpandHuntingArea(
        float sizeMultiplier,
        int additionalTargets,
        float respawnIntervalMultiplier)
    {
        sizeMultiplier = Mathf.Max(1f, sizeMultiplier);
        additionalTargets = Mathf.Max(0, additionalTargets);
        areaSize *= sizeMultiplier;
        maxActiveTargets += additionalTargets;
        respawnDelay = Mathf.Max(
            minimumRespawnDelay,
            respawnDelay * Mathf.Clamp(respawnIntervalMultiplier, 0.1f, 1f));

        Vector3 expandedScale = transform.localScale;
        expandedScale.x *= sizeMultiplier;
        expandedScale.z *= sizeMultiplier;
        transform.localScale = expandedScale;

        if (huntingFence != null)
        {
            Vector3 center = transform.position;
            Vector3 fencePosition = huntingFence.position;
            huntingFence.position = new Vector3(
                center.x + (fencePosition.x - center.x) * sizeMultiplier,
                fencePosition.y,
                center.z + (fencePosition.z - center.z) * sizeMultiplier);
            Vector3 fenceScale = huntingFence.localScale;
            fenceScale.x *= sizeMultiplier;
            fenceScale.z *= sizeMultiplier;
            huntingFence.localScale = fenceScale;
        }

        foreach (HuntTarget target in activeTargets)
        {
            if (target != null)
            {
                target.Initialize(
                    this,
                    playerStacker,
                    transform.position + Vector3.up * targetHeight,
                    areaSize);
            }
        }

        if (!hasStarted)
        {
            return;
        }

        while (activeTargets.Count < maxActiveTargets)
        {
            SpawnTarget();
        }
    }

    public HuntTarget FindTargetForHunter(HelperHunterAI hunter)
    {
        activeTargets.RemoveWhere(target =>
        {
            bool isUnavailable = target == null || target.IsDefeated;
            if (isUnavailable)
            {
                targetAssignments.Remove(target);
            }

            return isUnavailable;
        });
        availableTargetCandidates.Clear();

        foreach (HuntTarget target in activeTargets)
        {
            if (!targetAssignments.TryGetValue(target, out HelperHunterAI assignedHunter)
                || assignedHunter == null || assignedHunter == hunter)
            {
                availableTargetCandidates.Add(target);
            }
        }

        if (availableTargetCandidates.Count == 0)
        {
            return null;
        }

        HuntTarget selectedTarget = availableTargetCandidates[Random.Range(0, availableTargetCandidates.Count)];
        targetAssignments[selectedTarget] = hunter;
        return selectedTarget;
    }

    public void ReleaseTarget(HuntTarget target, HelperHunterAI hunter)
    {
        if (target != null && targetAssignments.TryGetValue(target, out HelperHunterAI assignedHunter)
            && assignedHunter == hunter)
        {
            targetAssignments.Remove(target);
        }
    }

    public StackableItem FindClosestMeatDrop(Vector3 position)
    {
        activeMeatDrops.RemoveWhere(item => item == null);
        StackableItem closestItem = null;
        float closestDistanceSquared = float.MaxValue;

        foreach (StackableItem item in activeMeatDrops)
        {
            if (!item.CanBePickedUp || item.ResourceType != StackableResourceType.Meat)
            {
                continue;
            }

            float distanceSquared = GetPlanarDistanceSquared(position, item.transform.position);
            if (distanceSquared < closestDistanceSquared)
            {
                closestDistanceSquared = distanceSquared;
                closestItem = item;
            }
        }

        return closestItem;
    }

    public void SpawnMeatDrops(Vector3 origin, int dropCount, float scatterRadius)
    {
        if (meatDropPrefab == null)
        {
            Debug.LogError("HuntingArea cannot spawn meat because no prefab is assigned.", this);
            return;
        }

        for (int i = 0; i < dropCount; i++)
        {
            pendingMeatDrops.Enqueue(new MeatDropRequest(origin, scatterRadius));
        }

        if (pendingMeatDropRoutine == null)
        {
            pendingMeatDropRoutine = StartCoroutine(SpawnPendingMeatDrops());
        }
    }

    private float GetGroundHeight(Vector3 position)
    {
        float fallbackHeight = transform.position.y;
        Vector3 rayOrigin = new Vector3(position.x, Mathf.Max(position.y, fallbackHeight) + 10f, position.z);
        if (Physics.Raycast(
                rayOrigin,
                Vector3.down,
                out RaycastHit hit,
                20f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }

        return fallbackHeight;
    }

    private void SpawnTarget()
    {
        if (!isActiveAndEnabled || activeTargets.Count >= maxActiveTargets)
        {
            return;
        }

        Vector3 position = GetRandomPosition();
        GameObject targetObject;
        if (targetPrefab != null)
        {
            targetObject = Instantiate(targetPrefab, position, Quaternion.identity);
        }
        else
        {
            targetObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            targetObject.name = "HuntTarget";
            targetObject.transform.position = position;
            targetObject.transform.localScale = Vector3.one * fallbackTargetSize;
            SetTargetColor(targetObject);
        }

        HuntTarget target = targetObject.GetComponent<HuntTarget>();
        if (target == null)
        {
            target = targetObject.AddComponent<HuntTarget>();
        }

        target.Initialize(this, playerStacker, transform.position + Vector3.up * targetHeight, areaSize);
        targetObject.transform.position = position;
        activeTargets.Add(target);
    }

    private Vector3 GetRandomPosition()
    {
        return transform.position + Vector3.up * targetHeight
               + new Vector3(
                   Random.Range(-areaSize.x * 0.5f, areaSize.x * 0.5f),
                   0f,
                   Random.Range(-areaSize.y * 0.5f, areaSize.y * 0.5f));
    }

    private void SetTargetColor(GameObject targetObject)
    {
        Renderer targetRenderer = targetObject.GetComponent<Renderer>();
        if (targetRenderer == null)
        {
            return;
        }

        MaterialPropertyBlock properties = new MaterialPropertyBlock();
        targetRenderer.GetPropertyBlock(properties);
        properties.SetColor("_BaseColor", fallbackTargetColor);
        properties.SetColor("_Color", fallbackTargetColor);
        targetRenderer.SetPropertyBlock(properties);
    }

    private IEnumerator MaintainTargetPopulation()
    {
        while (isActiveAndEnabled)
        {
            yield return new WaitForSeconds(respawnDelay);
            activeTargets.RemoveWhere(target => target == null || target.IsDefeated);
            while (activeTargets.Count < maxActiveTargets)
            {
                SpawnTarget();
            }
        }
    }

    private IEnumerator SpawnPendingMeatDrops()
    {
        while (isActiveAndEnabled && pendingMeatDrops.Count > 0)
        {
            activeMeatDrops.RemoveWhere(item => item == null);
            if (activeMeatDrops.Count >= maxActiveMeatDrops)
            {
                yield return new WaitForSeconds(0.25f);
                continue;
            }

            SpawnMeatDrop(pendingMeatDrops.Dequeue());
            yield return null;
        }

        pendingMeatDropRoutine = null;
    }

    private void SpawnMeatDrop(MeatDropRequest request)
    {
        Vector2 scatter = Random.insideUnitCircle * request.scatterRadius;
        Vector3 position = new Vector3(
            request.origin.x + scatter.x,
            transform.position.y,
            request.origin.z + scatter.y);
        float groundY = GetGroundHeight(position);
        GameObject drop = Instantiate(
            meatDropPrefab,
            new Vector3(position.x, groundY, position.z),
            Quaternion.identity);
        drop.name = "MeatDrop";
        drop.tag = "Collectible";

        StackableItem item = drop.GetComponent<StackableItem>();
        if (item == null)
        {
            Debug.LogError("Meat drop prefab must contain a StackableItem component.", drop);
            Destroy(drop);
            return;
        }

        SnapItemToGround(drop, groundY);
        item.SetResourceType(StackableResourceType.Meat);
        item.Collected += HandleMeatCollected;
        activeMeatDrops.Add(item);
        Vector3 landingPosition = drop.transform.position;
        Vector3 startPosition = new Vector3(
            request.origin.x,
            Mathf.Max(landingPosition.y + 0.75f, request.origin.y + 0.4f),
            request.origin.z);
        item.PlaySpawnArc(startPosition, landingPosition, 0.5f, 0.42f);
    }

    private void SnapItemToGround(GameObject item, float groundY)
    {
        Collider[] colliders = item.GetComponentsInChildren<Collider>();
        float lowestPoint = float.PositiveInfinity;
        foreach (Collider itemCollider in colliders)
        {
            if (itemCollider.enabled)
            {
                lowestPoint = Mathf.Min(lowestPoint, itemCollider.bounds.min.y);
            }
        }

        if (float.IsPositiveInfinity(lowestPoint))
        {
            Renderer[] renderers = item.GetComponentsInChildren<Renderer>();
            foreach (Renderer itemRenderer in renderers)
            {
                lowestPoint = Mathf.Min(lowestPoint, itemRenderer.bounds.min.y);
            }
        }

        if (float.IsPositiveInfinity(lowestPoint))
        {
            lowestPoint = item.transform.position.y - 0.2f;
        }

        item.transform.position += Vector3.up * (groundY + meatDropGroundClearance - lowestPoint);
        Rigidbody itemBody = item.GetComponent<Rigidbody>();
        if (itemBody != null)
        {
            if (!itemBody.isKinematic)
            {
                itemBody.linearVelocity = Vector3.zero;
                itemBody.angularVelocity = Vector3.zero;
            }

            itemBody.isKinematic = true;
        }
    }

    private void HandleMeatCollected(StackableItem item)
    {
        if (item != null)
        {
            item.Collected -= HandleMeatCollected;
            activeMeatDrops.Remove(item);
        }
    }

    private static float GetPlanarDistanceSquared(Vector3 first, Vector3 second)
    {
        first.y = 0f;
        second.y = 0f;
        return (first - second).sqrMagnitude;
    }
}
