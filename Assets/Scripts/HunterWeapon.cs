using System.Collections;
using UnityEngine;

public class HunterWeapon : MonoBehaviour
{
    [SerializeField] private GameObject weaponPrefab;
    [SerializeField] private Vector3 weaponLocalPosition = new Vector3(0.02f, 0f, 0.04f);
    [SerializeField] private Vector3 weaponLocalEulerAngles = new Vector3(0f, 0f, 90f);
    [SerializeField, Min(0.01f)] private float weaponScale = 0.42f;
    [SerializeField, Min(0.01f)] private float swingDuration = 0.22f;
    [SerializeField, Min(0f)] private float swingAngle = 100f;

    private Animator animator;
    private Transform weaponTransform;
    private Quaternion weaponRestRotation;
    private Coroutine swingRoutine;

    private void Awake()
    {
        AttachWeapon();
    }

    public void Configure(GameObject prefab)
    {
        weaponPrefab = prefab;
        AttachWeapon();
    }

    public void Swing()
    {
        if (weaponTransform == null)
        {
            return;
        }

        if (animator != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.name == "Attack1" && parameter.type == AnimatorControllerParameterType.Trigger)
                {
                    animator.SetTrigger(parameter.nameHash);
                    break;
                }
            }
        }

        if (swingRoutine != null)
        {
            StopCoroutine(swingRoutine);
        }

        swingRoutine = StartCoroutine(AnimateSwing());
    }

    private void AttachWeapon()
    {
        if (weaponPrefab == null)
        {
            return;
        }

        animator = GetComponentInChildren<Animator>(true);
        Transform hand = null;
        if (animator != null && animator.avatar != null && animator.avatar.isHuman)
        {
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        if (hand == null)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "RightHand" || child.name == "Right_Hand")
                {
                    hand = child;
                    break;
                }
            }
        }

        if (hand == null)
        {
            return;
        }

        if (weaponTransform != null && weaponTransform.parent == hand)
        {
            return;
        }

        if (weaponTransform != null)
        {
            Destroy(weaponTransform.gameObject);
        }

        GameObject weapon = Instantiate(weaponPrefab, hand, false);
        weapon.name = "HunterAxe";
        weapon.transform.localPosition = weaponLocalPosition;
        weapon.transform.localRotation = Quaternion.Euler(weaponLocalEulerAngles);
        weapon.transform.localScale = Vector3.one * weaponScale;
        weaponTransform = weapon.transform;
        weaponRestRotation = weaponTransform.localRotation;
    }

    private IEnumerator AnimateSwing()
    {
        float elapsed = 0f;
        while (elapsed < swingDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / swingDuration);
            float angle = Mathf.Sin(progress * Mathf.PI) * swingAngle;
            weaponTransform.localRotation =
                weaponRestRotation * Quaternion.Euler(-angle, 0f, 0f);
            yield return null;
        }

        weaponTransform.localRotation = weaponRestRotation;
        swingRoutine = null;
    }
}
