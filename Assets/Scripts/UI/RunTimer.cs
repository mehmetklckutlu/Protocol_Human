using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Oyun süresi sayacı. Her sahnede kendiliğinden oluşur (sahneye bir şey eklemen gerekmez).
/// Sadece ana seviyelerde sayar (Ana Menü ve Tutorial hariç), oyun duraklatılınca (Ayarlar açık, timeScale 0)
/// ve oyun bitince durur. Sağ üstte HUD panelinde gösterilir; Ayarlar > OYNANIŞ > Süre Sayacı ile gizlenebilir
/// (sayaç gizliyken de sayar, skor tablosu için süre tutulur).
/// </summary>
public class RunTimer : MonoBehaviour
{
    private const string PrefShow = "ShowRunTimer";
    private const string MainMenuScene = "AnaMenü";

    private static RunTimer instance;

    /// <summary>Bu seviyede geçen oyun süresi (saniye).</summary>
    public static float Elapsed { get; private set; }

    /// <summary>Şu anki sahne süreli bir seviye mi (skor tablosuna yazılabilir)?</summary>
    public static bool IsTimedRun => instance != null && instance.timedScene;

    public static bool ShowTimer
    {
        get => PlayerPrefs.GetInt(PrefShow, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(PrefShow, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    private bool timedScene;
    private bool stopped;
    private int lastShownSecond = -1;

    private GameObject panel;
    private TMP_Text labelText;
    private TMP_Text valueText;
    private int lastTimerSpeedLevel = -1;
    private bool lastTimerBoosted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        GameObject go = new GameObject("[RunTimer]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<RunTimer>();
        instance.Build();
        SceneManager.sceneLoaded += (s, m) => instance?.OnSceneLoaded(s);
        instance.OnSceneLoaded(SceneManager.GetActiveScene());
    }

    public static bool IsTimedSceneName(string name)
    {
        return name != MainMenuScene && !name.Contains("Tutorial") && name != "SampleScene";
    }

    private void OnSceneLoaded(Scene scene)
    {
        timedScene = IsTimedSceneName(scene.name);
        stopped = false;
        Elapsed = 0f;
        lastShownSecond = -1;
        UpdateText();
    }

    /// <summary>Sayacı durdurur ve geçen süreyi döndürür (zafer anında çağrılır).</summary>
    public static float Stop()
    {
        if (instance != null) instance.stopped = true;
        return Elapsed;
    }

    public static string Format(float seconds)
    {
        int t = Mathf.Max(0, Mathf.FloorToInt(seconds));
        int h = t / 3600, m = (t / 60) % 60, s = t % 60;
        return h > 0 ? h + ":" + m.ToString("00") + ":" + s.ToString("00") : m.ToString("00") + ":" + s.ToString("00");
    }

    private void Update()
    {
        TurnManager tm = TurnManager.Instance;
        bool inLevel = timedScene && tm != null;

        bool boosted = false;
        if (inLevel && !stopped)
        {
            if (tm.IsGameOver) stopped = true;
            else if (Time.timeScale > 0f && !SettingsMenu.IsOpen && !DialogState.Active)
            {
                float rate = tm.IsInCombat() ? CombatSpeed.TimerMultiplier : 1f;
                boosted = rate > 1.01f;
                Elapsed += Time.unscaledDeltaTime * rate;
            }
        }

        bool show = inLevel && ShowTimer;
        if (panel.activeSelf != show) panel.SetActive(show);
        if (show)
        {
            UpdateText();
            UpdateSpeedLabel(boosted);
        }
    }

    private void UpdateSpeedLabel(bool boosted)
    {
        int lvl = CombatSpeed.Level;
        if (labelText == null || (boosted == lastTimerBoosted && lvl == lastTimerSpeedLevel)) return;
        lastTimerBoosted = boosted;
        lastTimerSpeedLevel = lvl;
        if (boosted)
        {
            labelText.text = lvl >= 4 ? "SÜRE · 4X" : "SÜRE · 2X";
            labelText.color = (Color)HudArt.Amber;
        }
        else
        {
            labelText.text = "SÜRE";
            labelText.color = (Color)HudArt.Dim;
        }
    }

    private void UpdateText()
    {
        int sec = Mathf.FloorToInt(Elapsed);
        if (sec == lastShownSecond || valueText == null) return;
        lastShownSecond = sec;
        valueText.text = Format(Elapsed);
    }

    // ------------------------------------------------------------------ arayüz (Hurda paneliyle aynı dil)

    private void Build()
    {
        Canvas canvas = HudUI.MakeCanvas("RunTimerCanvas", 45, transform, false);

        // 84x24 sanat pikseli, sağ üst köşe
        Image bg = HudUI.Panel(canvas.transform, "RunTimerBox", HudArt.CyanMid);
        HudUI.Place(bg.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(84f * HudArt.Px, 24f * HudArt.Px));
        panel = bg.gameObject;
        HudUI.Accent(bg.transform, (Color)HudArt.Cyan, 42f);

        RectTransform sockEdge = Box(bg.transform, "SocketEdge", HudArt.Outline, 4, 3, 18, 18);
        Box(bg.transform, "Socket", HudArt.Socket, 5, 4, 16, 16);
        RectTransform ic = Box(bg.transform, "Clock", Color.white, 6, 5, 14, 14);
        Image icImg = ic.GetComponent<Image>();
        icImg.sprite = HudArt.ClockIcon;
        icImg.preserveAspect = true;
        _ = sockEdge;

        labelText = HudUI.Text(bg.transform, "Label", "SÜRE", 16, (Color)HudArt.Dim, TextAlignmentOptions.MidlineLeft, 11f);
        labelText.textWrappingMode = TextWrappingModes.NoWrap;
        ArtPlace(labelText.rectTransform, 25, 3, 55, 7);
        valueText = HudUI.Text(bg.transform, "Value", "00:00", 34, (Color)HudArt.Cyan, TextAlignmentOptions.MidlineLeft, 20f);
        valueText.textWrappingMode = TextWrappingModes.NoWrap;
        ArtPlace(valueText.rectTransform, 25, 9, 56, 13);

        panel.SetActive(false);
    }

    private static RectTransform Box(Transform parent, string name, Color color, float x, float y, float w, float h)
    {
        RectTransform rt = HudUI.Rect(parent, name);
        ArtPlace(rt, x, y, w, h);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = HudArt.Solid;
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    /// <summary>Sanat pikseli cinsinden panelin sol üstüne göre yerleşim.</summary>
    private static void ArtPlace(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x * HudArt.Px, -y * HudArt.Px);
        rt.sizeDelta = new Vector2(w * HudArt.Px, h * HudArt.Px);
    }
}
