using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ResourceSpawner : MonoBehaviour
{
    [SerializeField] private GameObject resourcePrefab;
    [SerializeField] private StackableResourceType resourceType = StackableResourceType.Meat;
    [SerializeField] private bool spawnResourcesOnStart = true;
    [SerializeField, Min(1)] private int maxActiveResources = 12;
    [SerializeField, Min(0.1f)] private float respawnDelay = 2f;
    [SerializeField] private Vector2 spawnAreaSize = new Vector2(3.2f, 4f);
    [SerializeField, Min(0f)] private float resourceCenterHeight = 0.175f;

    private readonly HashSet<StackableItem> activeResources = new HashSet<StackableItem>();

    public GameObject ResourcePrefab => resourcePrefab;

    private void Start()
    {
        maxActiveResources = Mathf.Max(1, maxActiveResources);
        respawnDelay = Mathf.Max(0.1f, respawnDelay);
        if (resourcePrefab == null)
        {
            Debug.LogError("ResourceSpawner requires a resource prefab.", this);
            return;
        }

        if (!spawnResourcesOnStart)
        {
            return;
        }

        for (int i = 0; i < maxActiveResources; i++)
        {
            SpawnResource();
        }

        StartCoroutine(MaintainResourcePopulation());
    }

    private void SpawnResource()
    {
        RemoveDestroyedResources();

        if (resourcePrefab == null || activeResources.Count >= maxActiveResources)
        {
            return;
        }

        Vector3 position = new Vector3(
            transform.position.x + Random.Range(-spawnAreaSize.x * 0.5f, spawnAreaSize.x * 0.5f),
            transform.position.y + resourceCenterHeight,
            transform.position.z + Random.Range(-spawnAreaSize.y * 0.5f, spawnAreaSize.y * 0.5f));

        GameObject resource = Instantiate(resourcePrefab, position, Quaternion.identity);
        resource.name = "ResourceCrate";
        resource.tag = "Collectible";

        StackableItem item = resource.GetComponent<StackableItem>();
        if (item == null)
        {
            Debug.LogError("Resource prefab must contain a StackableItem component.", resource);
            Destroy(resource);
            return;
        }

        item.SetResourceType(resourceType);
        item.PlaySpawnBounce();
        activeResources.Add(item);
        item.Collected += HandleResourceCollected;
    }

    private void HandleResourceCollected(StackableItem item)
    {
        if (!activeResources.Remove(item))
        {
            return;
        }

        item.Collected -= HandleResourceCollected;
    }

    private IEnumerator MaintainResourcePopulation()
    {
        while (isActiveAndEnabled)
        {
            yield return new WaitForSeconds(respawnDelay);
            RemoveDestroyedResources();
            while (activeResources.Count < maxActiveResources)
            {
                SpawnResource();
                if (activeResources.Count < maxActiveResources)
                {
                    yield return new WaitForSeconds(respawnDelay);
                    RemoveDestroyedResources();
                }
            }
        }
    }

    private void RemoveDestroyedResources()
    {
        activeResources.RemoveWhere(item => item == null);
    }
}
