using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Çıkış asansörü tamir edilip binildiğinde gösterilen Zafer / Oyun Sonu ekranı.
/// </summary>
public static class GameWinUI
{
    public const string MainMenuScene = "AnaMenü";

    public static void Show()
    {
        if (GameObject.Find("GameWinCanvas") != null) return;

        // Süreyi dondur ve (ana seviyedeyse) skor tablosuna yaz
        float runTime = RunTimer.Stop();
        bool timed = RunTimer.IsTimedRun && runTime > 0.5f;
        int rank = -1;
        long entryId = timed ? Leaderboard.Submit(runTime, Leaderboard.LastName, out rank) : -1;

        if (TurnManager.Instance != null) TurnManager.Instance.GameOver(false);

        Sfx.Play("mission_ready", 0.9f, 0f, 0.5f);

        Canvas canvas = HudUI.MakeCanvas("GameWinCanvas", 520);
        GameObject canvasGo = canvas.gameObject;

        GameObject bg = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(canvasGo.transform, false);
        HudUI.Stretch((RectTransform)bg.transform);
        bg.GetComponent<Image>().color = new Color(0f, 0.02f, 0.03f, 0.82f);

        Image frame = HudUI.Panel(canvasGo.transform, "Frame", new Color32(40, 150, 80, 255), new Color32(8, 28, 22, 244));
        frame.raycastTarget = true;
        float frameH = timed ? 800f : 440f;
        HudUI.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, frameH));
        HudUI.Accent(frame.transform, (Color)HudArt.Green, 140f);

        TMP_Text status = HudUI.Text(frame.transform, "Status", "ÇIKIŞ ASANSÖRÜ AKTİF · YÜZEYE ULAŞILDI", 20,
            (Color)HudArt.Dim, TextAlignmentOptions.Center, 12f);
        status.textWrappingMode = TextWrappingModes.NoWrap;
        HudUI.Place(status.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(740f, 30f));

        TMP_Text title = HudUI.Text(frame.transform, "Title", "GÖREV TAMAMLANDI", 68, (Color)HudArt.Green,
            TextAlignmentOptions.Center, 36f);
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        HudUI.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -76f), new Vector2(760f, 92f));

        TMP_Text sub = HudUI.Text(frame.transform, "Sub",
            "PH-01 üç yakıtı yerleştirdi, çıkış asansörünü tamir etti ve insanlığın son verisini ele geçirmek için üst kata ulaştı.",
            22, (Color)HudArt.White, TextAlignmentOptions.Center, 15f);
        HudUI.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -176f), new Vector2(700f, 70f));

        if (timed) BuildScoreSection(frame.transform, runTime, rank, entryId);

        Button replayBtn = HudUI.MakeButton(frame.transform, "ReplayButton", "TEKRAR OYNA", 26,
            HudArt.Green, new Color32(14, 64, 38, 255), (Color)HudArt.White, Replay, out _);
        HudUI.Place((RectTransform)replayBtn.transform, new Vector2(0.5f, 0f), new Vector2(-175f, 40f), new Vector2(320f, 74f));

        Button menuBtn = HudUI.MakeButton(frame.transform, "MainMenuButton", "ANA MENÜYE DÖN", 26,
            HudArt.CyanMid, new Color32(14, 60, 78, 255), (Color)HudArt.White, GoToMainMenu, out _);
        HudUI.Place((RectTransform)menuBtn.transform, new Vector2(0.5f, 0f), new Vector2(175f, 40f), new Vector2(320f, 74f));

        HudUI.EnsureEventSystem();
        Debug.Log("<color=#7CFF8A>OYUN KAZANILDI!</color>");
        Time.timeScale = 0f;
    }

    // ------------------------------------------------------------------ süre + skor tablosu

    private static void BuildScoreSection(Transform frame, float runTime, int rank, long entryId)
    {
        // Süre ve sıra
        string rankText = rank > 0 ? "  ·  <color=#7CFF8A>" + rank + ". SIRA</color>" : "  ·  <color=#8AA0AA>İLK 10'A GİREMEDİN</color>";
        TMP_Text time = HudUI.Text(frame, "RunTime", "SÜRE  <color=#59F2FF>" + RunTimer.Format(runTime) + "</color>" + rankText,
            30, (Color)HudArt.White, TextAlignmentOptions.Center, 18f);
        time.textWrappingMode = TextWrappingModes.NoWrap;
        HudUI.Place(time.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -256f), new Vector2(740f, 42f));

        List<TMP_Text> names = null;
        TMP_Text myName = null;

        // İsim kutusu (sadece ilk 10'a girdiyse)
        if (rank > 0)
        {
            TMP_Text lbl = HudUI.Text(frame, "NameLabel", "İSİM", 22, (Color)HudArt.Dim, TextAlignmentOptions.MidlineRight);
            HudUI.Place(lbl.rectTransform, new Vector2(0.5f, 1f), new Vector2(-300f, -310f), new Vector2(100f, 50f));

            TMP_InputField input = Leaderboard.MakeInput(frame, "NameInput", Leaderboard.LastName, 24);
            HudUI.Place((RectTransform)input.transform, new Vector2(0.5f, 1f), new Vector2(-30f, -310f), new Vector2(380f, 50f));

            Button save = HudUI.MakeButton(frame, "SaveName", "KAYDET", 22,
                HudArt.Green, new Color32(14, 64, 38, 255), (Color)HudArt.White, null, out TMP_Text saveLabel);
            HudUI.Place((RectTransform)save.transform, new Vector2(0.5f, 1f), new Vector2(255f, -310f), new Vector2(150f, 50f));

            void Apply()
            {
                Leaderboard.Rename(entryId, input.text);
                if (myName != null) myName.text = Leaderboard.LastName;
                saveLabel.text = "KAYDEDİLDİ";
                Sfx.Play("ui_click", 0.7f);
            }
            save.onClick.AddListener(Apply);
            input.onSubmit.AddListener(_ => Apply());
            input.onValueChanged.AddListener(_ => saveLabel.text = "KAYDET");
        }

        // İlk 5 listesi
        RectTransform area = HudUI.Rect(frame, "TopList");
        area.anchorMin = area.anchorMax = area.pivot = new Vector2(0.5f, 1f);
        area.anchoredPosition = new Vector2(0f, rank > 0 ? -380f : -320f);
        area.sizeDelta = new Vector2(700f, 220f);
        names = Leaderboard.BuildList(area, 5, entryId, 34f, 22f);

        IReadOnlyList<Leaderboard.Entry> list = Leaderboard.Entries;
        for (int i = 0; i < names.Count && i < list.Count; i++)
            if (list[i].id == entryId) myName = names[i];
    }

    private static void Replay()
    {
        Time.timeScale = 1f;
        ScrapInventory.Reset();
        FuelInventory.Reset();
        BlueprintInventory.Reset();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private static void GoToMainMenu()
    {
        Time.timeScale = 1f;
        ScrapInventory.Reset();
        FuelInventory.Reset();
        BlueprintInventory.Reset();
        if (Application.CanStreamedLevelBeLoaded(MainMenuScene)) SceneManager.LoadScene(MainMenuScene);
        else SceneManager.LoadScene(0);
    }
}
