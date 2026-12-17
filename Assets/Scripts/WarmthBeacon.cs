using UnityEngine;

public class WarmthBeacon : MonoBehaviour
{
    [SerializeField] private Color lightColor = new Color(1f, 0.53f, 0.2f);
    [SerializeField, Min(0f)] private float lightIntensity = 1.35f;
    [SerializeField, Min(0.1f)] private float lightRange = 4.5f;
    [SerializeField, Min(0f)] private float emberRate = 5f;

    private Light warmthLight;
    private ParticleSystem embers;
    private float noiseOffset;

    private void Awake()
    {
        noiseOffset = Random.value * 1000f;
        CreateWarmLight();
        CreateEmbers();
    }

    private void Update()
    {
        if (warmthLight != null)
        {
            warmthLight.transform.position = transform.position + Vector3.up * 1.5f;
            warmthLight.intensity = lightIntensity
                                    * (0.88f + Mathf.PerlinNoise(Time.time * 7f, noiseOffset) * 0.18f);
        }

        if (embers != null)
        {
            embers.transform.position = transform.position + Vector3.up * 0.65f;
        }
    }

    private void OnDestroy()
    {
        if (warmthLight != null)
        {
            Destroy(warmthLight.gameObject);
        }

        if (embers != null)
        {
            Destroy(embers.gameObject);
        }
    }

    private void CreateWarmLight()
    {
        GameObject lightObject = new GameObject("WarmthPointLight");
        warmthLight = lightObject.AddComponent<Light>();
        warmthLight.type = LightType.Point;
        warmthLight.color = lightColor;
        warmthLight.intensity = lightIntensity;
        warmthLight.range = lightRange;
        warmthLight.shadows = LightShadows.None;
        warmthLight.transform.position = transform.position + Vector3.up * 1.5f;
    }

    private void CreateEmbers()
    {
        GameObject emberObject = new GameObject("WarmthEmbers");
        embers = emberObject.AddComponent<ParticleSystem>();
        embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = embers.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.maxParticles = 32;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.11f);
        main.startColor = new Color(1f, 0.67f, 0.3f, 0.8f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = embers.emission;
        emission.rateOverTime = emberRate;
        ParticleSystem.ShapeModule shape = embers.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.22f;

        ParticleSystemRenderer particleRenderer = embers.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.sharedMaterial = FeedbackManager.SharedParticleMaterial;
        embers.transform.position = transform.position + Vector3.up * 0.65f;
        embers.Play();
    }
}
