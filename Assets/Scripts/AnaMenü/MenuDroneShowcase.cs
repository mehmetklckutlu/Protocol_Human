using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Ana Menü'nün solunda büyük halde bekleyen Ana Drone vitrini.
/// Normalde kendi Idle animasyonunu oynatır; üstüne tıklanınca robot sesiyle selam verir
/// ve arada bir rastgele yakın/uzak saldırı animasyonu yapar.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class MenuDroneShowcase : MonoBehaviour
{
    [Header("Tıklama Saldırı Animasyonu")]
    [SerializeField, Range(0f, 1f)] private float attackChance = 0.45f;
    [SerializeField, Min(1)] private int guaranteedAfterMisses = 2;
    [SerializeField, Min(0.1f)] private float attackCooldown = 0.75f;

    private Vector3 basePos;
    private Vector3 baseScale;
    private SpriteRenderer sr;
    private Animator anim;
    private Camera cam;
    private float clickPulse;
    private float pulseAmplitude = 0.05f;
    private float nextAttackAllowedAt;
    private int clicksSinceAttack;

    private void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        anim = AnimUtil.Find(this);
        basePos = transform.position;
        baseScale = transform.localScale;
        transform.rotation = Quaternion.identity;
    }

    private void Update()
    {
        if (clickPulse > 0f)
        {
            clickPulse = Mathf.MoveTowards(clickPulse, 0f, Time.unscaledDeltaTime * 3.5f);
            float scaleBoost = 1f + Mathf.Sin(clickPulse * Mathf.PI) * pulseAmplitude;
            transform.localScale = baseScale * scaleBoost;
        }
        else if (transform.localScale != baseScale)
        {
            transform.localScale = baseScale;
        }

        bool blocked = SettingsMenu.IsOpen || PlayerNamePromptUI.IsOpen || Leaderboard.IsOverlayOpen || ProtocolInfoUI.IsOpen
                       || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
        if (!blocked && Input.GetMouseButtonDown(0) && IsMouseOver())
            OnDroneClicked();
    }

    private void OnDroneClicked()
    {
        bool canAttack = anim != null && Time.unscaledTime >= nextAttackAllowedAt && IsIdle();
        bool shouldAttack = canAttack && (clicksSinceAttack >= guaranteedAfterMisses || Random.value < attackChance);

        if (shouldAttack)
        {
            clicksSinceAttack = 0;
            nextAttackAllowedAt = Time.unscaledTime + attackCooldown;
            pulseAmplitude = 0.08f;
            clickPulse = 1f;

            bool ranged = Random.value < 0.5f;
            bool triggered = ranged
                ? AnimUtil.Trigger(anim, AnimUtil.RangedAttack)
                : AnimUtil.Trigger(anim, AnimUtil.MeleeAttack);
            if (!triggered) AnimUtil.Trigger(anim, AnimUtil.Attack);

            Sfx.Play(ranged ? "attack_ranged" : "attack_melee", 0.72f);
        }
        else
        {
            clicksSinceAttack++;
            pulseAmplitude = 0.05f;
            clickPulse = 1f;
            Sfx.Voice(1.08f);
        }
    }

    private bool IsIdle()
    {
        if (anim == null || anim.runtimeAnimatorController == null || !anim.isActiveAndEnabled) return false;
        AnimatorStateInfo state = anim.GetCurrentAnimatorStateInfo(0);
        return state.IsName("Idle") && !anim.IsInTransition(0);
    }

    private bool IsMouseOver()
    {
        if (sr == null) return false;
        if (cam == null) cam = Camera.main;
        if (cam == null) return false;

        Vector3 mp = Input.mousePosition;
        mp.z = Mathf.Abs(cam.transform.position.z - transform.position.z);
        Vector3 world = cam.ScreenToWorldPoint(mp);
        Bounds b = sr.bounds;
        world.z = b.center.z;
        return b.Contains(world);
    }
}
