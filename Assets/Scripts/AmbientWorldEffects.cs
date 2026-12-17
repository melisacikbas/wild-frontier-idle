using UnityEngine;
using UnityEngine.SceneManagement;

public class AmbientWorldEffects : MonoBehaviour
{
    private void Awake()
    {
        EnsureWarmth("DeliveryZone");
        EnsureWarmth("CampGround");
    }

    private void OnEnable()
    {
        FeedbackEvents.ZoneUnlocked += HandleZoneUnlocked;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        FeedbackEvents.ZoneUnlocked -= HandleZoneUnlocked;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleZoneUnlocked(Transform target, bool animateScale)
    {
        if (animateScale && target != null)
        {
            EnsureWarmth(target);
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureWarmth("DeliveryZone");
        EnsureWarmth("CampGround");
    }

    private void EnsureWarmth(string objectName)
    {
        GameObject target = GameObject.Find(objectName);
        if (target != null)
        {
            EnsureWarmth(target.transform);
        }
    }

    private static void EnsureWarmth(Transform target)
    {
        if (target != null && target.GetComponent<WarmthBeacon>() == null)
        {
            target.gameObject.AddComponent<WarmthBeacon>();
        }
    }

}
