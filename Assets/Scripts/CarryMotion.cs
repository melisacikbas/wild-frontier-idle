using UnityEngine;

public class CarryMotion : MonoBehaviour
{
    [SerializeField] private PlayerStacker stacker;
    [SerializeField] private Transform visualRoot;
    [SerializeField, Min(0f)] private float maximumLeanAngle = 5f;
    [SerializeField, Min(0f)] private float walkingBobHeight = 0.035f;
    [SerializeField, Min(0.1f)] private float walkingBobFrequency = 10f;

    private Vector3 baseLocalPosition;
    private Quaternion baseLocalRotation;
    private Vector3 previousPosition;
    private bool isWalking;

    private void Awake()
    {
        if (stacker == null)
        {
            stacker = GetComponent<PlayerStacker>();
        }

        if (visualRoot == null)
        {
            SkinnedMeshRenderer characterRenderer = GetComponentInChildren<SkinnedMeshRenderer>();
            if (characterRenderer != null)
            {
                visualRoot = characterRenderer.transform;
            }
        }

        if (visualRoot == null)
        {
            Debug.LogError("CarryMotion requires a visual child transform.", this);
            enabled = false;
            return;
        }

        baseLocalPosition = visualRoot.localPosition;
        baseLocalRotation = visualRoot.localRotation;
        previousPosition = transform.position;
    }

    private void Update()
    {
        Vector3 movement = transform.position - previousPosition;
        previousPosition = transform.position;
        movement.y = 0f;
        isWalking = movement.magnitude / Mathf.Max(Time.deltaTime, 0.001f) > 0.15f;
    }

    private void LateUpdate()
    {
        if (stacker == null || visualRoot == null)
        {
            return;
        }

        float load = stacker.StackedItemCount == 0
            ? 0f
            : Mathf.Clamp01(stacker.StackedItemCount / 8f);
        float cycle = Time.time * walkingBobFrequency;
        float bob = isWalking ? Mathf.Sin(cycle) * walkingBobHeight * load : 0f;
        float sway = isWalking ? Mathf.Sin(cycle * 0.5f) * 1.5f * load : 0f;
        Quaternion loadedRotation = baseLocalRotation
                                    * Quaternion.Euler(maximumLeanAngle * load, 0f, sway);
        visualRoot.localPosition = baseLocalPosition + Vector3.up * bob;
        visualRoot.localRotation = Quaternion.Slerp(
            visualRoot.localRotation,
            loadedRotation,
            1f - Mathf.Exp(-8f * Time.deltaTime));
    }
}
