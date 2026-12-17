using System.Collections;
using UnityEngine;

public class HuntTarget : MonoBehaviour
{
    [SerializeField, Min(1)] private int maxHealth = 8;
    [SerializeField, Min(0.1f)] private float attackRange = 1.5f;
    [SerializeField, Min(0.01f)] private float attackInterval = 0.45f;
    [SerializeField, Min(0f)] private float moveSpeed = 1.1f;
    [SerializeField, Min(0.1f)] private float wanderChangeInterval = 1.8f;
    [SerializeField, Min(0)] private int meatDropCount = 3;
    [SerializeField, Min(0f)] private float dropScatterRadius = 0.3f;
    [SerializeField, Min(0f)] private float idleSwayAngle = 1.4f;
    [SerializeField, Min(0.1f)] private float idleSwaySpeed = 1.8f;
    [SerializeField, Min(0.1f)] private float deathAnimationDuration = 3.2f;
    private PlayerStacker playerStacker;
    private HuntingArea huntingArea;
    private Animator targetAnimator;
    private Vector3 wanderCenter;
    private Vector2 wanderAreaSize;
    private Vector3 wanderTarget;
    private Vector3 initialScale;
    private int currentHealth;
    private float nextAttackTime;
    private float nextWanderChangeTime;
    private bool isDefeated;
    private Transform healthBar;
    private Transform healthFill;
    private float idleSwayPhase;

    public bool IsDefeated => isDefeated;

    private void Awake()
    {
        initialScale = transform.localScale;
        targetAnimator = GetComponentInChildren<Animator>();
        idleSwayPhase = Random.Range(0f, Mathf.PI * 2f);
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = maxHealth;

        Collider[] colliders = GetComponentsInChildren<Collider>();
        foreach (Collider targetCollider in colliders)
        {
            targetCollider.isTrigger = true;
        }

        CreateHealthBar();
    }

    private void LateUpdate()
    {
        if (healthBar == null)
        {
            return;
        }

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            healthBar.rotation = mainCamera.transform.rotation;
        }
    }

    private void Update()
    {
        if (isDefeated || playerStacker == null)
        {
            return;
        }

        Vector3 playerPosition = playerStacker.transform.position;
        Vector3 offset = playerPosition - transform.position;
        offset.y = 0f;
        if (offset.sqrMagnitude <= attackRange * attackRange)
        {
            SetWalking(false);
            if (offset.sqrMagnitude > 0.001f)
            {
                ApplySway(Quaternion.LookRotation(offset));
            }

            if (Time.time >= nextAttackTime)
            {
                nextAttackTime = Time.time + attackInterval;
                HunterWeapon weapon = playerStacker.GetComponentInChildren<HunterWeapon>();
                weapon?.Swing();
                ApplyDamage(1);
            }

            return;
        }

        if (Time.time >= nextWanderChangeTime || Vector3.Distance(transform.position, wanderTarget) < 0.08f)
        {
            ChooseWanderTarget();
        }

        Vector3 direction = wanderTarget - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
        {
            SetWalking(true);
            ApplySway(Quaternion.LookRotation(direction));
        }
        else
        {
            SetWalking(false);
        }

        transform.position = Vector3.MoveTowards(
            transform.position,
            new Vector3(wanderTarget.x, transform.position.y, wanderTarget.z),
            moveSpeed * Time.deltaTime);
    }

    private void ApplySway(Quaternion facing)
    {
        float sway = Mathf.Sin(Time.time * idleSwaySpeed + idleSwayPhase) * idleSwayAngle;
        transform.rotation = facing * Quaternion.Euler(sway * 0.35f, 0f, sway);
    }

    public void Initialize(
        HuntingArea area,
        PlayerStacker player,
        Vector3 areaCenter,
        Vector2 size)
    {
        huntingArea = area;
        playerStacker = player;
        wanderCenter = areaCenter;
        wanderAreaSize = size;
        ChooseWanderTarget();
    }

    public bool ApplyDamage(int damage)
    {
        if (isDefeated || damage <= 0)
        {
            return false;
        }

        currentHealth = Mathf.Max(0, currentHealth - damage);
        float healthRatio = currentHealth / (float)maxHealth;
        Vector3 healthScale = initialScale * Mathf.Lerp(0.75f, 1f, healthRatio);
        transform.localScale = healthScale;
        UpdateHealthBar(healthRatio);
        if (targetAnimator != null)
        {
            foreach (AnimatorControllerParameter parameter in targetAnimator.parameters)
            {
                if (parameter.name == "Get Hit Front"
                    && parameter.type == AnimatorControllerParameterType.Trigger)
                {
                    targetAnimator.SetTrigger(parameter.nameHash);
                    break;
                }
            }
        }

        FeedbackEvents.ReportTargetHit(transform);

        if (currentHealth == 0)
        {
            Defeat();
        }

        return true;
    }

    private void Defeat()
    {
        if (isDefeated)
        {
            return;
        }

        isDefeated = true;
        SetWalking(false);
        DropMeat();
        if (huntingArea != null)
        {
            huntingArea.NotifyTargetDefeated(this);
        }

        if (SetBooleanParameter("Death", true))
        {
            StartCoroutine(DestroyAfterDeathAnimation());
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private IEnumerator DestroyAfterDeathAnimation()
    {
        yield return new WaitForSeconds(deathAnimationDuration);
        Destroy(gameObject);
    }

    private void SetWalking(bool isWalking)
    {
        SetBooleanParameter("WalkForward", isWalking);
    }

    private bool SetBooleanParameter(string parameterName, bool value)
    {
        if (targetAnimator == null)
        {
            return false;
        }

        foreach (AnimatorControllerParameter parameter in targetAnimator.parameters)
        {
            if (parameter.name == parameterName && parameter.type == AnimatorControllerParameterType.Bool)
            {
                targetAnimator.SetBool(parameter.nameHash, value);
                return true;
            }
        }

        return false;
    }

    private void DropMeat()
    {
        if (huntingArea == null)
        {
            Debug.LogError("HuntTarget cannot drop meat without its HuntingArea.", this);
            return;
        }

        huntingArea.SpawnMeatDrops(transform.position, meatDropCount, dropScatterRadius);
    }

    private void ChooseWanderTarget()
    {
        wanderTarget = wanderCenter + new Vector3(
            Random.Range(-wanderAreaSize.x * 0.5f, wanderAreaSize.x * 0.5f),
            0f,
            Random.Range(-wanderAreaSize.y * 0.5f, wanderAreaSize.y * 0.5f));
        nextWanderChangeTime = Time.time + wanderChangeInterval;
    }

    private void CreateHealthBar()
    {
        GameObject background = GameObject.CreatePrimitive(PrimitiveType.Cube);
        background.name = "HealthBar";
        background.transform.SetParent(transform, false);
        background.transform.localPosition = Vector3.up * (initialScale.y * 0.5f + 0.35f);
        background.transform.localScale = new Vector3(0.8f, 0.12f, 0.04f);
        Collider backgroundCollider = background.GetComponent<Collider>();
        if (backgroundCollider != null)
        {
            Destroy(backgroundCollider);
        }

        SetRendererColor(background.GetComponent<Renderer>(), new Color(0.12f, 0.12f, 0.12f));

        GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fill.name = "HealthFill";
        fill.transform.SetParent(background.transform, false);
        fill.transform.localPosition = new Vector3(0f, 0f, -0.026f);
        fill.transform.localScale = new Vector3(0.92f, 0.62f, 1f);
        Collider fillCollider = fill.GetComponent<Collider>();
        if (fillCollider != null)
        {
            Destroy(fillCollider);
        }

        SetRendererColor(fill.GetComponent<Renderer>(), new Color(0.2f, 0.9f, 0.25f));
        healthBar = background.transform;
        healthFill = fill.transform;
        UpdateHealthBar(1f);
    }

    private void UpdateHealthBar(float healthRatio)
    {
        if (healthFill == null)
        {
            return;
        }

        healthRatio = Mathf.Clamp01(healthRatio);
        healthFill.localScale = new Vector3(0.92f * healthRatio, 0.62f, 1f);
        healthFill.localPosition = new Vector3(-0.46f * (1f - healthRatio), 0f, -0.026f);
    }

    private static void SetRendererColor(Renderer targetRenderer, Color color)
    {
        if (targetRenderer == null)
        {
            return;
        }

        MaterialPropertyBlock properties = new MaterialPropertyBlock();
        targetRenderer.GetPropertyBlock(properties);
        properties.SetColor("_BaseColor", color);
        properties.SetColor("_Color", color);
        targetRenderer.SetPropertyBlock(properties);
    }
}
