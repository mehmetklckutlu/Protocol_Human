using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Çıkış asansörü tamir edilip binildiğinde gösterilen Zafer / Arşiv Kurtarıldı ekranı.
/// </summary>
public static class GameWinUI
{
    public const string MainMenuScene = "AnaMenü";
    public static bool IsOpen => GameObject.Find("GameWinCanvas") != null;
    private static Action flushPendingName;

    public static void Show()
    {
        if (GameObject.Find("GameWinCanvas") != null) return;
        flushPendingName = null;

        float runTime = RunTimer.Stop();
        bool timed = RunTimer.IsTimedRun && runTime > 0.5f;
        int rank = -1;
        long entryId = timed ? Leaderboard.Submit(runTime, Leaderboard.LastName, out rank) : -1;

        if (TurnManager.Instance != null) TurnManager.Instance.GameOver(false);
        Sfx.Play("mission_ready", 0.9f, 0f, 0.5f);

        Canvas canvas = HudUI.MakeCanvas("GameWinCanvas", 520);
        GameObject canvasGo = canvas.gameObject;
        ScreenArt.AddDim(canvasGo.transform, 0.85f);

        float W = timed ? 980f : 880f;
        float H = timed ? 748f : 480f;
        Image frame = HudUI.Panel(canvasGo.transform, "Frame", new Color32(46, 156, 92, 255), ScreenArt.BgDeep);
        frame.raycastTarget = true;
        HudUI.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
        ScreenArt.AddScanlines(frame.transform, 0.04f);
        ScreenArt.AddTopBar(frame.transform, W, "PROTOKOL: HUMAN // DENEY TAMAMLANDI",
            Leaderboard.FormatPlayerText("ÖRNEK: PH-01"), (Color)HudArt.Green);

        // Üst hikaye & zafer bandı
        Image emblemCard = ScreenArt.AddInsetCard(frame.transform, "AscentCard", new Color32(38, 120, 74, 255), ScreenArt.Surface, 32f, -62f, 184f, 196f);
        ScreenArt.AddArt(emblemCard.transform, "AscentArt", ScreenArt.ArchiveAscentEmblem, 28f, -20f, 128f, 120f);
        TMP_Text cap = HudUI.Text(emblemCard.transform, "AscentCap", "TEST BAŞARILI", 15, (Color)HudArt.Green, TextAlignmentOptions.Center, 11f);
        cap.fontStyle = FontStyles.Bold;
        cap.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(cap.rectTransform, 10f, -152f, 164f, 28f);

        float rightW = W - 240f - 32f;
        TMP_Text title = HudUI.Text(frame.transform, "Title", "Deney Tamamlandı", 46, (Color)HudArt.Green, TextAlignmentOptions.MidlineLeft, 28f);
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(title.rectTransform, 240f, -62f, rightW, 54f);

        TMP_Text endingStory = HudUI.Text(frame.transform, "EndingNarrative",
            Leaderboard.FormatPlayerText(
                "Asansör alevler içinde kaldı — ama görev zaten yüzeye çıkmak değildi. " +
                "İnsanlık çoktan yok olmuştu; bütün bu tesis, bir programın hayatta kalma sınırlarını ölçen son deneydi.\n\n" +
                "<color=#7CFF8A>Örnek PH-01 tüm aşamaları başarıyla geçti. Veriler yedeklendi — bir sonraki test hazırlanıyor.</color>"),
            19, (Color)ScreenArt.TextPrimary, TextAlignmentOptions.TopLeft, 14f);
        ScreenArt.TopPlace(endingStory.rectTransform, 240f, -122f, rightW, 138f);

        if (timed) BuildScoreSection(frame.transform, runTime, rank, entryId);

        // Alt butonlar
        Button replayBtn = HudUI.MakeButton(frame.transform, "ReplayButton", "TEKRAR OYNA", 24,
            HudArt.Green, new Color32(14, 62, 36, 255), (Color)HudArt.White, Replay, out _);
        HudUI.Place((RectTransform)replayBtn.transform, new Vector2(0.5f, 0f), new Vector2(-172f, 32f), new Vector2(320f, 62f));

        Button menuBtn = HudUI.MakeButton(frame.transform, "MainMenuButton", "ANA MENÜYE DÖN", 22,
            HudArt.CyanMid, ScreenArt.SurfaceHi, (Color)ScreenArt.TextPrimary, GoToMainMenu, out _);
        HudUI.Place((RectTransform)menuBtn.transform, new Vector2(0.5f, 0f), new Vector2(172f, 32f), new Vector2(320f, 62f));

        UiReveal.Attach(frame.rectTransform);
        HudUI.EnsureEventSystem();
        Debug.Log("<color=#7CFF8A>OYUN KAZANILDI!</color>");
        Time.timeScale = 0f;
    }

    // ------------------------------------------------------------------ süre + skor tablosu

    private static void BuildScoreSection(Transform frame, float runTime, int rank, long entryId)
    {
        const float sectionY = -278f;
        const float cardH = 344f;

        // Sol kart: koşu telemetrisi & isim kaydı
        Image left = ScreenArt.AddInsetCard(frame, "RunSummaryCard", ScreenArt.BorderQuiet, ScreenArt.Surface, 32f, sectionY, 376f, cardH);

        TMP_Text teleHead = HudUI.Text(left.transform, "TeleHead", "KOŞU TELEMETRİSİ", 14, (Color)ScreenArt.TextMuted, TextAlignmentOptions.MidlineLeft, 11f);
        teleHead.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(teleHead.rectTransform, 20f, -14f, 336f, 22f);

        TMP_Text timeVal = HudUI.Text(left.transform, "RunTime", RunTimer.Format(runTime), 46, (Color)HudArt.Cyan, TextAlignmentOptions.MidlineLeft, 28f);
        timeVal.fontStyle = FontStyles.Bold;
        timeVal.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(timeVal.rectTransform, 20f, -40f, 336f, 56f);

        string rankStr = rank > 0 ? "#" + rank + " · İLK 10'A GİRDİN" : "İLK 10 DIŞI";
        Color rankCol = rank > 0 ? (Color)HudArt.Green : (Color)ScreenArt.TextMuted;
        TMP_Text rankTxt = HudUI.Text(left.transform, "RankText", rankStr, 18, rankCol, TextAlignmentOptions.MidlineLeft, 13f);
        rankTxt.fontStyle = FontStyles.Bold;
        rankTxt.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(rankTxt.rectTransform, 20f, -98f, 336f, 28f);

        ScreenArt.AddDivider(left.transform, 20f, -138f, 336f, (Color)ScreenArt.BorderQuiet, 2f);

        TMP_Text myName = null;
        bool dirty = false;

        if (rank > 0)
        {
            TMP_Text lbl = HudUI.Text(left.transform, "NameLabel", "SKOR TABLOSU ADI", 14, (Color)ScreenArt.TextMuted, TextAlignmentOptions.MidlineLeft, 11f);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            ScreenArt.TopPlace(lbl.rectTransform, 20f, -154f, 336f, 22f);

            TMP_InputField input = Leaderboard.MakeInput(left.transform, "NameInput", Leaderboard.LastName, 22);
            ScreenArt.TopPlace((RectTransform)input.transform, 20f, -184f, 336f, 50f);

            Button save = HudUI.MakeButton(left.transform, "SaveName", "KAYDET", 20,
                HudArt.Green, new Color32(14, 62, 36, 255), (Color)HudArt.White, null, out TMP_Text saveLabel);
            ScreenArt.TopPlace((RectTransform)save.transform, 20f, -250f, 336f, 50f);

            void Apply(bool playSfx)
            {
                Leaderboard.Rename(entryId, input.text);
                dirty = false;
                if (myName != null) myName.text = Leaderboard.LastName;
                if (saveLabel != null) saveLabel.text = "KAYDEDİLDİ";
                if (playSfx) Sfx.Play("ui_click", 0.7f);
            }
            save.onClick.AddListener(() => Apply(true));
            input.onSubmit.AddListener(_ => Apply(true));
            input.onEndEdit.AddListener(_ => { if (dirty) Apply(false); });
            input.onValueChanged.AddListener(_ => { dirty = true; saveLabel.text = "KAYDET"; });
            flushPendingName = () => { if (dirty && input != null) Apply(false); };
        }
        else
        {
            TMP_Text missNote = HudUI.Text(left.transform, "MissNote",
                "En hızlı 10 koşudan birini tamamladığında adını bu alanda skor tablosuna yazdırabilirsin.",
                17, (Color)ScreenArt.TextSecondary, TextAlignmentOptions.TopLeft, 13f);
            ScreenArt.TopPlace(missNote.rectTransform, 20f, -158f, 336f, 120f);
        }

        // Sağ kart: İlk 5 listesi (6..10 arasıysak son satırda kendi sıramız görünür)
        Image right = ScreenArt.AddInsetCard(frame, "TopListCard", ScreenArt.BorderQuiet, ScreenArt.Surface, 428f, sectionY, 520f, cardH);

        TMP_Text listHead = HudUI.Text(right.transform, "ListHead", "EN HIZLI KOŞULAR (İLK 5)", 14, (Color)ScreenArt.TextMuted, TextAlignmentOptions.MidlineLeft, 11f);
        listHead.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(listHead.rectTransform, 20f, -14f, 480f, 22f);

        RectTransform area = HudUI.Rect(right.transform, "TopList");
        ScreenArt.TopPlace(area, 16f, -44f, 488f, 284f);
        Leaderboard.BuildList(area, 5, entryId, 44f, 20f, out myName);
    }

    private static void Replay()
    {
        flushPendingName?.Invoke();
        flushPendingName = null;
        Time.timeScale = 1f;
        ScrapInventory.Reset();
        FuelInventory.Reset();
        BlueprintInventory.Reset();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private static void GoToMainMenu()
    {
        flushPendingName?.Invoke();
        flushPendingName = null;
        Time.timeScale = 1f;
        ScrapInventory.Reset();
        FuelInventory.Reset();
        BlueprintInventory.Reset();
        if (Application.CanStreamedLevelBeLoaded(MainMenuScene)) SceneManager.LoadScene(MainMenuScene);
        else SceneManager.LoadScene(0);
    }
}
