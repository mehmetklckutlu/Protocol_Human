using UnityEngine;
using System;
using System.Collections;

public class Unit : MonoBehaviour
{
    [Header("Taraf Ayarı")]
    public bool isPlayerOwned = true;

    [Header("Sağlık (HP)")]
    public int maxHealth = 200;
    public int currentHealth;

    [Header("Hareket (Movement)")]
    public int maxMovement = 5;
    public int currentMovement;

    [Header("Aksiyon (CPU)")]
    public int maxCPU = 5;
    public int currentCPU;
    [Tooltip("Savaşta her tur başında kazanılan CPU (en fazla Max CPU'ya kadar). Savaş dışında CPU tamamen dolar.")]
    [Min(0)] public int cpuPerTurn = 3;

    [Header("Kalkan")]
    public int currentShield;

    [Header("Rol")]
    [Tooltip("Açık: oyuncunun ana drone'u. Ölürse oyun kaybedilir.")]
    public bool isMainDrone = false;
    [Tooltip("Kapalı: CPU kullanmaz, tur başına 'Cards Per Turn' kadar kart oynar (dost drone'lar).")]
    public bool usesCpu = true;
    [Min(1)] public int cardsPerTurn = 1;
    [HideInInspector] public int cardsPlayedThisTurn;
    [HideInInspector] public int bonusCardsNextTurn;
    [HideInInspector] public int bonusCardsThisTurn;
    public int EffectiveCardsPerTurn => cardsPerTurn + bonusCardsThisTurn;

    [Header("Durum Etkileri (çalışırken)")]
    public int stunTurns;
    public int tauntTurns;
    [HideInInspector] public float bonusCritChanceThisTurn;

    public event Action OnStatsChanged;
    public event Action<Unit> OnDeath;
    /// <summary>(healthDamage, shieldAbsorbed, isCrit)</summary>
    public event Action<int, int, bool> OnDamageTaken;
    /// <summary>(healedAmount)</summary>
    public event Action<int> OnHealed;
    /// <summary>(shieldAdded)</summary>
    public event Action<int> OnShieldGained;
    private bool dead;
    public bool IsDead => dead;

    [Header("Animasyon")]
    [Tooltip("Boş bırakılırsa bu objede veya çocuklarında Animator aranır.")]
    [SerializeField] private Animator animator;
    [Tooltip("Ölüm animasyonu için en fazla beklenecek süre (saniye).")]
    [SerializeField, Min(0f)] private float maxDeathAnimTime = 2f;

    /// <summary>Birim sprite'ının en düşük çizim sırası (ganimet 2-4, hurda yığını 3, imleç 12, sis 100).</summary>
    public const int UnitSortingOrder = 5;

    private Coroutine hitFlashCoroutine;
    private SpriteRenderer mainSpriteRenderer;
    private Sprite initialSprite;
    private Color baseSpriteColor = Color.white;
    private Vector3 baseLocalScale = Vector3.one;

    public Sprite PortraitSprite => initialSprite != null ? initialSprite : (mainSpriteRenderer != null ? mainSpriteRenderer.sprite : null);

    private void Awake()
    {
        // Ana drone değerleri Inspector / DengeTablosu üzerinden yönetilir (Awake'te ezilmez).
        currentHealth = maxHealth;
        currentCPU = maxCPU;
        if (animator == null) animator = AnimUtil.Find(this);
        mainSpriteRenderer = GetComponent<SpriteRenderer>();
        if (mainSpriteRenderer == null) mainSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (mainSpriteRenderer != null)
        {
            baseSpriteColor = mainSpriteRenderer.color;
            initialSprite = mainSpriteRenderer.sprite;
            // Drone'lar yerdeki ganimet/hurda (2-4) ve menzil karelerinin (2-3) üstünde çizilsin;
            // yoksa bir düşman hurdanın üstüne gelince hurdanın arkasında kalıyor.
            if (mainSpriteRenderer.sortingOrder < UnitSortingOrder) mainSpriteRenderer.sortingOrder = UnitSortingOrder;
        }
        baseLocalScale = transform.localScale;
    }

    public void PlayAttack(bool isRanged = false)
    {
        if (dead) return;
        Sfx.Play(isRanged ? "attack_ranged" : "attack_melee", 0.8f);
        if (isRanged && AnimUtil.Trigger(animator, AnimUtil.RangedAttack)) return;
        if (!isRanged && AnimUtil.Trigger(animator, AnimUtil.MeleeAttack)) return;
        AnimUtil.Trigger(animator, AnimUtil.Attack);
    }

    private void Start()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.RegisterUnit(this);
        }
    }

    public void OnTurnStart()
    {
        currentMovement = maxMovement;
        bool inCombat = TurnManager.Instance != null && TurnManager.Instance.IsInCombat();
        currentCPU = (usesCpu && inCombat) ? Mathf.Min(maxCPU, currentCPU + cpuPerTurn) : maxCPU;
        currentShield = 0;
        bonusCritChanceThisTurn = 0f;
        bonusCardsThisTurn = inCombat ? bonusCardsNextTurn : 0;
        bonusCardsNextTurn = 0;
        cardsPlayedThisTurn = 0;
        if (inCombat && bonusCardsThisTurn > 0 && !usesCpu)
            FloatingText.Spawn(transform.position, EffectiveCardsPerTurn + "x KART!", new Color(0.42f, 1f, 0.92f), 1);
        NotifyUI();
    }

    public void AddShield(int amount)
    {
        if (amount <= 0) return;
        currentShield += amount;
        Sfx.Play("shield", 0.7f);
        DamageNumber.SpawnShieldGain(transform.position, amount);
        OnShieldGained?.Invoke(amount);
        NotifyUI();
    }

    public void RestoreCPU(int amount)
    {
        if (amount > 0) Sfx.Play("cpu_restore", 0.6f, 0.04f, 0.15f);
        currentCPU = Mathf.Min(maxCPU, currentCPU + amount);
        NotifyUI();
    }

    public void AddBonusMovement(int amount)
    {
        if (amount <= 0) return;
        currentMovement += amount;
        NotifyUI();
    }

    public void AddBonusCritChance(float amount)
    {
        if (amount <= 0f) return;
        bonusCritChanceThisTurn = Mathf.Clamp01(bonusCritChanceThisTurn + amount);
        NotifyUI();
    }

    /// <summary>Birimin canını belirtilen miktarda (maxHealth sınırına kadar) yeniler. Gerçekten yenilenen canı döndürür.</summary>
    public int Heal(int amount)
    {
        if (dead || amount <= 0) return 0;
        int missing = Mathf.Max(0, maxHealth - currentHealth);
        int gained = Mathf.Min(missing, amount);
        if (gained <= 0)
        {
            DamageNumber.SpawnHeal(transform.position, 0);
            return 0;
        }

        currentHealth += gained;
        DamageNumber.SpawnHeal(transform.position, gained);
        Sfx.Play("cpu_restore", 0.72f, 0.03f, 0.05f, 1.18f);

        if (gameObject.activeInHierarchy)
        {
            if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = StartCoroutine(HealFlashRoutine());
        }

        OnHealed?.Invoke(gained);
        NotifyUI();
        return gained;
    }

    private IEnumerator HealFlashRoutine()
    {
        Color healColor = new Color(0.45f, 1f, 0.68f, 1f);
        if (mainSpriteRenderer != null) mainSpriteRenderer.color = healColor;
        transform.localScale = baseLocalScale * 1.08f;

        float elapsed = 0f;
        const float duration = 0.22f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (mainSpriteRenderer != null)
                mainSpriteRenderer.color = Color.Lerp(healColor, baseSpriteColor, t);
            transform.localScale = Vector3.Lerp(baseLocalScale * 1.08f, baseLocalScale, t);
            yield return null;
        }

        if (mainSpriteRenderer != null) mainSpriteRenderer.color = baseSpriteColor;
        transform.localScale = baseLocalScale;
        hitFlashCoroutine = null;
    }

    public void Kill()
    {
        if (dead) return;
        currentHealth = 0;
        NotifyUI();
        Die();
    }

    /// <param name="crit">Kritik vuruş: sayı büyük ve sarı çıkar, kamera daha çok sallanır.</param>
    /// <param name="roll01">Hasarın aralıktaki yeri (0 = en düşük, 1 = en yüksek); yazının boyutunu etkiler.</param>
    public void TakeDamage(int damage, bool crit = false, float roll01 = 0.5f)
    {
        if (dead) return;
        int absorbed = 0;
        if (currentShield > 0)
        {
            absorbed = Mathf.Min(currentShield, damage);
            currentShield -= absorbed;
            damage -= absorbed;
        }

        if (absorbed > 0) DamageNumber.SpawnBlocked(transform.position, absorbed, damage > 0);
        if (damage > 0) Sfx.Play(crit ? "crit" : (isPlayerOwned && isMainDrone ? "player_hurt" : "hit"), 0.85f, 0.08f, 0.03f);
        else if (absorbed > 0) Sfx.Play("shield_hit", 0.7f, 0.06f, 0.03f);
        if (damage > 0) DamageNumber.Spawn(transform.position, damage, crit, roll01);

        float shake = damage <= 0 ? 0.06f : crit ? 0.24f : Mathf.Lerp(0.1f, 0.17f, roll01);
        TacticalCamera.Shake(shake, crit ? 0.22f : 0.16f);
        // Vurulan drone'dan piksel kıvılcım saçılsın (kalkana gelen vuruşta mavi)
        AmbientFxManager.HitSparks(transform.position, damage, absorbed, crit);
        if (gameObject.activeInHierarchy)
        {
            if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = StartCoroutine(HitFlashRoutine(damage > 0));
        }

        currentHealth -= damage;
        bool lethal = currentHealth <= 0;
        if (lethal) currentHealth = 0;

        OnDamageTaken?.Invoke(damage, absorbed, crit);
        NotifyUI();

        if (lethal) Die();
    }

    private IEnumerator HitFlashRoutine(bool healthDamage)
    {
        Color flashColor = healthDamage ? new Color(1f, 0.3f, 0.3f, 1f) : new Color(0.45f, 0.85f, 1f, 1f);
        if (mainSpriteRenderer != null) mainSpriteRenderer.color = flashColor;
        transform.localScale = baseLocalScale * 1.12f;

        float elapsed = 0f;
        const float duration = 0.16f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (mainSpriteRenderer != null)
                mainSpriteRenderer.color = Color.Lerp(flashColor, baseSpriteColor, t);
            transform.localScale = Vector3.Lerp(baseLocalScale * 1.12f, baseLocalScale, t);
            yield return null;
        }

        if (mainSpriteRenderer != null) mainSpriteRenderer.color = baseSpriteColor;
        transform.localScale = baseLocalScale;
        hitFlashCoroutine = null;
    }

    public void UseMovement(int amount)
    {
        currentMovement -= amount;
        NotifyUI();
    }

    public void UseCPU(int amount)
    {
        currentCPU -= amount;
        NotifyUI();
    }

    private void NotifyUI()
    {
        OnStatsChanged?.Invoke();
    }

    private void Die()
    {
        if (dead) return;
        dead = true;
        Debug.Log(gameObject.name + " yok edildi!");
        Sfx.Play(isMainDrone ? "game_over" : "unit_death", 0.85f, 0.06f, 0.05f);

        OnDeath?.Invoke(this);

        bool hasAnim = AnimUtil.Trigger(animator, AnimUtil.Die);
        bool lost = false;

        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.UnregisterUnit(this);
            if (isMainDrone)
            {
                TurnManager.Instance.GameOver(!hasAnim);
                lost = true;
            }
        }

        if (hasAnim)
        {
            UnitMovement move = GetComponent<UnitMovement>();
            if (move != null) move.enabled = false;
            EnemyAI ai = GetComponent<EnemyAI>();
            if (ai != null) ai.enabled = false;
            StartCoroutine(DeathRoutine(lost));
        }
        else
            Destroy(gameObject);
    }

    private IEnumerator DeathRoutine(bool showGameOver)
    {
        yield return AnimUtil.WaitForState(animator, AnimUtil.Die, maxDeathAnimTime);
        if (showGameOver)
        {
            GameOverUI.Show();
            yield break;
        }
        Destroy(gameObject);
    }
}
