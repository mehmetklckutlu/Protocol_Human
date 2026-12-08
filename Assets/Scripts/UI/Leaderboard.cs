using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Yerel skor tablosu: görevi en hızlı tamamlayan 10 koşu (PlayerPrefs'te JSON olarak tutulur).
/// Zafer ekranında kayıt eklenir / isim verilir; Ayarlar > OYNANIŞ > Skor Tablosu ile de açılır.
/// </summary>
public static class Leaderboard
{
    public const int MaxEntries = 10;
    private const string PrefKey = "PH_Leaderboard";
    private const string PrefLastName = "PH_LastPlayerName";
    public const string DefaultName = "PH-01";

    [Serializable]
    public class Entry
    {
        public long id;
        public string name;
        public float time;
        public string date;
    }

    [Serializable]
    private class Data { public List<Entry> entries = new List<Entry>(); }

    public static event Action OnChanged;

    private static Data cache;

    public static string LastName
    {
        get
        {
            string n = PlayerPrefs.GetString(PrefLastName, DefaultName);
            return string.IsNullOrWhiteSpace(n) ? DefaultName : n;
        }
        set
        {
            PlayerPrefs.SetString(PrefLastName, Clean(value));
            PlayerPrefs.Save();
        }
    }

    public static IReadOnlyList<Entry> Entries => Load().entries;

    private static Data Load()
    {
        if (cache != null) return cache;
        cache = null;
        string json = PlayerPrefs.GetString(PrefKey, "");
        if (!string.IsNullOrEmpty(json))
        {
            try { cache = JsonUtility.FromJson<Data>(json); }
            catch { cache = null; }
        }
        if (cache == null) cache = new Data();
        if (cache.entries == null) cache.entries = new List<Entry>();
        Sort();
        return cache;
    }

    private static void Sort() => cache.entries.Sort((a, b) => a.time.CompareTo(b.time));

    private static void Save()
    {
        PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(Load()));
        PlayerPrefs.Save();
    }

    /// <summary>Yeni süreyi ekler. İlk 10'a girerse kaydın id'sini ve sırasını (1..10) döndürür; giremezse rank -1.</summary>
    public static long Submit(float time, string name, out int rank)
    {
        Data d = Load();
        Entry e = new Entry
        {
            id = DateTime.Now.Ticks,
            name = Clean(name),
            time = time,
            date = DateTime.Now.ToString("dd.MM.yyyy")
        };
        d.entries.Add(e);
        Sort();
        if (d.entries.Count > MaxEntries) d.entries.RemoveRange(MaxEntries, d.entries.Count - MaxEntries);
        rank = d.entries.IndexOf(e);
        if (rank >= 0) rank += 1;
        Save();
        OnChanged?.Invoke();
        return rank > 0 ? e.id : -1;
    }

    public static void Rename(long id, string name)
    {
        string n = Clean(name);
        LastName = n;
        foreach (Entry e in Load().entries)
            if (e.id == id) { e.name = n; break; }
        Save();
        OnChanged?.Invoke();
    }

    public static void Clear()
    {
        Load().entries.Clear();
        Save();
        OnChanged?.Invoke();
    }

    public static void ReloadFromPrefs()
    {
        cache = null;
        Load();
    }

    /// <summary>Verilen id'li tek bir skor kaydını siler.</summary>
    public static bool Remove(long id)
    {
        Data d = Load();
        int removed = d.entries.RemoveAll(e => e != null && e.id == id);
        if (removed <= 0) return false;
        Save();
        OnChanged?.Invoke();
        return true;
    }

    /// <summary>Verilen id'li kaydın adını ve süresini (saniye) güncelleyip yeniden sıralar.</summary>
    public static bool UpdateEntry(long id, string name, float time)
    {
        Data d = Load();
        for (int i = 0; i < d.entries.Count; i++)
        {
            Entry e = d.entries[i];
            if (e != null && e.id == id)
            {
                e.name = Clean(name);
                e.time = Mathf.Max(0.1f, time);
                Sort();
                Save();
                OnChanged?.Invoke();
                return true;
            }
        }
        return false;
    }

    private static string Clean(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return DefaultName;
        name = name.Trim().Replace("<", "").Replace(">", "");
        return name.Length > 16 ? name.Substring(0, 16) : name;
    }

    public static string CleanName(string name) => Clean(name);

    /// <summary>Metin içindeki PH-01 / PH01 kod adını oyuncunun seçtiği drone adıyla değiştirir.</summary>
    public static string FormatPlayerText(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        string playerName = LastName;
        return Regex.Replace(text, "PH-?01", _ => playerName);
    }

    // ------------------------------------------------------------------ liste görünümü (zafer ekranı ve pencere ortak)

    /// <summary>Verilen alana skor tablosu satırlarını çizer. highlightId satırı yeşil vurgulanır.</summary>
    public static List<TMP_Text> BuildList(RectTransform area, int rows, long highlightId, float rowH, float fontSize)
        => BuildList(area, rows, highlightId, rowH, fontSize, out _);

    /// <summary>Verilen alana skor tablosu satırlarını çizer. highlightId satırı yeşil vurgulanır ve liste dışındaysa son satıra eklenir.</summary>
    public static List<TMP_Text> BuildList(RectTransform area, int rows, long highlightId, float rowH, float fontSize, out TMP_Text highlightedNameText, Action<long> onDelete = null)
    {
        highlightedNameText = null;
        List<TMP_Text> nameTexts = new List<TMP_Text>();
        IReadOnlyList<Entry> list = Entries;
        float w = area.rect.width > 1f ? area.rect.width : area.sizeDelta.x;
        bool hasDelete = onDelete != null;
        float rowW = hasDelete ? Mathf.Max(120f, w - 46f) : w;

        // başlık satırı
        Row(area, "Head", 0f, rowW, rowH, fontSize * 0.78f, (Color)ScreenArt.TextMuted, "SIRA", "İSİM", "SÜRE", "TARİH", false, false, false, 0, null);
        ScreenArt.AddDivider(area, 8f, -rowH, w - 16f, (Color)ScreenArt.BorderQuiet, 2f);

        if (list.Count == 0)
        {
            TMP_Text empty = HudUI.Text(area, "Empty", "Henüz kayıt yok. Görevi tamamla ve ilk sıraya adını yazdır.",
                fontSize * 0.85f, (Color)ScreenArt.TextSecondary, TextAlignmentOptions.Center, 12f);
            TopPlace(empty.rectTransform, 12f, -rowH - 12f, w - 24f, rowH * 2.2f);
            return nameTexts;
        }

        int maxRows = Mathf.Min(rows, list.Count);
        int highlightIdx = -1;
        if (highlightId > 0)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].id == highlightId) { highlightIdx = i; break; }
            }
        }

        var indices = new List<int>(maxRows);
        if (highlightIdx >= maxRows && maxRows >= 2)
        {
            for (int i = 0; i < maxRows - 1; i++) indices.Add(i);
            indices.Add(highlightIdx);
        }
        else
        {
            for (int i = 0; i < maxRows; i++) indices.Add(i);
        }

        for (int r = 0; r < indices.Count; r++)
        {
            int idx = indices[r];
            Entry e = list[idx];
            bool mine = e.id == highlightId;
            Color col = mine ? (Color)HudArt.Green
                : idx == 0 ? new Color32(255, 214, 90, 255)
                : idx == 1 ? new Color32(203, 220, 228, 255)
                : idx == 2 ? new Color32(229, 160, 104, 255)
                : (Color)ScreenArt.TextPrimary;
            TMP_Text n = Row(area, "Row" + r, -(r + 1) * rowH - 6f, rowW, rowH, fontSize, col,
                "#" + (idx + 1), e.name, RunTimer.Format(e.time), e.date, mine, r % 2 == 1, hasDelete, w,
                hasDelete ? () => onDelete(e.id) : (Action)null);
            nameTexts.Add(n);
            if (mine) highlightedNameText = n;
        }
        return nameTexts;
    }

    private static TMP_Text Row(RectTransform area, string name, float y, float w, float h, float size, Color col,
                                string a, string b, string c, string d, bool highlight, bool zebra,
                                bool showDelete, float totalW, Action onDelete)
    {
        RectTransform row = HudUI.Rect(area, name);
        TopPlace(row, 0f, y, showDelete ? totalW : w, h);
        if (highlight || zebra)
        {
            Image bg = row.gameObject.AddComponent<Image>();
            bg.sprite = HudArt.Solid;
            bg.color = highlight ? new Color(0.16f, 0.62f, 0.34f, 0.24f) : new Color(1f, 1f, 1f, 0.025f);
            bg.raycastTarget = false;
        }
        Cell(row, a, size, col, TextAlignmentOptions.MidlineLeft, 12f, w * 0.14f, h);
        TMP_Text nameT = Cell(row, b, size, col, TextAlignmentOptions.MidlineLeft, 12f + w * 0.14f, w * 0.38f, h);
        Cell(row, c, size, col, TextAlignmentOptions.MidlineRight, w * 0.52f, w * 0.21f, h);
        Cell(row, d, size * 0.78f, (Color)ScreenArt.TextMuted, TextAlignmentOptions.MidlineRight, w * 0.73f, w * 0.27f - 12f, h);

        if (showDelete && onDelete != null)
        {
            float btnH = Mathf.Max(22f, h - 8f);
            Button del = HudUI.MakeButton(row, "Del", "X", Mathf.Clamp(size * 0.75f, 13f, 18f),
                new Color32(168, 52, 52, 255), new Color32(58, 16, 18, 255), (Color)HudArt.Red, () => onDelete(), out _);
            TopPlace((RectTransform)del.transform, totalW - 40f, -Mathf.Round((h - btnH) * 0.5f), 34f, btnH);
        }
        return nameT;
    }

    private static TMP_Text Cell(RectTransform row, string text, float size, Color col, TextAlignmentOptions align,
                                 float x, float w, float h)
    {
        TMP_Text t = HudUI.Text(row, "Cell", text, size, col, align, size * 0.6f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        TopPlace(t.rectTransform, x, 0f, w, h);
        return t;
    }

    private static void TopPlace(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    // ------------------------------------------------------------------ pencere

    private static GameObject overlay;
    private static RectTransform overlayListArea;
    private static GameObject overlayAdminBadge;
    private static Button overlayCloseBtn;
    private static Button overlayClearBtn;
    private static TMP_Text overlayClearLabel;
    private static bool overlayAdminMode;
    private static bool overlayClearArmed;

    public static bool IsOverlayOpen => overlay != null;

    public static void ShowOverlay()
    {
        if (overlay != null) return;
        HudUI.EnsureEventSystem();
        overlayAdminMode = false;
        overlayClearArmed = false;

        Canvas canvas = HudUI.MakeCanvas("LeaderboardCanvas", 950);
        overlay = canvas.gameObject;
        overlay.AddComponent<AdminHotkeys>();

        ScreenArt.AddDim(overlay.transform, 0.84f);

        const float W = 800f, H = 680f;
        Image frame = HudUI.Panel(overlay.transform, "Frame", HudArt.CyanMid, ScreenArt.BgDeep);
        frame.raycastTarget = true;
        HudUI.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
        ScreenArt.AddScanlines(frame.transform, 0.04f);
        ScreenArt.AddTopBar(frame.transform, W, "ARŞİV // SKOR TABLOSU", "EN HIZLI 10 KOŞU", (Color)HudArt.Cyan);

        RectTransform ic = HudUI.Rect(frame.transform, "Trophy");
        TopPlace(ic, 34f, -64f, 40f, 40f);
        Image icImg = ic.gameObject.AddComponent<Image>();
        icImg.sprite = HudArt.TrophyIcon;
        icImg.preserveAspect = true;
        icImg.raycastTarget = false;

        TMP_Text title = HudUI.Text(frame.transform, "Title", "Skor Tablosu", 38, (Color)ScreenArt.TextPrimary, TextAlignmentOptions.MidlineLeft);
        title.fontStyle = FontStyles.Bold;
        TopPlace(title.rectTransform, 88f, -58f, 380f, 48f);

        Image badge = ScreenArt.AddInsetCard(frame.transform, "AdminBadge", new Color32(168, 52, 52, 255),
            new Color32(46, 16, 18, 255), W - 278f, -64f, 246f, 36f);
        TMP_Text badgeText = HudUI.Text(badge.transform, "Label", "ADMIN MODU (CTRL+SHIFT+A)", 13,
            (Color)HudArt.Amber, TextAlignmentOptions.Center, 10f);
        badgeText.fontStyle = FontStyles.Bold;
        badgeText.textWrappingMode = TextWrappingModes.NoWrap;
        overlayAdminBadge = badge.gameObject;

        Image listCard = ScreenArt.AddInsetCard(frame.transform, "ListCard", ScreenArt.BorderQuiet, ScreenArt.Surface, 32f, -124f, W - 64f, 444f);
        overlayListArea = HudUI.Rect(listCard.transform, "List");
        TopPlace(overlayListArea, 16f, -12f, W - 96f, 420f);

        overlayCloseBtn = HudUI.MakeButton(frame.transform, "CloseButton", "KAPAT", 22,
            HudArt.CyanMid, ScreenArt.SurfaceHi, (Color)ScreenArt.TextPrimary, HideOverlay, out _);

        overlayClearBtn = HudUI.MakeButton(frame.transform, "ClearAllButton", "TÜMÜNÜ SİL", 20,
            new Color32(168, 52, 52, 255), new Color32(58, 16, 18, 255), (Color)HudArt.Red, OnClearAllClicked, out overlayClearLabel);

        ApplyOverlayAdminState();
        RefreshOverlayList();

        UiReveal.Attach(frame.rectTransform);
        Sfx.Play("dialog_open", 0.6f);
    }

    private static void ToggleOverlayAdminMode()
    {
        if (overlay == null) return;
        overlayAdminMode = !overlayAdminMode;
        overlayClearArmed = false;
        ApplyOverlayAdminState();
        RefreshOverlayList();
        Sfx.Play("ui_click", 0.65f);
    }

    private static void ApplyOverlayAdminState()
    {
        if (overlayAdminBadge != null) overlayAdminBadge.SetActive(overlayAdminMode);
        if (overlayClearBtn != null)
        {
            overlayClearBtn.gameObject.SetActive(overlayAdminMode);
            HudUI.Place((RectTransform)overlayClearBtn.transform, new Vector2(0.5f, 0f), new Vector2(146f, 28f), new Vector2(260f, 58f));
        }
        if (overlayClearLabel != null)
            overlayClearLabel.text = overlayClearArmed ? "EMİN MİSİN?" : "TÜMÜNÜ SİL";
        if (overlayCloseBtn != null)
            HudUI.Place((RectTransform)overlayCloseBtn.transform, new Vector2(0.5f, 0f),
                new Vector2(overlayAdminMode ? -146f : 0f, 28f), new Vector2(260f, 58f));
    }

    private static void RefreshOverlayList()
    {
        if (overlayListArea == null) return;
        for (int i = overlayListArea.childCount - 1; i >= 0; i--)
            UnityEngine.Object.Destroy(overlayListArea.GetChild(i).gameObject);

        Action<long> onDelete = overlayAdminMode ? id =>
        {
            Remove(id);
            overlayClearArmed = false;
            ApplyOverlayAdminState();
            RefreshOverlayList();
            Sfx.Play("ui_click", 0.7f);
        } : (Action<long>)null;

        BuildList(overlayListArea, MaxEntries, -1, 36f, 22f, out _, onDelete);
    }

    private static void OnClearAllClicked()
    {
        if (!overlayClearArmed)
        {
            overlayClearArmed = true;
            ApplyOverlayAdminState();
            Sfx.Play("ui_click", 0.6f);
            return;
        }
        Clear();
        overlayClearArmed = false;
        ApplyOverlayAdminState();
        RefreshOverlayList();
        Sfx.Play("ui_click", 0.75f);
    }

    public static void HideOverlay()
    {
        if (overlay == null) return;
        UnityEngine.Object.Destroy(overlay);
        overlay = null;
        overlayListArea = null;
        overlayAdminBadge = null;
        overlayCloseBtn = null;
        overlayClearBtn = null;
        overlayClearLabel = null;
        overlayAdminMode = false;
        overlayClearArmed = false;
        Sfx.Play("ui_click", 0.7f);
    }

    private class AdminHotkeys : MonoBehaviour
    {
        private void Update()
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (ctrl && shift && Input.GetKeyDown(KeyCode.A))
                ToggleOverlayAdminMode();
        }
    }

    // ------------------------------------------------------------------ isim kutusu

    /// <summary>HUD temalı, piksel fontlu tek satırlık yazı kutusu.</summary>
    public static TMP_InputField MakeInput(Transform parent, string name, string value, float fontSize)
    {
        RectTransform rt = HudUI.Rect(parent, name);
        Image bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = HudArt.Panel(HudArt.CyanMid, new Color32(6, 16, 22, 255));
        bg.type = Image.Type.Sliced;

        RectTransform viewport = HudUI.Rect(rt, "Viewport");
        HudUI.Stretch(viewport, 14f, 14f, 4f, 4f);
        viewport.gameObject.AddComponent<RectMask2D>();

        TMP_Text text = HudUI.Text(viewport, "Text", "", fontSize, (Color)HudArt.White, TextAlignmentOptions.MidlineLeft);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.richText = false;

        TMP_Text ph = HudUI.Text(viewport, "Placeholder", "İsmini yaz...", fontSize, new Color(1f, 1f, 1f, 0.3f), TextAlignmentOptions.MidlineLeft);
        ph.textWrappingMode = TextWrappingModes.NoWrap;

        TMP_InputField input = rt.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic = bg;
        input.textViewport = viewport;
        input.textComponent = text;
        input.placeholder = ph;
        input.fontAsset = text.font;
        input.pointSize = fontSize;
        input.characterLimit = 16;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.richText = false;
        input.caretColor = HudArt.Cyan;
        input.customCaretColor = true;
        input.caretWidth = 3;
        input.selectionColor = new Color(0.35f, 0.95f, 1f, 0.35f);
        input.text = value;
        return input;
    }
}
