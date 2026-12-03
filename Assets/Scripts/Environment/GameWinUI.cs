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
        HudUI.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 440f));
        HudUI.Accent(frame.transform, (Color)HudArt.Green, 140f);

        TMP_Text status = HudUI.Text(frame.transform, "Status", "ÇIKIŞ ASANSÖRÜ AKTİF · YÜZEYE ULAŞILDI", 20,
            (Color)HudArt.Dim, TextAlignmentOptions.Center, 12f);
        status.textWrappingMode = TextWrappingModes.NoWrap;
        HudUI.Place(status.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(740f, 30f));

        TMP_Text title = HudUI.Text(frame.transform, "Title", "GÖREV TAMAMLANDI", 68, (Color)HudArt.Green,
            TextAlignmentOptions.Center, 36f);
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        HudUI.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 64f), new Vector2(760f, 92f));

        TMP_Text sub = HudUI.Text(frame.transform, "Sub",
            "PH-01 üç yakıtı yerleştirdi, çıkış asansörünü tamir etti ve insanlığın son verisini ele geçirmek için üst kata ulaştı.",
            22, (Color)HudArt.White, TextAlignmentOptions.Center, 15f);
        HudUI.Place(sub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(700f, 70f));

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
