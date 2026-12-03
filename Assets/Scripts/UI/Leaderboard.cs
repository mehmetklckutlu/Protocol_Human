using System;
using System.Collections.Generic;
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

    private static Data cache;

    public static string LastName
    {
        get
        {
            string n = PlayerPrefs.GetString(PrefLastName, DefaultName);
            return string.IsNullOrWhiteSpace(n) ? DefaultName : n;
        }
        set { PlayerPrefs.SetString(PrefLastName, value); }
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
        return rank > 0 ? e.id : -1;
    }

    public static void Rename(long id, string name)
    {
        string n = Clean(name);
        LastName = n;
        foreach (Entry e in Load().entries)
            if (e.id == id) { e.name = n; break; }
        Save();
    }

    public static void Clear()
    {
        Load().entries.Clear();
        Save();
    }

    private static string Clean(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return DefaultName;
        name = name.Trim().Replace("<", "").Replace(">", "");
        return name.Length > 16 ? name.Substring(0, 16) : name;
    }

    // ------------------------------------------------------------------ liste görünümü (zafer ekranı ve pencere ortak)

    /// <summary>Verilen alana skor tablosu satırlarını çizer. highlightId satırı yeşil vurgulanır.</summary>
    public static List<TMP_Text> BuildList(RectTransform area, int rows, long highlightId, float rowH, float fontSize)
    {
        List<TMP_Text> nameTexts = new List<TMP_Text>();
        IReadOnlyList<Entry> list = Entries;
        float w = area.rect.width > 1f ? area.rect.width : area.sizeDelta.x;

        // başlık satırı
        Row(area, "Head", 0f, w, rowH, fontSize * 0.8f, (Color)HudArt.Dim, "SIRA", "İSİM", "SÜRE", "TARİH", false);

        if (list.Count == 0)
        {
            TMP_Text empty = HudUI.Text(area, "Empty", "Henüz kayıt yok. Görevi tamamla ve ilk sıraya adını yazdır!",
                fontSize * 0.85f, (Color)HudArt.Dim, TextAlignmentOptions.Center, 12f);
            TopPlace(empty.rectTransform, 0f, -rowH - 10f, w, rowH * 2f);
            return nameTexts;
        }

        for (int i = 0; i < Mathf.Min(rows, list.Count); i++)
        {
            Entry e = list[i];
            bool mine = e.id == highlightId;
            Color col = mine ? (Color)HudArt.Green : i == 0 ? new Color32(255, 214, 90, 255) : (Color)HudArt.White;
            TMP_Text n = Row(area, "Row" + i, -(i + 1) * rowH - 4f, w, rowH, fontSize, col,
                "#" + (i + 1), e.name, RunTimer.Format(e.time), e.date, mine);
            nameTexts.Add(n);
        }
        return nameTexts;
    }

    private static TMP_Text Row(RectTransform area, string name, float y, float w, float h, float size, Color col,
                                string a, string b, string c, string d, bool highlight)
    {
        RectTransform row = HudUI.Rect(area, name);
        TopPlace(row, 0f, y, w, h);
        if (highlight)
        {
            Image hl = row.gameObject.AddComponent<Image>();
            hl.sprite = HudArt.Solid;
            hl.color = new Color(0.16f, 0.6f, 0.32f, 0.22f);
            hl.raycastTarget = false;
        }
        Cell(row, a, size, col, TextAlignmentOptions.MidlineLeft, 12f, w * 0.12f, h);
        TMP_Text nameT = Cell(row, b, size, col, TextAlignmentOptions.MidlineLeft, 12f + w * 0.12f, w * 0.40f, h);
        Cell(row, c, size, col, TextAlignmentOptions.MidlineRight, w * 0.52f, w * 0.2f, h);
        Cell(row, d, size * 0.8f, (Color)HudArt.Dim, TextAlignmentOptions.MidlineRight, w * 0.72f, w * 0.28f - 12f, h);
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

    // ------------------------------------------------------------------ pencere (Ayarlar'dan açılır)

    private static GameObject overlay;

    public static bool IsOverlayOpen => overlay != null;

    public static void ShowOverlay()
    {
        if (overlay != null) return;
        HudUI.EnsureEventSystem();

        Canvas canvas = HudUI.MakeCanvas("LeaderboardCanvas", 950);
        overlay = canvas.gameObject;

        GameObject dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dim.transform.SetParent(overlay.transform, false);
        HudUI.Stretch((RectTransform)dim.transform);
        dim.GetComponent<Image>().color = new Color(0f, 0.01f, 0.02f, 0.75f);

        const float W = 760f, H = 640f;
        Image frame = HudUI.Panel(overlay.transform, "Frame", HudArt.CyanMid, new Color32(8, 20, 28, 246));
        frame.raycastTarget = true;
        HudUI.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
        HudUI.Accent(frame.transform, (Color)HudArt.Cyan, 120f);

        RectTransform ic = HudUI.Rect(frame.transform, "Trophy");
        TopPlace(ic, 40f, -30f, 42f, 42f);
        Image icImg = ic.gameObject.AddComponent<Image>();
        icImg.sprite = HudArt.TrophyIcon;
        icImg.preserveAspect = true;
        icImg.raycastTarget = false;

        TMP_Text title = HudUI.Text(frame.transform, "Title", "SKOR TABLOSU", 40, (Color)HudArt.Cyan, TextAlignmentOptions.MidlineLeft);
        title.fontStyle = FontStyles.Bold;
        TopPlace(title.rectTransform, 96f, -26f, 420f, 50f);
        TMP_Text sub = HudUI.Text(frame.transform, "Sub", "En hızlı görev tamamlama süreleri", 18, (Color)HudArt.Dim, TextAlignmentOptions.MidlineLeft);
        TopPlace(sub.rectTransform, 98f, -72f, 500f, 26f);

        RectTransform area = HudUI.Rect(frame.transform, "List");
        TopPlace(area, 36f, -118f, W - 72f, 400f);
        BuildList(area, MaxEntries, -1, 36f, 24f);

        Button close = HudUI.MakeButton(frame.transform, "CloseButton", "KAPAT", 24,
            HudArt.Cyan, new Color32(14, 70, 88, 255), (Color)HudArt.White, HideOverlay, out _);
        HudUI.Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(260f, 62f));

        Sfx.Play("dialog_open", 0.6f);
    }

    public static void HideOverlay()
    {
        if (overlay == null) return;
        UnityEngine.Object.Destroy(overlay);
        overlay = null;
        Sfx.Play("ui_click", 0.7f);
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
