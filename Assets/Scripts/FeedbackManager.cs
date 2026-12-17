using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

public static class FeedbackEvents
{
    public static event Action<Transform> TargetHit;
    public static event Action<StackableItem, Transform> ItemCollected;
    public static event Action<StackableItem> ItemArrived;
    public static event Action<Transform, bool> ZoneUnlocked;
    public static event Action<Vector3, int> ItemSold;
    public static event Action<Text, int, string, bool> HudCounterChanged;
    public static event Action<Transform, bool> StackCapacityChanged;
    public static event Action<Transform, int> UpgradePaid;

    public static void ReportTargetHit(Transform target)
    {
        TargetHit?.Invoke(target);
    }

    public static void ReportItemCollected(StackableItem item, Transform recipient)
    {
        ItemCollected?.Invoke(item, recipient);
    }

    public static void ReportItemArrived(StackableItem item)
    {
        ItemArrived?.Invoke(item);
    }

    public static void ReportZoneUnlocked(Transform target, bool animateScale = true)
    {
        ZoneUnlocked?.Invoke(target, animateScale);
    }

    public static void ReportItemSold(Vector3 position, int reward)
    {
        ItemSold?.Invoke(position, reward);
    }

    public static void ReportHudCounterChanged(Text target, int value, string prefix, bool animate)
    {
        if (HudCounterChanged == null)
        {
            if (target != null)
            {
                target.text = prefix + value;
            }

            return;
        }

        HudCounterChanged.Invoke(target, value, prefix, animate);
    }

    public static void ReportStackCapacityChanged(Transform stackPoint, bool isFull)
    {
        StackCapacityChanged?.Invoke(stackPoint, isFull);
    }

    public static void ReportUpgradePaid(Transform pad, int amount)
    {
        UpgradePaid?.Invoke(pad, amount);
    }
}

public class FeedbackManager : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float hitFlashDuration = 0.12f;
    [SerializeField, Min(0.01f)] private float hitPunchDuration = 0.18f;
    [SerializeField, Min(0f)] private float hitPunchScale = 0.12f;
    [SerializeField, Min(0f)] private float itemBounceScale = 0.16f;
    [SerializeField, Min(0.01f)] private float itemBounceDuration = 0.2f;
    [SerializeField, Min(0.01f)] private float zoneRevealDuration = 0.55f;
    [SerializeField, Min(0.01f)] private float cameraShakeDuration = 0.18f;
    [SerializeField, Min(0f)] private float hitShakeAmplitude = 0.35f;
    [SerializeField, Min(0f)] private float unlockShakeAmplitude = 0.8f;
    [SerializeField, Min(0.01f)] private float pitchResetDelay = 1f;
    [SerializeField, Min(0.01f)] private float pitchStep = 0.08f;
    [SerializeField, Min(0.1f)] private float maximumPickupPitch = 1.8f;

    private sealed class FlashState
    {
        public Coroutine Routine;
        public readonly List<Renderer> Renderers = new List<Renderer>();
        public readonly List<MaterialPropertyBlock> OriginalProperties = new List<MaterialPropertyBlock>();
    }

    private sealed class HudCounterState
    {
        public int DisplayedValue;
        public Vector3 BaseScale;
        public Coroutine Routine;
    }

    private static FeedbackManager instance;
    private static Material sharedParticleMaterial;
    private readonly Dictionary<Transform, Coroutine> scaleAnimations = new Dictionary<Transform, Coroutine>();
    private readonly Dictionary<Transform, FlashState> activeFlashes = new Dictionary<Transform, FlashState>();
    private readonly Dictionary<Text, HudCounterState> hudCounters = new Dictionary<Text, HudCounterState>();
    private AudioSource audioSource;
    private AudioClip pickupTone;
    private AudioClip hitTone;
    private AudioClip paymentTone;
    private AudioClip unlockTone;
    private ParticleSystem zoneBurstTemplate;
    private ParticleSystem hitBurstTemplate;
    private CinemachineBasicMultiChannelPerlin cameraNoise;
    private float baseNoiseAmplitude;
    private float baseNoiseFrequency;
    private float nextPickupPitch = 1f;
    private float lastPickupTime = float.NegativeInfinity;
    private float requestedShakeAmplitude;
    private Coroutine cameraShakeRoutine;
    private Transform maxLabel;
    private Transform maxStackPoint;
    private float nextPaymentPitch = 0.9f;
    private float lastPaymentTime = float.NegativeInfinity;

    public static Material SharedParticleMaterial
    {
        get
        {
            if (sharedParticleMaterial != null)
            {
                return sharedParticleMaterial;
            }

            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader == null)
            {
                Debug.LogError("Feedback effects require the URP Particles/Unlit shader.");
                return null;
            }

            sharedParticleMaterial = new Material(particleShader)
            {
                name = "RuntimeFeedbackParticles",
                hideFlags = HideFlags.HideAndDontSave
            };
            return sharedParticleMaterial;
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.volume = 0.18f;
        }

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        pickupTone = CreateTone("FeedbackPickupTone", new[] { 660f, 990f }, 0.1f, 18f, 0.2f);
        hitTone = CreateTone("FeedbackHitTone", new[] { 95f, 150f }, 0.12f, 34f, 0.65f);
        paymentTone = CreateTone("FeedbackPaymentTone", new[] { 1047f, 1568f }, 0.12f, 20f, 0.15f);
        unlockTone = CreateTone("FeedbackUnlockTone", new[] { 523f, 659f, 784f }, 0.34f, 7f, 0.1f);
        zoneBurstTemplate = CreateZoneBurst();
        hitBurstTemplate = CreateHitBurst();
        CacheCameraNoise();
        maximumPickupPitch = Mathf.Max(1f, maximumPickupPitch);
    }

    private void OnEnable()
    {
        FeedbackEvents.TargetHit += HandleTargetHit;
        FeedbackEvents.ItemCollected += HandleItemCollected;
        FeedbackEvents.ItemArrived += HandleItemArrived;
        FeedbackEvents.ZoneUnlocked += HandleZoneUnlocked;
        FeedbackEvents.ItemSold += HandleItemSold;
        FeedbackEvents.HudCounterChanged += HandleHudCounterChanged;
        FeedbackEvents.StackCapacityChanged += HandleStackCapacityChanged;
        FeedbackEvents.UpgradePaid += HandleUpgradePaid;
    }

    private void OnDisable()
    {
        FeedbackEvents.TargetHit -= HandleTargetHit;
        FeedbackEvents.ItemCollected -= HandleItemCollected;
        FeedbackEvents.ItemArrived -= HandleItemArrived;
        FeedbackEvents.ZoneUnlocked -= HandleZoneUnlocked;
        FeedbackEvents.ItemSold -= HandleItemSold;
        FeedbackEvents.HudCounterChanged -= HandleHudCounterChanged;
        FeedbackEvents.StackCapacityChanged -= HandleStackCapacityChanged;
        FeedbackEvents.UpgradePaid -= HandleUpgradePaid;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            if (sharedParticleMaterial != null)
            {
                Destroy(sharedParticleMaterial);
                sharedParticleMaterial = null;
            }
        }

        if (pickupTone != null)
        {
            Destroy(pickupTone);
        }

        if (hitTone != null)
        {
            Destroy(hitTone);
        }

        if (paymentTone != null)
        {
            Destroy(paymentTone);
        }

        if (unlockTone != null)
        {
            Destroy(unlockTone);
        }

        if (hitBurstTemplate != null)
        {
            Destroy(hitBurstTemplate.gameObject);
        }

        if (zoneBurstTemplate != null)
        {
            Destroy(zoneBurstTemplate.gameObject);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (FindAnyObjectByType<FeedbackManager>() == null)
        {
            new GameObject("FeedbackManager").AddComponent<FeedbackManager>();
        }
    }

    private void HandleTargetHit(Transform target)
    {
        if (target == null)
        {
            return;
        }

        PlayScalePulse(target, target.localScale, hitPunchScale, hitPunchDuration);
        PlayHitFlash(target);
        PlayHitBurst(target.position + Vector3.up * 0.25f);
        ShakeCamera(hitShakeAmplitude);
        PlayTone(hitTone, 1f, 0.45f);
    }

    private void HandleItemCollected(StackableItem item, Transform recipient)
    {
        if (item == null)
        {
            return;
        }

        if (Time.time - lastPickupTime > pitchResetDelay)
        {
            nextPickupPitch = 1f;
        }

        lastPickupTime = Time.time;
        audioSource.pitch = nextPickupPitch;
        if (pickupTone != null)
        {
            audioSource.PlayOneShot(pickupTone, 0.55f);
        }

        nextPickupPitch = Mathf.Min(maximumPickupPitch, nextPickupPitch + pitchStep);
        PlayScalePulse(item.transform, item.transform.localScale, 0.12f, itemBounceDuration);
        if (recipient != null && recipient.GetComponentInParent<PlayerStacker>() != null)
        {
            string message = item.ResourceType == StackableResourceType.Currency
                ? "+$" + item.CurrencyValue
                : "+1";
            Color color = item.ResourceType == StackableResourceType.Currency
                ? new Color(1f, 0.78f, 0.24f)
                : new Color(0.9f, 0.97f, 1f);
            CreateFloatingText(item.transform.position, message, color);
        }
    }

    private void HandleItemArrived(StackableItem item)
    {
        if (item != null)
        {
            PlayScalePulse(item.transform, item.transform.localScale, itemBounceScale, itemBounceDuration);
        }
    }

    private void HandleZoneUnlocked(Transform target, bool animateScale)
    {
        if (target == null)
        {
            return;
        }

        if (animateScale)
        {
            PlayZoneReveal(target);
        }

        PlayZoneBurst(target.position + Vector3.up * 0.25f);
        ShakeCamera(unlockShakeAmplitude);
        audioSource.pitch = 1f;
        if (unlockTone != null)
        {
            PlayTone(unlockTone, 1f, 0.55f);
        }
    }

    private void HandleItemSold(Vector3 position, int reward)
    {
        CreateFloatingText(position, "+$" + reward, new Color(1f, 0.78f, 0.24f));
        PlayTone(paymentTone, 0.8f, 0.35f);
    }

    private void HandleUpgradePaid(Transform pad, int amount)
    {
        if (Time.time - lastPaymentTime > pitchResetDelay)
        {
            nextPaymentPitch = 0.9f;
        }

        lastPaymentTime = Time.time;
        PlayTone(paymentTone, nextPaymentPitch, 0.4f);
        nextPaymentPitch = Mathf.Min(1.45f, nextPaymentPitch + 0.045f);
        if (pad != null)
        {
            CreateFloatingText(pad.position + Vector3.up, "-$" + amount, new Color(1f, 0.83f, 0.36f));
        }
    }

    private void HandleHudCounterChanged(Text target, int value, string prefix, bool animate)
    {
        if (target == null)
        {
            return;
        }

        if (!hudCounters.TryGetValue(target, out HudCounterState state))
        {
            state = new HudCounterState
            {
                DisplayedValue = value,
                BaseScale = target.transform.localScale
            };
            hudCounters.Add(target, state);
            target.text = prefix + value;
            return;
        }

        if (state.Routine != null)
        {
            StopCoroutine(state.Routine);
            state.Routine = null;
        }

        target.transform.localScale = state.BaseScale;
        if (!animate)
        {
            state.DisplayedValue = value;
            target.text = prefix + value;
            return;
        }

        state.Routine = StartCoroutine(AnimateHudCounter(target, state, value, prefix));
    }

    private IEnumerator AnimateHudCounter(Text target, HudCounterState state, int targetValue, string prefix)
    {
        int startValue = state.DisplayedValue;
        float elapsed = 0f;
        const float duration = 0.28f;
        while (target != null && elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float eased = progress * progress * (3f - 2f * progress);
            state.DisplayedValue = Mathf.RoundToInt(Mathf.Lerp(startValue, targetValue, eased));
            target.text = prefix + state.DisplayedValue;
            target.transform.localScale = state.BaseScale
                                          * (1f + 0.1f * Mathf.Sin(progress * Mathf.PI));
            yield return null;
        }

        if (target != null)
        {
            state.DisplayedValue = targetValue;
            target.text = prefix + targetValue;
            target.transform.localScale = state.BaseScale;
        }

        state.Routine = null;
    }

    private void HandleStackCapacityChanged(Transform stackPoint, bool isFull)
    {
        if (!isFull)
        {
            maxStackPoint = null;
            if (maxLabel != null)
            {
                maxLabel.gameObject.SetActive(false);
            }

            return;
        }

        if (stackPoint == null)
        {
            return;
        }

        maxStackPoint = stackPoint;
        if (maxLabel == null)
        {
            maxLabel = CreateWorldLabel("MAX", new Color(1f, 0.78f, 0.24f));
        }

        maxLabel.gameObject.SetActive(true);
        if (maxLabel != null)
        {
            StartCoroutine(PulseMaxLabel(maxLabel));
        }
    }

    private IEnumerator PulseMaxLabel(Transform label)
    {
        Vector3 baseScale = label.localScale;
        label.localScale = baseScale * 1.2f;
        float elapsed = 0f;
        while (label != null && elapsed < 0.18f)
        {
            elapsed += Time.unscaledDeltaTime;
            label.localScale = Vector3.Lerp(baseScale * 1.2f, baseScale, elapsed / 0.18f);
            yield return null;
        }

        if (label != null)
        {
            label.localScale = baseScale;
        }
    }

    private void CreateFloatingText(Vector3 position, string message, Color color)
    {
        Transform label = CreateWorldLabel(message, color);
        label.position = position + Vector3.up * 1.15f;
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            label.rotation = mainCamera.transform.rotation;
        }

        StartCoroutine(AnimateFloatingText(label, color));
    }

    private Transform CreateWorldLabel(string message, Color color)
    {
        GameObject canvasObject = new GameObject(
            "WorldFeedback",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        canvas.sortingOrder = 20;
        canvasObject.transform.localScale = Vector3.one * 0.01f;

        GameObject textObject = new GameObject(
            "Label",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Text));
        textObject.transform.SetParent(canvasObject.transform, false);
        Text label = textObject.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 48;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.text = message;
        label.color = color;
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        Outline outline = textObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.08f, 0.1f, 0.13f, 0.95f);
        outline.effectDistance = new Vector2(2f, -2f);
        return canvasObject.transform;
    }

    private IEnumerator AnimateFloatingText(Transform label, Color color)
    {
        Vector3 startPosition = label.position;
        Vector3 baseScale = label.localScale;
        const float duration = 0.72f;
        float elapsed = 0f;
        while (label != null && elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            label.position = startPosition + Vector3.up * (0.65f * progress);
            label.localScale = baseScale * (1f + 0.18f * Mathf.Sin(progress * Mathf.PI));
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                label.rotation = mainCamera.transform.rotation;
            }

            Text text = label.GetComponentInChildren<Text>();
            if (text != null)
            {
                Color faded = color;
                faded.a = 1f - progress;
                text.color = faded;
            }

            yield return null;
        }

        if (label != null)
        {
            Destroy(label.gameObject);
        }
    }

    private void PlayTone(AudioClip clip, float pitch, float volume)
    {
        if (clip == null || audioSource == null)
        {
            return;
        }

        audioSource.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
        audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    private void LateUpdate()
    {
        if (maxLabel == null || maxStackPoint == null)
        {
            return;
        }

        maxLabel.position = maxStackPoint.position + Vector3.up * 1.15f;
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            maxLabel.rotation = mainCamera.transform.rotation;
        }
    }

    private void PlayHitFlash(Transform target)
    {
        if (activeFlashes.TryGetValue(target, out FlashState previous))
        {
            if (previous.Routine != null)
            {
                StopCoroutine(previous.Routine);
            }

            RestoreFlash(previous);
        }

        Transform healthBar = target.Find("HealthBar");
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        FlashState state = new FlashState();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer targetRenderer = renderers[i];
            if (targetRenderer == null
                || (healthBar != null && (targetRenderer.transform == healthBar
                                          || targetRenderer.transform.IsChildOf(healthBar))))
            {
                continue;
            }

            MaterialPropertyBlock original = new MaterialPropertyBlock();
            targetRenderer.GetPropertyBlock(original);
            MaterialPropertyBlock flash = new MaterialPropertyBlock();
            targetRenderer.GetPropertyBlock(flash);
            flash.SetColor("_BaseColor", Color.white);
            flash.SetColor("_Color", Color.white);
            targetRenderer.SetPropertyBlock(flash);
            state.Renderers.Add(targetRenderer);
            state.OriginalProperties.Add(original);
        }

        if (state.Renderers.Count == 0)
        {
            return;
        }

        activeFlashes[target] = state;
        state.Routine = StartCoroutine(ResetHitFlash(target, state));
    }

    private IEnumerator ResetHitFlash(Transform target, FlashState state)
    {
        yield return new WaitForSeconds(Mathf.Max(0.01f, hitFlashDuration));
        RestoreFlash(state);
        if (activeFlashes.TryGetValue(target, out FlashState current) && current == state)
        {
            activeFlashes.Remove(target);
        }
    }

    private static void RestoreFlash(FlashState state)
    {
        for (int i = 0; i < state.Renderers.Count; i++)
        {
            if (state.Renderers[i] != null)
            {
                state.Renderers[i].SetPropertyBlock(state.OriginalProperties[i]);
            }
        }
    }

    private void PlayScalePulse(Transform target, Vector3 baseScale, float amount, float duration)
    {
        StopScaleAnimation(target);
        scaleAnimations[target] = StartCoroutine(ScalePulse(target, baseScale, amount, duration));
    }

    private void PlayZoneReveal(Transform target)
    {
        Vector3 finalScale = target.localScale;
        StopScaleAnimation(target);
        scaleAnimations[target] = StartCoroutine(ScaleOutBack(target, finalScale));
    }

    private void StopScaleAnimation(Transform target)
    {
        if (scaleAnimations.TryGetValue(target, out Coroutine routine))
        {
            StopCoroutine(routine);
            scaleAnimations.Remove(target);
        }
    }

    private IEnumerator ScalePulse(Transform target, Vector3 baseScale, float amount, float duration)
    {
        float elapsed = 0f;
        duration = Mathf.Max(0.01f, duration);
        while (target != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float pulse = Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI);
            target.localScale = baseScale * (1f + amount * pulse);
            yield return null;
        }

        if (target != null)
        {
            target.localScale = baseScale;
        }

        scaleAnimations.Remove(target);
    }

    private IEnumerator ScaleOutBack(Transform target, Vector3 finalScale)
    {
        target.localScale = Vector3.zero;
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, zoneRevealDuration);
        while (target != null && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float eased = 1f + 2.70158f * Mathf.Pow(progress - 1f, 3f)
                          + 1.70158f * Mathf.Pow(progress - 1f, 2f);
            target.localScale = finalScale * eased;
            yield return null;
        }

        if (target != null)
        {
            target.localScale = finalScale;
        }

        scaleAnimations.Remove(target);
    }

    private void ShakeCamera(float amplitude)
    {
        if (cameraNoise == null)
        {
            CacheCameraNoise();
        }

        if (cameraNoise == null)
        {
            return;
        }

        requestedShakeAmplitude = Mathf.Max(requestedShakeAmplitude, amplitude);
        if (cameraShakeRoutine == null)
        {
            cameraShakeRoutine = StartCoroutine(AnimateCameraShake());
        }
    }

    private IEnumerator AnimateCameraShake()
    {
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, cameraShakeDuration);
        while (elapsed < duration && cameraNoise != null)
        {
            elapsed += Time.deltaTime;
            float fade = 1f - Mathf.Clamp01(elapsed / duration);
            cameraNoise.AmplitudeGain = baseNoiseAmplitude + requestedShakeAmplitude * fade;
            cameraNoise.FrequencyGain = Mathf.Max(baseNoiseFrequency, 2f);
            yield return null;
        }

        if (cameraNoise != null)
        {
            cameraNoise.AmplitudeGain = baseNoiseAmplitude;
            cameraNoise.FrequencyGain = baseNoiseFrequency;
        }

        requestedShakeAmplitude = 0f;
        cameraShakeRoutine = null;
    }

    private void CacheCameraNoise()
    {
        cameraNoise = FindAnyObjectByType<CinemachineBasicMultiChannelPerlin>();
        if (cameraNoise != null)
        {
            baseNoiseAmplitude = cameraNoise.AmplitudeGain;
            baseNoiseFrequency = cameraNoise.FrequencyGain;
        }
    }

    private void PlayZoneBurst(Vector3 position)
    {
        if (zoneBurstTemplate == null)
        {
            return;
        }

        ParticleSystem burst = Instantiate(zoneBurstTemplate, position, Quaternion.identity);
        burst.gameObject.SetActive(true);
        burst.Play();
        ParticleSystem.MainModule main = burst.main;
        Destroy(burst.gameObject, main.duration + main.startLifetime.constantMax + 0.1f);
    }

    private void PlayHitBurst(Vector3 position)
    {
        if (hitBurstTemplate == null)
        {
            return;
        }

        ParticleSystem burst = Instantiate(hitBurstTemplate, position, Quaternion.identity);
        burst.gameObject.SetActive(true);
        burst.Play();
        ParticleSystem.MainModule main = burst.main;
        Destroy(burst.gameObject, main.duration + main.startLifetime.constantMax + 0.1f);
    }

    private ParticleSystem CreateHitBurst()
    {
        GameObject burstObject = new GameObject("TargetHitBurstTemplate");
        burstObject.transform.SetParent(transform, false);
        ParticleSystem particles = burstObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.35f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.42f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.09f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.78f, 0.19f, 0.16f, 0.9f),
            new Color(1f, 0.91f, 0.76f, 0.95f));
        main.gravityModifier = 0.55f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.12f;
        particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = SharedParticleMaterial;

        burstObject.SetActive(false);
        return particles;
    }

    private ParticleSystem CreateZoneBurst()
    {
        GameObject burstObject = new GameObject("ZoneUnlockBurstTemplate");
        burstObject.transform.SetParent(transform, false);
        ParticleSystem particles = burstObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.6f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startColor = new Color(1f, 0.76f, 0.25f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.3f;
        particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = SharedParticleMaterial;

        burstObject.SetActive(false);
        return particles;
    }

    private static AudioClip CreateTone(
        string clipName,
        float[] frequencies,
        float duration,
        float decay,
        float noiseAmount)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float wave = 0f;
            for (int frequencyIndex = 0; frequencyIndex < frequencies.Length; frequencyIndex++)
            {
                wave += Mathf.Sin(2f * Mathf.PI * frequencies[frequencyIndex] * time);
            }

            wave /= Mathf.Max(1, frequencies.Length);
            float envelope = Mathf.Exp(-decay * time) * Mathf.Clamp01((duration - time) * 40f);
            float noise = (UnityEngine.Random.value * 2f - 1f)
                          * noiseAmount * Mathf.Exp(-55f * time);
            samples[i] = Mathf.Clamp(wave * envelope * 0.35f + noise, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
