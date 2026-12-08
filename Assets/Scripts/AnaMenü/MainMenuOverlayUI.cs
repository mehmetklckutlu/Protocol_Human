using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Ana Menü sağ altındaki canlı Skor Tablosu (İlk 5) ve orta sütundaki OYNA / AYARLAR / PROTOCOL / ÇIKIŞ dizilimi.
/// Sahne ilk yüklendiğinde kendiliğinden kurulur; yalnızca AnaMenü sahnesinde aktiftir.
/// </summary>
public class MainMenuOverlayUI : MonoBehaviour
{
    private const string MainMenuScene = "AnaMenü";

    private static MainMenuOverlayUI instance;

    private GameObject canvasRoot;
    private RectTransform listArea;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        GameObject go = new GameObject("[MainMenuOverlayUI]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<MainMenuOverlayUI>();
        instance.Build();
        SceneManager.sceneLoaded += (s, m) => instance?.OnSceneChanged(s.name);
        Leaderboard.OnChanged += OnLeaderboardChanged;
        instance.OnSceneChanged(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            Leaderboard.OnChanged -= OnLeaderboardChanged;
            instance = null;
        }
    }

    private static void OnLeaderboardChanged()
    {
        if (instance != null && instance.canvasRoot != null && instance.canvasRoot.activeSelf)
            instance.RefreshLeaderboard();
    }

    private void OnSceneChanged(string sceneName)
    {
        if (canvasRoot == null) return;
        bool isMenu = sceneName == MainMenuScene;
        canvasRoot.SetActive(isMenu);
        if (isMenu)
        {
            HudUI.EnsureEventSystem();
            EnsureMainMenuButtonStack();
            RefreshLeaderboard();
        }
    }

    private void EnsureMainMenuButtonStack()
    {
        playButton[] buttons = FindObjectsByType<playButton>(FindObjectsSortMode.None);
        playButton oyna = null, ayarlar = null, protocol = null, cikis = null;

        for (int i = 0; i < buttons.Length; i++)
        {
            playButton pb = buttons[i];
            if (pb == null) continue;
            switch (pb.buttonType)
            {
                case MenuButtonType.Oyna: oyna = pb; break;
                case MenuButtonType.Ayarlar: ayarlar = pb; break;
                case MenuButtonType.Protocol: protocol = pb; break;
                case MenuButtonType.Cikis: cikis = pb; break;
            }
        }

        if (oyna == null || ayarlar == null || cikis == null) return;

        if (protocol == null)
        {
            GameObject clone = Instantiate(ayarlar.gameObject, ayarlar.transform.parent);
            clone.name = "Buton_Protocol";
            protocol = clone.GetComponent<playButton>();
            protocol.buttonType = MenuButtonType.Protocol;
            protocol.ApplyUnifiedSprite();
        }

        float x = oyna.transform.position.x;
        float z = oyna.transform.position.z;
        oyna.transform.position = new Vector3(x, 0.55f, z);
        ayarlar.transform.position = new Vector3(x, -0.65f, z);
        protocol.transform.position = new Vector3(x, -1.85f, z);
        cikis.transform.position = new Vector3(x, -3.05f, z);
    }

    private void Build()
    {
        Canvas canvas = HudUI.MakeCanvas("MainMenuHudCanvas", 10, transform, true);
        canvasRoot = canvas.gameObject;

        // Sağ alt köşe: üstteki PROTOCOL: HUMAN monitörünün tamamen altında kalır
        const float W = 440f, H = 372f;
        RectTransform dock = HudUI.Rect(canvasRoot.transform, "MenuSideDock");
        dock.anchorMin = dock.anchorMax = new Vector2(1f, 0f);
        dock.pivot = new Vector2(1f, 0f);
        dock.anchoredPosition = new Vector2(-42f, 44f);
        dock.sizeDelta = new Vector2(W, H);

        Image boardCard = ScreenArt.AddInsetCard(dock, "LeaderboardCard", HudArt.CyanMid, new Color32(10, 19, 26, 238), 0f, 0f, W, H);

        ScreenArt.AddArt(boardCard.transform, "TrophyIcon", HudArt.TrophyIcon, 18f, -14f, 24f, 24f);
        TMP_Text boardTitle = HudUI.Text(boardCard.transform, "BoardTitle", "SKOR TABLOSU", 21, (Color)HudArt.Cyan, TextAlignmentOptions.MidlineLeft, 15f);
        boardTitle.fontStyle = FontStyles.Bold;
        boardTitle.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(boardTitle.rectTransform, 50f, -11f, 240f, 30f);

        TMP_Text topBadge = HudUI.Text(boardCard.transform, "TopBadge", "İLK 5", 14, (Color)ScreenArt.TextMuted, TextAlignmentOptions.MidlineRight, 11f);
        topBadge.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(topBadge.rectTransform, 290f, -12f, 132f, 28f);

        ScreenArt.AddDivider(boardCard.transform, 16f, -48f, W - 32f, (Color)ScreenArt.BorderQuiet, 2f);

        listArea = HudUI.Rect(boardCard.transform, "ListArea");
        ScreenArt.TopPlace(listArea, 14f, -56f, W - 28f, 242f);

        Button allBtn = HudUI.MakeButton(boardCard.transform, "AllRanksButton", "TÜM SIRALAMA (10)", 18,
            ScreenArt.BorderQuiet, ScreenArt.SurfaceHi, (Color)ScreenArt.TextSecondary, Leaderboard.ShowOverlay, out _);
        ScreenArt.TopPlace((RectTransform)allBtn.transform, 18f, -312f, W - 36f, 44f);
    }

    public void RefreshLeaderboard()
    {
        if (listArea == null) return;
        for (int i = listArea.childCount - 1; i >= 0; i--)
            Destroy(listArea.GetChild(i).gameObject);

        Leaderboard.BuildList(listArea, 5, -1, 38f, 18f);
    }
}
