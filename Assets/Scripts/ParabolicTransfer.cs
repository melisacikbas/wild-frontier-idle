using System.Collections;
using UnityEngine;

public class ParabolicTransfer : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float flightDuration = 0.55f;
    [SerializeField, Min(0f)] private float arcHeight = 1.1f;
    [SerializeField] private AnimationCurve movementCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField, Min(0f)] private float rotationDegrees = 720f;

    public float FlightDuration => Mathf.Max(0.01f, flightDuration);

    public IEnumerator Animate(
        Transform movingObject,
        Transform target,
        Vector3 targetLocalPosition,
        Quaternion startRotation)
    {
        if (movingObject == null || target == null)
        {
            yield break;
        }

        float duration = FlightDuration;
        float elapsed = 0f;
        Vector3 startPosition = movingObject.position;

        while (elapsed < duration)
        {
            if (movingObject == null || target == null)
            {
                yield break;
            }

            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float easedProgress = movementCurve != null
                ? Mathf.Clamp01(movementCurve.Evaluate(progress))
                : progress;

            movingObject.position = Vector3.Lerp(
                startPosition,
                target.TransformPoint(targetLocalPosition),
                easedProgress) + Vector3.up * (Mathf.Sin(progress * Mathf.PI) * arcHeight);
            movingObject.rotation = startRotation
                                    * Quaternion.Euler(0f, rotationDegrees * easedProgress, 0f);
            yield return null;
        }

        if (movingObject != null && target != null)
        {
            movingObject.position = target.TransformPoint(targetLocalPosition);
            movingObject.rotation = target.rotation;
        }
    }
}
