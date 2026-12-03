using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Ekranın sol altında (CPU panelinin hemen üstünde) Ana Drone'un can ve kalkanını gösteren
/// animasyonlu piksel-art HUD paneli.
/// Özellikler:
/// - Yumuşak can azalması + gecikmeli parçalı hasar izi (chip damage trail, renk seçilebilir)
/// - Can oranına göre akıcı renk geçişi (yeşil → sarı/amber → turuncu → kırmızı)
/// - Can azaldıkça güçlenen nefes alma (breathing) ve kalp atışı animasyonu
/// - Hasar alınca shake + flash + squash/punch + HUD üstünde yüzen hasar sayıları
/// - İyileşme efekti (yeşil parıltı, öncü dolum izi, pozitif punch, +N CAN sayısı)
/// - Kritik can efektleri (%30 ve altı: yanıp sönen KRİTİK uyarısı, kırmızı tehlike nabzı, hızlı nefes)
/// - Kalkan varsa üstte otomatik açılan camgöbeği KALKAN çubuğu ve engelleme efektleri
/// </summary>
public class PlayerHealthHudPanel : MonoBehaviour
{
    public enum ChipColorPreset { AmberTuruncu, KirmiziKor, BeyazSicak }

    [Header("Parçalı Hasar Renk Seçimi")]
    [SerializeField] private ChipColorPreset chipPreset = ChipColorPreset.AmberTuruncu;
    [SerializeField] private Color customChipColor = new Color(1f, 0.72f, 0.2f, 1f);
    [SerializeField] private bool useCustomChipColor = false;

    private const float PanelArtW = 113f;   // 339 UI px (5 CPU hücresiyle hizalı)
    private const float PanelArtH = 30f;    // 90 UI px
    private const float ShieldArtH = 13f;   // 39 UI px
    private const float BarArtW = 84f;      // 252 UI px
    private const float BarArtH = 10f;      // 30 UI px
    private const float CritThreshold = 0.30f;

    // Renk paleti (can geçişi)
    private static readonly Color HpGreen = new Color(0.28f, 0.94f, 0.50f, 1f);
    private static readonly Color HpLime = new Color(0.66f, 0.94f, 0.30f, 1f);
    private static readonly Color HpAmber = new Color(1.00f, 0.76f, 0.20f, 1f);
    private static readonly Color HpOrange = new Color(1.00f, 0.48f, 0.16f, 1f);
    private static readonly Color HpRed = new Color(1.00f, 0.24f, 0.22f, 1f);
    private static readonly Color HpCritDark = new Color(0.86f, 0.12f, 0.18f, 1f);

    private static readonly Color HealGlowCol = new Color(0.45f, 1.00f, 0.66f, 1f);
    private static readonly Color ShieldCyan = new Color(0.35f, 0.95f, 1.00f, 1f);
    private static readonly Color ShieldChipCol = new Color(0.80f, 0.98f, 1.00f, 0.95f);

    // Kökler
    private RectTransform hostRect;
    private RectTransform panelRoot;
    private GameObject panelObj;
    private Vector2 panelBasePos;

    // Ana panel görselleri
    private Image panelBg;
    private Image accentStripe;
    private Image critTintOverlay;
    private Image panelFlashOverlay;
    private RectTransform heartRect;
    private Image heartIcon;
    private TMP_Text labelText;
    private TMP_Text valueText;
    private RectTransform valueRect;

    // Can barı katmanları
    private RectTransform barContainer;
    private RectTransform barFillArea;
    private Image healTrailFill;
    private Image chipTrailFill;
    private Image hpFill;
    private Image hpShineFill;
    private Image breathOverlay;
    private Image barFlashOverlay;
    private readonly List<Image> segmentTicks = new List<Image>();
    private int builtMaxHpForTicks = -1;

    // Kalkan şeridi (can panelinin hemen üstünde)
    private RectTransform shieldRoot;
    private GameObject shieldObj;
    private Vector2 shieldBasePos;
    private Image shieldBg;
    private Image shieldChipFill;
    private Image shieldFill;
    private Image shieldShineFill;
    private Image shieldFlashOverlay;
    private TMP_Text shieldValueText;
    private float shieldDisplayRatio;
    private float shieldChipRatio;
    private float shieldChipHold;
    private int shieldVisualCap = 20;
    private float shieldHideDelay;
    private float shieldPopTimer;
    private float shieldFlashAlpha;
    private float shieldShakeTimer;

    // Yüzen HUD sayıları
    private RectTransform popupLayer;
    private readonly List<HudPopup> activePopups = new List<HudPopup>();

    // Bağlı birim ve animasyon durumları
    private Unit trackedUnit;
    private float displayHpRatio = 1f;
    private float chipHpRatio = 1f;
    private float chipHoldTimer;
    private float healTrailRatio = 1f;
    private float healTrailAlpha;
    private float breathPhase;
    private float lastKnownHp = -1f;
    private float lastKnownShield = -1f;
    private bool inCritState;
    private bool critBorderActive;

    // Shake, Flash, Punch durumları
    private float shakeTimer;
    private float shakeDuration;
    private float shakeMagnitude;
    private Vector2 punchOffset;       // x = yatay esneme, y = dikey esneme
    private Vector2 punchVelocity;
    private float valuePunch;
    private Color flashColor = Color.white;
    private float barFlashAlpha;
    private float panelFlashAlpha;
    private float chipFlashTimer;

    private class HudPopup
    {
        public RectTransform rt;
        public TMP_Text text;
        public Vector2 startPos;
        public float driftX;
        public float age;
        public float duration;
        public float baseScale;
        public Color color;
    }

    public static PlayerHealthHudPanel Build(Transform canvasTransform)
    {
        GameObject host = new GameObject("PlayerHealthHudPanel", typeof(RectTransform));
        host.transform.SetParent(canvasTransform, false);
        RectTransform hr = (RectTransform)host.transform;
        hr.anchorMin = hr.anchorMax = new Vector2(0f, 0f);
        hr.pivot = new Vector2(0f, 0f);
        // CpuCounterBox (24, 24) yükseklik 84px → üst kenarı y=108; 10px boşlukla y=118'e yerleşir.
        hr.anchoredPosition = new Vector2(24f, 118f);
        hr.sizeDelta = new Vector2(PanelArtW * HudArt.Px, PanelArtH * HudArt.Px);

        PlayerHealthHudPanel hud = host.AddComponent<PlayerHealthHudPanel>();
        hud.hostRect = hr;
        hud.CreateElements();
        return hud;
    }

    private void OnDestroy()
    {
        UnsubscribeUnit();
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        UpdatePopups(dt);

        TurnManager tm = TurnManager.Instance;
        bool gameOver = tm != null && tm.IsGameOver;
        Unit main = gameOver ? null : FindMainDrone(tm);

        if (main != trackedUnit)
            BindUnit(main);

        bool show = !gameOver && trackedUnit != null;
        if (panelObj != null && panelObj.activeSelf != show)
            panelObj.SetActive(show);

        if (!show)
        {
            if (shieldObj != null && shieldObj.activeSelf) shieldObj.SetActive(false);
            return;
        }

        int maxHp = Mathf.Max(1, trackedUnit.maxHealth);
        int curHp = Mathf.Clamp(trackedUnit.currentHealth, 0, maxHp);
        int curShield = Mathf.Max(0, trackedUnit.currentShield);
        float targetRatio = (float)curHp / maxHp;

        // Olay dışı değişimlere (ör. editörden/debugdan direkt HP yazılması) karşı güvenlik ağı
        if (lastKnownHp >= 0f && !Mathf.Approximately(lastKnownHp, curHp))
        {
            int delta = curHp - Mathf.RoundToInt(lastKnownHp);
            if (delta < 0) TriggerDamageVisuals(-delta, 0, false, false);
            else if (delta > 0) TriggerHealVisuals(delta, false);
        }
        lastKnownHp = curHp;

        if (lastKnownShield >= 0f && !Mathf.Approximately(lastKnownShield, curShield))
        {
            int sDelta = curShield - Mathf.RoundToInt(lastKnownShield);
            if (sDelta > 0) TriggerShieldGainVisuals(sDelta, false);
        }
        lastKnownShield = curShield;

        EnsureSegmentTicks(maxHp);

        // 1) Yumuşak can geçişi + gecikmeli parçalı hasar izi + iyileşme öncüsü
        if (targetRatio < displayHpRatio)
        {
            displayHpRatio = Mathf.Lerp(displayHpRatio, targetRatio, 1f - Mathf.Exp(-11f * dt));
            if (Mathf.Abs(displayHpRatio - targetRatio) < 0.001f) displayHpRatio = targetRatio;
        }
        else if (targetRatio > displayHpRatio)
        {
            displayHpRatio = Mathf.Lerp(displayHpRatio, targetRatio, 1f - Mathf.Exp(-7.5f * dt));
            if (Mathf.Abs(displayHpRatio - targetRatio) < 0.001f) displayHpRatio = targetRatio;
        }

        if (chipHpRatio < displayHpRatio)
        {
            chipHpRatio = displayHpRatio;
            chipHoldTimer = 0f;
        }
        else if (chipHpRatio > targetRatio)
        {
            if (chipHoldTimer > 0f)
                chipHoldTimer -= dt;
            else
                chipHpRatio = Mathf.MoveTowards(chipHpRatio, targetRatio, Mathf.Max(0.28f, (chipHpRatio - targetRatio) * 3.8f) * dt);
        }

        if (healTrailRatio < displayHpRatio) healTrailRatio = displayHpRatio;
        if (healTrailAlpha > 0f)
        {
            healTrailAlpha = Mathf.MoveTowards(healTrailAlpha, 0f, dt * 1.6f);
            if (healTrailAlpha <= 0f) healTrailRatio = displayHpRatio;
        }

        // 2) Can rengi + kritik durum
        inCritState = curHp > 0 && targetRatio <= CritThreshold;
        Color barCol = EvaluateHealthColor(displayHpRatio);

        // 3) Nefes alma (can azaldıkça belirginleşir; kritikte sakin kalp atışı)
        float missing = 1f - Mathf.Clamp01(displayHpRatio);
        float breathSpeed = inCritState ? 4.2f : Mathf.Lerp(1.8f, 3.4f, missing);
        breathPhase += dt * breathSpeed;

        float breathWave;
        if (inCritState)
        {
            // Çift vuruşlu kalp ritmi (lub-dub)
            float cyc = Mathf.Repeat(breathPhase * 0.45f, 1f);
            float beat1 = Mathf.Exp(-Mathf.Pow((cyc - 0.16f) * 11f, 2f));
            float beat2 = 0.65f * Mathf.Exp(-Mathf.Pow((cyc - 0.34f) * 12f, 2f));
            breathWave = Mathf.Clamp01(beat1 + beat2);
        }
        else
        {
            breathWave = 0.5f + 0.5f * Mathf.Sin(breathPhase);
        }

        // Can tamken çok hafif canlılık; azaldıkça belirgin nefes alma
        float breathStrength = curHp <= 0 ? 0f : (inCritState ? 1f : Mathf.Lerp(0.08f, 0.68f, Mathf.Pow(missing, 0.85f)));

        // 4) Bar dolum ve renk uygulaması
        hpFill.fillAmount = displayHpRatio;
        hpFill.color = barCol;

        hpShineFill.fillAmount = displayHpRatio;

        chipTrailFill.fillAmount = chipHpRatio;
        if (chipFlashTimer > 0f) chipFlashTimer = Mathf.MoveTowards(chipFlashTimer, 0f, dt * 4.5f);
        Color chipCol = GetChipColor();
        chipTrailFill.color = Color.Lerp(chipCol, Color.white, chipFlashTimer * 0.7f);

        healTrailFill.fillAmount = healTrailRatio;
        Color hCol = HealGlowCol;
        hCol.a = healTrailAlpha * 0.85f;
        healTrailFill.color = hCol;

        // Nefes alma parıltısı (barın dolu kısmında)
        breathOverlay.fillAmount = displayHpRatio;
        Color bCol = inCritState ? new Color(1f, 0.42f, 0.36f, 1f) : Color.Lerp(barCol, Color.white, 0.55f);
        bCol.a = breathWave * breathStrength * (inCritState ? 0.42f : 0.26f);
        breathOverlay.color = bCol;

        // Kalp ikonu nabzı + rengi
        heartIcon.color = Color.Lerp(barCol, Color.white, breathWave * breathStrength * 0.35f);
        float heartScale = 1f + breathWave * (inCritState ? 0.22f : Mathf.Lerp(0.03f, 0.14f, missing));
        heartRect.localScale = Vector3.one * heartScale;

        // Başlık / Değer yazıları + kritik uyarı
        valueText.text = curHp + "/" + maxHp;
        if (valuePunch > 0f) valuePunch = Mathf.MoveTowards(valuePunch, 0f, dt * 4.5f);
        valueRect.localScale = Vector3.one * (1f + Mathf.Sin(valuePunch * Mathf.PI) * 0.16f);

        labelText.text = "CAN";
        if (inCritState)
        {
            labelText.color = new Color(1f, 0.46f, 0.42f, 1f);
            valueText.color = Color.Lerp(HudArt.White, new Color(1f, 0.55f, 0.52f, 1f), breathWave * 0.45f);
        }
        else
        {
            labelText.color = (Color)HudArt.Dim;
            valueText.color = (Color)HudArt.White;
        }

        // Panel çerçevesi ve üst aksan şeridi
        accentStripe.color = inCritState ? Color.Lerp(HudArt.Red, Color.white, breathWave * 0.25f) : barCol;
        if (critBorderActive != inCritState)
        {
            critBorderActive = inCritState;
            panelBg.sprite = HudArt.Panel(inCritState ? HudArt.Red : HudArt.CyanMid, HudArt.Fill);
        }

        // Kritik tehlike yumuşak kızıl nabız kaplaması
        Color critCol = HudArt.Red;
        critCol.a = inCritState ? (0.05f + breathWave * 0.11f) : 0f;
        critTintOverlay.color = critCol;

        // 5) Flash sönümleme
        if (barFlashAlpha > 0f) barFlashAlpha = Mathf.MoveTowards(barFlashAlpha, 0f, dt * 4.2f);
        if (panelFlashAlpha > 0f) panelFlashAlpha = Mathf.MoveTowards(panelFlashAlpha, 0f, dt * 3.6f);
        Color bf = flashColor; bf.a = barFlashAlpha;
        barFlashOverlay.color = bf;
        Color pf = flashColor; pf.a = panelFlashAlpha;
        panelFlashOverlay.color = pf;

        // 6) Shake + Punch + Nefes ölçeği
        Vector2 shakeOff = Vector2.zero;
        if (shakeTimer > 0f)
        {
            shakeTimer = Mathf.Max(0f, shakeTimer - dt);
            float k = shakeDuration > 0.001f ? (shakeTimer / shakeDuration) : 0f;
            float mag = shakeMagnitude * k * k;
            shakeOff = new Vector2(Random.Range(-mag, mag), Random.Range(-mag * 0.7f, mag * 0.7f));
        }

        // Yaylı punch sönümlemesi
        const float stiffness = 240f;
        const float damping = 18f;
        punchVelocity += (-punchOffset * stiffness - punchVelocity * damping) * dt;
        punchOffset += punchVelocity * dt;

        // Bar nefes ölçeği (can azaldıkça hafifçe şişip iner)
        float barBreathScale = 1f + (breathWave - 0.5f) * breathStrength * (inCritState ? 0.036f : 0.018f);
        barContainer.localScale = new Vector3(1f, barBreathScale, 1f);

        float sx = Mathf.Clamp(1f + punchOffset.x, 0.86f, 1.16f);
        float sy = Mathf.Clamp(1f + punchOffset.y, 0.86f, 1.16f);
        panelRoot.localScale = new Vector3(sx, sy, 1f);
        panelRoot.anchoredPosition = panelBasePos + shakeOff;

        // 7) Kalkan şeridi güncellemesi
        UpdateShieldStrip(curShield, maxHp, dt);
    }

    private void UpdateShieldStrip(int curShield, int maxHp, float dt)
    {
        if (shieldObj == null) return;

        bool hasShield = curShield > 0;
        if (hasShield)
        {
            shieldHideDelay = 0.22f;
            shieldVisualCap = Mathf.Max(shieldVisualCap, curShield, Mathf.Max(15, Mathf.RoundToInt(maxHp * 0.25f)));
        }
        else if (shieldHideDelay > 0f)
        {
            shieldHideDelay -= dt;
        }

        bool showShield = hasShield || shieldHideDelay > 0f;
        if (shieldObj.activeSelf != showShield)
        {
            shieldObj.SetActive(showShield);
            if (!showShield)
            {
                shieldVisualCap = 20;
                shieldDisplayRatio = 0f;
                shieldChipRatio = 0f;
            }
        }
        if (!showShield) return;

        float targetS = shieldVisualCap > 0 ? Mathf.Clamp01((float)curShield / shieldVisualCap) : 0f;
        shieldDisplayRatio = Mathf.Lerp(shieldDisplayRatio, targetS, 1f - Mathf.Exp(-14f * dt));
        if (Mathf.Abs(shieldDisplayRatio - targetS) < 0.002f) shieldDisplayRatio = targetS;

        if (shieldChipRatio < shieldDisplayRatio)
        {
            shieldChipRatio = shieldDisplayRatio;
            shieldChipHold = 0f;
        }
        else if (shieldChipRatio > targetS)
        {
            if (shieldChipHold > 0f) shieldChipHold -= dt;
            else shieldChipRatio = Mathf.MoveTowards(shieldChipRatio, targetS, 2.2f * dt);
        }

        shieldFill.fillAmount = shieldDisplayRatio;
        shieldShineFill.fillAmount = shieldDisplayRatio;
        shieldChipFill.fillAmount = shieldChipRatio;
        shieldValueText.text = "+" + curShield;

        // Kalkan kazanınca pop-in, hasar emince hafif shake + parlama
        if (shieldPopTimer > 0f) shieldPopTimer = Mathf.MoveTowards(shieldPopTimer, 0f, dt * 4.5f);
        float popScale = 1f + Mathf.Sin(shieldPopTimer * Mathf.PI) * 0.10f;
        shieldRoot.localScale = new Vector3(popScale, popScale, 1f);

        Vector2 sOff = Vector2.zero;
        if (shieldShakeTimer > 0f)
        {
            shieldShakeTimer = Mathf.Max(0f, shieldShakeTimer - dt);
            float mag = 5.5f * (shieldShakeTimer / 0.18f);
            sOff = new Vector2(Random.Range(-mag, mag), Random.Range(-mag * 0.5f, mag * 0.5f));
        }
        shieldRoot.anchoredPosition = shieldBasePos + sOff;

        if (shieldFlashAlpha > 0f) shieldFlashAlpha = Mathf.MoveTowards(shieldFlashAlpha, 0f, dt * 4.5f);
        Color sf = ShieldCyan;
        sf.a = shieldFlashAlpha;
        shieldFlashOverlay.color = sf;
    }

    // ================================================================== Birim bağlantısı ve olaylar

    private void BindUnit(Unit u)
    {
        UnsubscribeUnit();
        trackedUnit = u;
        if (trackedUnit == null)
        {
            lastKnownHp = -1f;
            lastKnownShield = -1f;
            return;
        }

        trackedUnit.OnDamageTaken += HandleDamageTaken;
        trackedUnit.OnHealed += HandleHealed;
        trackedUnit.OnShieldGained += HandleShieldGained;

        int maxHp = Mathf.Max(1, trackedUnit.maxHealth);
        int curHp = Mathf.Clamp(trackedUnit.currentHealth, 0, maxHp);
        displayHpRatio = chipHpRatio = healTrailRatio = (float)curHp / maxHp;
        lastKnownHp = curHp;
        lastKnownShield = Mathf.Max(0, trackedUnit.currentShield);
        shieldVisualCap = Mathf.Max(20, trackedUnit.currentShield, Mathf.RoundToInt(maxHp * 0.25f));
        shieldDisplayRatio = shieldChipRatio = trackedUnit.currentShield > 0
            ? Mathf.Clamp01((float)trackedUnit.currentShield / shieldVisualCap)
            : 0f;
        EnsureSegmentTicks(maxHp);
    }

    private void UnsubscribeUnit()
    {
        if (trackedUnit == null) return;
        trackedUnit.OnDamageTaken -= HandleDamageTaken;
        trackedUnit.OnHealed -= HandleHealed;
        trackedUnit.OnShieldGained -= HandleShieldGained;
        trackedUnit = null;
    }

    private void HandleDamageTaken(int healthDmg, int shieldAbsorbed, bool crit)
    {
        if (trackedUnit != null)
        {
            lastKnownHp = trackedUnit.currentHealth;
            lastKnownShield = trackedUnit.currentShield;
        }
        TriggerDamageVisuals(healthDmg, shieldAbsorbed, crit, true);
    }

    private void HandleHealed(int gained)
    {
        if (trackedUnit != null) lastKnownHp = trackedUnit.currentHealth;
        TriggerHealVisuals(gained, true);
    }

    private void HandleShieldGained(int amount)
    {
        if (trackedUnit != null) lastKnownShield = trackedUnit.currentShield;
        TriggerShieldGainVisuals(amount, true);
    }

    private void TriggerDamageVisuals(int healthDmg, int shieldAbsorbed, bool crit, bool spawnNumbers)
    {
        if (shieldAbsorbed > 0)
        {
            shieldChipHold = 0.20f;
            shieldFlashAlpha = 0.65f;
            shieldShakeTimer = 0.18f;
            if (spawnNumbers)
                SpawnPopup("-" + shieldAbsorbed + " ENGEL", ShieldCyan, 21f, 36f);
        }

        if (healthDmg > 0)
        {
            chipHoldTimer = crit ? 0.34f : 0.24f;
            chipFlashTimer = 1f;

            // Shake (kritikte daha güçlü)
            shakeDuration = crit ? 0.34f : 0.22f;
            shakeTimer = shakeDuration;
            shakeMagnitude = crit ? 12.5f : Mathf.Clamp(5.5f + healthDmg * 0.18f, 6f, 10.5f);

            // Flash (beyaz→kırmızı parlama)
            flashColor = crit ? new Color(1f, 0.92f, 0.45f, 1f) : new Color(1f, 0.34f, 0.30f, 1f);
            barFlashAlpha = crit ? 0.92f : 0.78f;
            panelFlashAlpha = crit ? 0.36f : 0.24f;

            // Squash & recoil punch
            float p = crit ? 0.13f : 0.085f;
            punchOffset = new Vector2(p, -p * 0.85f);
            punchVelocity = new Vector2(-0.4f, 0.3f);
            valuePunch = 1f;

            if (spawnNumbers)
            {
                string txt = crit ? ("KRİTİK -" + healthDmg + "!") : ("-" + healthDmg);
                Color col = crit ? new Color(1f, 0.88f, 0.26f, 1f) : new Color(1f, 0.34f, 0.30f, 1f);
                float fontSize = crit ? 28f : 24f;
                SpawnPopup(txt, col, fontSize, shieldAbsorbed > 0 ? 12f : 20f);
            }
        }
        else if (shieldAbsorbed > 0)
        {
            // Yalnızca kalkan hasarı: hafif camgöbeği flash + hafif darbe
            flashColor = ShieldCyan;
            panelFlashAlpha = 0.18f;
            shakeDuration = 0.14f;
            shakeTimer = shakeDuration;
            shakeMagnitude = 4f;
            punchOffset = new Vector2(0.04f, -0.03f);
        }
    }

    private void TriggerHealVisuals(int gained, bool spawnNumber)
    {
        if (gained <= 0) return;
        if (trackedUnit != null)
        {
            int maxHp = Mathf.Max(1, trackedUnit.maxHealth);
            healTrailRatio = Mathf.Clamp01((float)trackedUnit.currentHealth / maxHp);
        }
        healTrailAlpha = 1f;

        // Pozitif yeşil flash + yukarı doğru şişme (punch)
        flashColor = HealGlowCol;
        barFlashAlpha = 0.72f;
        panelFlashAlpha = 0.24f;
        punchOffset = new Vector2(0.055f, 0.075f);
        punchVelocity = Vector2.zero;
        valuePunch = 1f;

        if (spawnNumber)
            SpawnPopup("+" + gained + " CAN", HealGlowCol, 24f, 20f);
    }

    private void TriggerShieldGainVisuals(int amount, bool spawnNumber)
    {
        if (amount <= 0) return;
        shieldPopTimer = 1f;
        shieldFlashAlpha = 0.55f;
        if (spawnNumber)
            SpawnPopup("+" + amount + " KALKAN", new Color(0.50f, 0.97f, 1f, 1f), 22f, 40f);
    }

    // ================================================================== Renk yardımcıları

    private Color GetChipColor()
    {
        if (useCustomChipColor) return customChipColor;
        switch (chipPreset)
        {
            case ChipColorPreset.KirmiziKor: return new Color(1.00f, 0.36f, 0.28f, 1f);
            case ChipColorPreset.BeyazSicak: return new Color(1.00f, 0.94f, 0.78f, 1f);
            default: return new Color(1.00f, 0.74f, 0.20f, 1f);
        }
    }

    private static Color EvaluateHealthColor(float ratio)
    {
        ratio = Mathf.Clamp01(ratio);
        if (ratio >= 0.65f)
            return Color.Lerp(HpLime, HpGreen, (ratio - 0.65f) / 0.35f);
        if (ratio >= 0.42f)
            return Color.Lerp(HpAmber, HpLime, (ratio - 0.42f) / 0.23f);
        if (ratio >= 0.25f)
            return Color.Lerp(HpOrange, HpAmber, (ratio - 0.25f) / 0.17f);
        return Color.Lerp(HpCritDark, HpRed, ratio / 0.25f);
    }

    private static Unit FindMainDrone(TurnManager tm)
    {
        if (tm != null)
        {
            foreach (Unit u in tm.playerUnits)
                if (u != null && u.isMainDrone) return u;
        }
        foreach (Unit u in FindObjectsByType<Unit>(FindObjectsSortMode.None))
            if (u != null && u.isPlayerOwned && u.isMainDrone) return u;
        return null;
    }

    // ================================================================== Yüzen HUD sayıları

    private void SpawnPopup(string message, Color color, float fontSize, float startYOffset)
    {
        if (popupLayer == null) return;

        GameObject go = new GameObject("HudNum", typeof(RectTransform));
        go.transform.SetParent(popupLayer, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        float rx = Random.Range(-36f, 44f);
        Vector2 pos = new Vector2(rx, startYOffset);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(260f, 40f);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        RuntimeArt.ApplyPixelFont(t);
        t.text = message;
        t.fontSize = fontSize;
        t.fontStyle = FontStyles.Bold;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;

        Outline ol = go.AddComponent<Outline>();
        ol.effectColor = new Color(0.02f, 0.05f, 0.08f, 0.95f);
        ol.effectDistance = new Vector2(2f, -2f);

        activePopups.Add(new HudPopup
        {
            rt = rt,
            text = t,
            startPos = pos,
            driftX = Random.Range(-14f, 18f),
            age = 0f,
            duration = 0.95f,
            baseScale = 1f,
            color = color
        });
    }

    private void UpdatePopups(float dt)
    {
        for (int i = activePopups.Count - 1; i >= 0; i--)
        {
            HudPopup p = activePopups[i];
            p.age += dt;
            float u = Mathf.Clamp01(p.age / p.duration);
            if (u >= 1f)
            {
                if (p.rt != null) Destroy(p.rt.gameObject);
                activePopups.RemoveAt(i);
                continue;
            }

            float easeOut = 1f - Mathf.Pow(1f - u, 2.2f);
            p.rt.anchoredPosition = p.startPos + new Vector2(p.driftX * easeOut, 48f * easeOut);

            float scale = u < 0.14f
                ? Mathf.Lerp(0.55f, 1.24f, u / 0.14f)
                : (u < 0.30f ? Mathf.Lerp(1.24f, 1f, (u - 0.14f) / 0.16f) : 1f);
            p.rt.localScale = Vector3.one * (p.baseScale * scale);

            Color c = p.color;
            c.a = u < 0.60f ? 1f : Mathf.Clamp01(1f - (u - 0.60f) / 0.40f);
            p.text.color = c;
        }
    }

    // ================================================================== Parçalı bar çizgileri

    private void EnsureSegmentTicks(int maxHp)
    {
        if (maxHp == builtMaxHpForTicks || barFillArea == null) return;
        builtMaxHpForTicks = maxHp;

        for (int i = 0; i < segmentTicks.Count; i++)
            if (segmentTicks[i] != null) Destroy(segmentTicks[i].gameObject);
        segmentTicks.Clear();

        // Her 20 HP'de bir dilim (4..10 dilim arası okunaklı kalır)
        int segments = Mathf.Clamp(Mathf.RoundToInt(maxHp / 20f), 4, 10);
        float innerW = (BarArtW - 2f) * HudArt.Px;
        float innerH = (BarArtH - 2f) * HudArt.Px;

        for (int i = 1; i < segments; i++)
        {
            float x = (innerW * i) / segments;
            RectTransform rt = HudUI.Rect(barFillArea, "Seg_" + i);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(Mathf.Round(x), 0f);
            rt.sizeDelta = new Vector2(HudArt.Px, innerH);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = HudArt.Solid;
            img.color = new Color(0.02f, 0.05f, 0.08f, 0.72f);
            img.raycastTarget = false;
            segmentTicks.Add(img);
        }

        // Flash overlay her zaman çizgilerin üstünde kalsın
        if (barFlashOverlay != null) barFlashOverlay.transform.SetAsLastSibling();
    }

    // ================================================================== UI Kurulumu

    private void CreateElements()
    {
        float pw = PanelArtW * HudArt.Px;
        float ph = PanelArtH * HudArt.Px;

        // Ana can paneli (merkez pivot → shake & punch merkezden)
        panelRoot = HudUI.Rect(hostRect, "HealthBox");
        panelRoot.anchorMin = panelRoot.anchorMax = new Vector2(0.5f, 0.5f);
        panelRoot.pivot = new Vector2(0.5f, 0.5f);
        panelBasePos = Vector2.zero;
        panelRoot.anchoredPosition = panelBasePos;
        panelRoot.sizeDelta = new Vector2(pw, ph);
        panelObj = panelRoot.gameObject;

        panelBg = panelObj.AddComponent<Image>();
        panelBg.sprite = HudArt.Panel(HudArt.CyanMid, HudArt.Fill);
        panelBg.type = Image.Type.Sliced;
        panelBg.raycastTarget = false;

        // Kritik tehlike kızıl kaplaması
        RectTransform critRt = HudUI.Rect(panelRoot, "CritTint");
        HudUI.Stretch(critRt, 3f, 3f, 3f, 3f);
        critTintOverlay = critRt.gameObject.AddComponent<Image>();
        critTintOverlay.sprite = HudArt.Solid;
        critTintOverlay.color = new Color(1f, 0.25f, 0.22f, 0f);
        critTintOverlay.raycastTarget = false;

        // Üst aksan şeridi
        accentStripe = ArtImage(panelRoot, "Accent", HudArt.Solid, HpGreen, 8, 1, 14, 1);

        // Sol kalp ikonu yuvası
        ArtImage(panelRoot, "SocketEdge", HudArt.Solid, (Color)HudArt.Outline, 4, 6, 18, 18);
        ArtImage(panelRoot, "Socket", HudArt.Solid, (Color)HudArt.Socket, 5, 7, 16, 16);
        Image hImg = ArtImage(panelRoot, "HeartIcon", HudArt.HeartHudIcon, HpGreen, 7, 9, 12, 12);
        hImg.preserveAspect = true;
        heartIcon = hImg;
        heartRect = hImg.rectTransform;
        // Merkezden nabız atabilmesi için pivot'u ortaya taşı
        Vector2 hPos = heartRect.anchoredPosition;
        Vector2 hSize = heartRect.sizeDelta;
        heartRect.pivot = new Vector2(0.5f, 0.5f);
        heartRect.anchoredPosition = new Vector2(hPos.x + hSize.x * 0.5f, hPos.y - hSize.y * 0.5f);

        // Üst satır: CAN / KRİTİK etiketi + 160/160 değeri
        labelText = ArtText(panelRoot, "Label", 16, (Color)HudArt.Dim, TextAlignmentOptions.MidlineLeft, 25, 4, 38, 8);
        labelText.text = "CAN";
        labelText.fontStyle = FontStyles.Bold;

        valueText = ArtText(panelRoot, "Value", 24, (Color)HudArt.White, TextAlignmentOptions.MidlineRight, 58, 3, 51, 10);
        valueText.fontStyle = FontStyles.Bold;
        valueRect = valueText.rectTransform;
        Vector2 vPos = valueRect.anchoredPosition;
        Vector2 vSize = valueRect.sizeDelta;
        valueRect.pivot = new Vector2(0.5f, 0.5f);
        valueRect.anchoredPosition = new Vector2(vPos.x + vSize.x * 0.5f, vPos.y - vSize.y * 0.5f);

        // Parçalı Can Barı
        barContainer = ArtRect(panelRoot, "HealthBar", 25, 15, BarArtW, BarArtH);
        // Dikey nefes ölçeği için merkez pivot
        Vector2 bPos = barContainer.anchoredPosition;
        Vector2 bSize = barContainer.sizeDelta;
        barContainer.pivot = new Vector2(0.5f, 0.5f);
        barContainer.anchoredPosition = new Vector2(bPos.x + bSize.x * 0.5f, bPos.y - bSize.y * 0.5f);

        ArtImage(barContainer, "BarEdge", HudArt.Solid, (Color)HudArt.Outline, 0, 0, BarArtW, BarArtH);
        ArtImage(barContainer, "BarBack", HudArt.Solid, (Color)HudArt.Socket, 1, 1, BarArtW - 2f, BarArtH - 2f);

        barFillArea = ArtRect(barContainer, "FillArea", 1, 1, BarArtW - 2f, BarArtH - 2f);

        healTrailFill = MakeFilledBar(barFillArea, "HealTrail", new Color(0.45f, 1f, 0.66f, 0f));
        chipTrailFill = MakeFilledBar(barFillArea, "ChipTrail", GetChipColor());
        hpFill = MakeFilledBar(barFillArea, "HpFill", HpGreen);

        // Üst parlama şeridi (sadece dolu kısımda)
        RectTransform shineRt = ArtRect(barFillArea, "Shine", 0, 0, BarArtW - 2f, 2);
        hpShineFill = shineRt.gameObject.AddComponent<Image>();
        hpShineFill.sprite = HudArt.Solid;
        hpShineFill.color = new Color(1f, 1f, 1f, 0.24f);
        hpShineFill.type = Image.Type.Filled;
        hpShineFill.fillMethod = Image.FillMethod.Horizontal;
        hpShineFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        hpShineFill.raycastTarget = false;

        breathOverlay = MakeFilledBar(barFillArea, "BreathGlow", new Color(1f, 1f, 1f, 0f));
        barFlashOverlay = MakeFilledBar(barFillArea, "BarFlash", new Color(1f, 1f, 1f, 0f));
        barFlashOverlay.fillAmount = 1f;

        // Tam panel hafif flash kaplaması
        RectTransform pFlashRt = HudUI.Rect(panelRoot, "PanelFlash");
        HudUI.Stretch(pFlashRt, 3f, 3f, 3f, 3f);
        panelFlashOverlay = pFlashRt.gameObject.AddComponent<Image>();
        panelFlashOverlay.sprite = HudArt.Solid;
        panelFlashOverlay.color = new Color(1f, 1f, 1f, 0f);
        panelFlashOverlay.raycastTarget = false;

        // Kalkan şeridi (can panelinin 4px üstüne kenetli)
        CreateShieldStrip();

        // Yüzen HUD sayıları katmanı (en üstte)
        popupLayer = HudUI.Rect(hostRect, "PopupLayer");
        popupLayer.anchorMin = new Vector2(0f, 1f);
        popupLayer.anchorMax = new Vector2(1f, 1f);
        popupLayer.pivot = new Vector2(0.5f, 0f);
        popupLayer.anchoredPosition = new Vector2(20f, 6f);
        popupLayer.sizeDelta = new Vector2(0f, 80f);

        panelObj.SetActive(false);
    }

    private void CreateShieldStrip()
    {
        float sw = PanelArtW * HudArt.Px;
        float sh = ShieldArtH * HudArt.Px;

        shieldRoot = HudUI.Rect(hostRect, "ShieldStrip");
        shieldRoot.anchorMin = shieldRoot.anchorMax = new Vector2(0.5f, 1f);
        shieldRoot.pivot = new Vector2(0.5f, 0.5f);
        shieldBasePos = new Vector2(0f, sh * 0.5f + 4f);
        shieldRoot.anchoredPosition = shieldBasePos;
        shieldRoot.sizeDelta = new Vector2(sw, sh);
        shieldObj = shieldRoot.gameObject;

        shieldBg = shieldObj.AddComponent<Image>();
        shieldBg.sprite = HudArt.Panel(HudArt.Cyan, HudArt.Fill);
        shieldBg.type = Image.Type.Sliced;
        shieldBg.raycastTarget = false;

        Image sIcon = ArtImage(shieldRoot, "ShieldIcon", HudArt.ShieldHudIcon, Color.white, 5, 2, 9, 9);
        sIcon.preserveAspect = true;

        TMP_Text sLbl = ArtText(shieldRoot, "ShieldLabel", 14, (Color)HudArt.Cyan, TextAlignmentOptions.MidlineLeft, 16, 2, 26, 9);
        sLbl.text = "KALKAN";
        sLbl.fontStyle = FontStyles.Bold;

        // Kalkan barı
        RectTransform sBar = ArtRect(shieldRoot, "ShieldBar", 43, 3, 46, 7);
        ArtImage(sBar, "Edge", HudArt.Solid, (Color)HudArt.Outline, 0, 0, 46, 7);
        ArtImage(sBar, "Back", HudArt.Solid, (Color)HudArt.Socket, 1, 1, 44, 5);
        RectTransform sArea = ArtRect(sBar, "FillArea", 1, 1, 44, 5);

        shieldChipFill = MakeFilledBar(sArea, "ShieldChip", ShieldChipCol);
        shieldFill = MakeFilledBar(sArea, "ShieldFill", ShieldCyan);

        RectTransform sShineRt = ArtRect(sArea, "ShieldShine", 0, 0, 44, 2);
        shieldShineFill = sShineRt.gameObject.AddComponent<Image>();
        shieldShineFill.sprite = HudArt.Solid;
        shieldShineFill.color = new Color(1f, 1f, 1f, 0.30f);
        shieldShineFill.type = Image.Type.Filled;
        shieldShineFill.fillMethod = Image.FillMethod.Horizontal;
        shieldShineFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        shieldShineFill.raycastTarget = false;

        shieldValueText = ArtText(shieldRoot, "ShieldValue", 18, (Color)HudArt.White, TextAlignmentOptions.MidlineRight, 89, 2, 20, 9);
        shieldValueText.fontStyle = FontStyles.Bold;

        RectTransform sFlashRt = HudUI.Rect(shieldRoot, "ShieldFlash");
        HudUI.Stretch(sFlashRt, 3f, 3f, 3f, 3f);
        shieldFlashOverlay = sFlashRt.gameObject.AddComponent<Image>();
        shieldFlashOverlay.sprite = HudArt.Solid;
        shieldFlashOverlay.color = new Color(0.35f, 0.95f, 1f, 0f);
        shieldFlashOverlay.raycastTarget = false;

        shieldObj.SetActive(false);
    }

    private static Image MakeFilledBar(RectTransform parent, string name, Color color)
    {
        RectTransform rt = HudUI.Rect(parent, name);
        HudUI.Stretch(rt);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = HudArt.Solid;
        img.color = color;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)Image.OriginHorizontal.Left;
        img.fillAmount = 1f;
        img.raycastTarget = false;
        return img;
    }

    private static RectTransform ArtRect(Transform parent, string name, float x, float y, float w, float h)
    {
        RectTransform rt = HudUI.Rect(parent, name);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x * HudArt.Px, -y * HudArt.Px);
        rt.sizeDelta = new Vector2(w * HudArt.Px, h * HudArt.Px);
        return rt;
    }

    private static Image ArtImage(Transform parent, string name, Sprite sprite, Color color, float x, float y, float w, float h)
    {
        RectTransform rt = ArtRect(parent, name, x, y, w, h);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text ArtText(Transform parent, string name, float size, Color color, TextAlignmentOptions align,
                                    float x, float y, float w, float h)
    {
        RectTransform rt = ArtRect(parent, name, x, y, w, h);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        RuntimeArt.ApplyPixelFont(t);
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.overflowMode = TextOverflowModes.Overflow;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.margin = Vector4.zero;
        return t;
    }
}
