using UnityEngine;

public class FootstepDust : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float stepDistance = 0.58f;
    [SerializeField, Min(0.01f)] private float minimumSpeed = 0.35f;
    [SerializeField, Min(1)] private int particlesPerStep = 3;

    private ParticleSystem dust;
    private Vector3 previousPosition;
    private float distanceSinceStep;
    private float nextEmissionTime;

    private void Awake()
    {
        previousPosition = transform.position;
        CreateDustSystem();
    }

    private void Update()
    {
        Vector3 movement = transform.position - previousPosition;
        previousPosition = transform.position;
        movement.y = 0f;
        float distance = movement.magnitude;
        if (distance / Mathf.Max(Time.deltaTime, 0.001f) < minimumSpeed || distance > 1f)
        {
            distanceSinceStep = 0f;
            return;
        }

        distanceSinceStep += distance;
        if (distanceSinceStep < stepDistance || dust == null)
        {
            return;
        }

        distanceSinceStep %= stepDistance;
        EmitDust();
    }

    public void OnFootstep()
    {
        EmitDust();
    }

    private void EmitDust()
    {
        if (dust == null || Time.time < nextEmissionTime)
        {
            return;
        }

        nextEmissionTime = Time.time + 0.12f;
        dust.transform.position = transform.position + Vector3.up * 0.025f;
        dust.Emit(particlesPerStep);
    }

    private void CreateDustSystem()
    {
        GameObject dustObject = new GameObject("FootstepSnowDust");
        dustObject.transform.SetParent(transform, false);
        dust = dustObject.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = dust.main;
        main.loop = true;
        main.playOnAwake = false;
        main.maxParticles = 24;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.1f);
        main.startColor = new Color(0.82f, 0.92f, 1f, 0.75f);
        main.gravityModifier = 0.12f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = dust.emission;
        emission.rateOverTime = 0f;
        ParticleSystem.ShapeModule shape = dust.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 22f;
        shape.radius = 0.08f;
        dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = FeedbackManager.SharedParticleMaterial;
        dust.Play();
    }
}
