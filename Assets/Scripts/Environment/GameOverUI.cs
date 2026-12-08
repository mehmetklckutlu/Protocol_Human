using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Ana drone devre dışı kaldığında gösterilen Kara Kutu / Bağlantı Kaybı ekranı.
/// </summary>
public static class GameOverUI
{
    public const string MainMenuScene = "AnaMenü";
    public static bool IsOpen => GameObject.Find("GameOverCanvas") != null;

    public static void Show()
    {
        if (GameObject.Find("GameOverCanvas") != null) return;

        Canvas canvas = HudUI.MakeCanvas("GameOverCanvas", 500);
        GameObject canvasGo = canvas.gameObject;

        ScreenArt.AddDim(canvasGo.transform, 0.84f);

        const float W = 796f, H = 436f;
        Image frame = HudUI.Panel(canvasGo.transform, "Frame", new Color32(168, 52, 52, 255), ScreenArt.BgDeep);
        frame.raycastTarget = true;
        HudUI.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
        ScreenArt.AddScanlines(frame.transform, 0.045f);
        ScreenArt.AddTopBar(frame.transform, W, "KARA KUTU // KRİTİK HATA",
            Leaderboard.FormatPlayerText("BİRİM: PH-01"), (Color)HudArt.Red);

        // Sol kart: sinyal kesintisi görseli
        Image leftCard = ScreenArt.AddInsetCard(frame.transform, "SignalCard", new Color32(104, 34, 38, 255), ScreenArt.Surface, 32f, -64f, 224f, 232f);
        ScreenArt.AddArt(leftCard.transform, "SignalArt", ScreenArt.SignalLostEmblem, 28f, -32f, 168f, 116f);

        TMP_Text sigLbl = HudUI.Text(leftCard.transform, "SigLabel", "SİNYAL YOK", 18, (Color)HudArt.Red, TextAlignmentOptions.Center, 13f);
        sigLbl.fontStyle = FontStyles.Bold;
        sigLbl.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(sigLbl.rectTransform, 14f, -162f, 196f, 28f);

        TMP_Text freqLbl = HudUI.Text(leftCard.transform, "FreqLabel", "0.00 Hz · BAĞLANTI KAYBI", 13, (Color)ScreenArt.TextMuted, TextAlignmentOptions.Center, 10f);
        freqLbl.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(freqLbl.rectTransform, 14f, -192f, 196f, 22f);

        // Sağ sütun: başlık + kaza kaydı + telemetri satırları
        const float rx = 280f, rw = 484f;
        TMP_Text title = HudUI.Text(frame.transform, "Title", "Bağlantı Koptu", 48, (Color)HudArt.Red, TextAlignmentOptions.MidlineLeft, 30f);
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(title.rectTransform, rx, -64f, rw, 58f);

        TMP_Text sub = HudUI.Text(frame.transform, "Sub",
            Leaderboard.FormatPlayerText("PH-01 devre dışı kaldı. Tesis koridorlarında veri kurtarma görevi yarıda kesildi."),
            19, (Color)ScreenArt.TextSecondary, TextAlignmentOptions.TopLeft, 14f);
        ScreenArt.TopPlace(sub.rectTransform, rx, -130f, rw, 58f);

        Image tele = ScreenArt.AddInsetCard(frame.transform, "Telemetry", ScreenArt.BorderQuiet, ScreenArt.SurfaceHi, rx, -200f, rw, 96f);
        AddTeleRow(tele.transform, "BİRİM DURUMU", "ÇEVRİMDIŞI", (Color)HudArt.Red, -12f, rw);
        ScreenArt.AddDivider(tele.transform, 16f, -48f, rw - 32f, (Color)ScreenArt.BorderQuiet, 2f);
        bool hasTime = RunTimer.IsTimedRun && RunTimer.Elapsed > 0.5f;
        AddTeleRow(tele.transform, hasTime ? "GEÇEN SÜRE" : "SON KAYIT",
            hasTime ? RunTimer.Format(RunTimer.Elapsed) : "SEFER SONLANDI",
            hasTime ? (Color)HudArt.Cyan : (Color)ScreenArt.TextSecondary, -54f, rw);

        // Alt butonlar
        Button retryBtn = HudUI.MakeButton(frame.transform, "RetryButton", "TEKRAR DENE", 24,
            HudArt.CyanMid, new Color32(14, 62, 78, 255), (Color)HudArt.White, Replay, out _);
        HudUI.Place((RectTransform)retryBtn.transform, new Vector2(0.5f, 0f), new Vector2(-172f, 34f), new Vector2(320f, 64f));

        Button menuBtn = HudUI.MakeButton(frame.transform, "MainMenuButton", "ANA MENÜYE DÖN", 22,
            ScreenArt.BorderQuiet, ScreenArt.SurfaceHi, (Color)ScreenArt.TextSecondary, GoToMainMenu, out _);
        HudUI.Place((RectTransform)menuBtn.transform, new Vector2(0.5f, 0f), new Vector2(172f, 34f), new Vector2(320f, 64f));

        UiReveal.Attach(frame.rectTransform);
        HudUI.EnsureEventSystem();

        Debug.Log("<color=red>OYUN KAYBEDİLDİ</color>");
        Time.timeScale = 0f;
    }

    private static void AddTeleRow(Transform parent, string key, string val, Color valColor, float y, float cardW)
    {
        TMP_Text k = HudUI.Text(parent, key + "_K", key, 16, (Color)ScreenArt.TextMuted, TextAlignmentOptions.MidlineLeft, 12f);
        k.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(k.rectTransform, 18f, y, cardW * 0.5f, 30f);

        TMP_Text v = HudUI.Text(parent, key + "_V", val, 18, valColor, TextAlignmentOptions.MidlineRight, 13f);
        v.fontStyle = FontStyles.Bold;
        v.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(v.rectTransform, cardW * 0.45f, y, cardW * 0.55f - 18f, 30f);
    }

    public static void Replay()
    {
        Time.timeScale = 1f;
        ScrapInventory.Reset();
        FuelInventory.Reset();
        BlueprintInventory.Reset();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public static void GoToMainMenu()
    {
        Time.timeScale = 1f;
        ScrapInventory.Reset();
        FuelInventory.Reset();
        BlueprintInventory.Reset();
        if (Application.CanStreamedLevelBeLoaded(MainMenuScene)) SceneManager.LoadScene(MainMenuScene);
        else SceneManager.LoadScene(0);
    }
}
