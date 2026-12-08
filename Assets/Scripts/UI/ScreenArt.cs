using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ekran modalları için ortak renk paleti, piksel-art amblemler, terminal başlık/kart yardımcıları
/// ve tek seferlik sade açılış animasyonu (UiReveal).
/// </summary>
public static class ScreenArt
{
    public const float Px = HudArt.Px;

    // Koyu endüstriyel yeraltı terminali paleti (sade, yüksek kontrastlı, tutarlı nötr tonlar)
    public static readonly Color32 BgDeep = new Color32(10, 19, 26, 248);
    public static readonly Color32 Surface = new Color32(15, 28, 38, 255);
    public static readonly Color32 SurfaceHi = new Color32(20, 36, 48, 255);
    public static readonly Color32 BorderQuiet = new Color32(36, 68, 84, 255);
    public static readonly Color32 TextPrimary = new Color32(228, 242, 245, 255);
    public static readonly Color32 TextSecondary = new Color32(154, 180, 190, 255);
    public static readonly Color32 TextMuted = new Color32(100, 128, 140, 255);
    public static readonly Color32 ChipotleAccent = new Color32(235, 118, 52, 255);

    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    private static Sprite scanlineSprite;
    private static Sprite cachedMainDrone;

    /// <summary>Oyundaki gerçek Ana Drone sprite'ı (Resources/Icons/AnaDrone veya aktif sahne/editör yedeği).</summary>
    public static Sprite MainDroneSprite
    {
        get
        {
            if (cachedMainDrone != null) return cachedMainDrone;
            cachedMainDrone = Resources.Load<Sprite>("Icons/AnaDrone");
#if UNITY_EDITOR
            if (cachedMainDrone == null)
                cachedMainDrone = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Prefabs/SON TİLE SET VE DRONE/ANADRONE/AnaDrone.png");
#endif
            if (cachedMainDrone == null)
            {
                MenuDroneShowcase showcase = Object.FindFirstObjectByType<MenuDroneShowcase>();
                if (showcase != null)
                {
                    SpriteRenderer sr = showcase.GetComponent<SpriteRenderer>();
                    if (sr != null) cachedMainDrone = sr.sprite;
                }
            }
            if (cachedMainDrone == null && TurnManager.Instance != null)
            {
                foreach (Unit u in TurnManager.Instance.playerUnits)
                {
                    if (u != null && u.isMainDrone)
                    {
                        SpriteRenderer sr = u.GetComponentInChildren<SpriteRenderer>();
                        if (sr != null && sr.sprite != null) { cachedMainDrone = sr.sprite; break; }
                    }
                }
            }
            return cachedMainDrone;
        }
    }

    // ------------------------------------------------------------------ yerleşim ve krom yardımcıları

    public static void TopPlace(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    public static Image AddDim(Transform parent, float alpha = 0.84f)
    {
        GameObject dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dim.transform.SetParent(parent, false);
        HudUI.Stretch((RectTransform)dim.transform);
        Image img = dim.GetComponent<Image>();
        img.sprite = HudArt.Solid;
        img.color = new Color(0.01f, 0.02f, 0.03f, alpha);
        img.raycastTarget = true;
        return img;
    }

    public static Image AddScanlines(Transform parent, float alpha = 0.045f)
    {
        if (scanlineSprite == null)
        {
            const int w = 1, h = 4;
            Color32[] px =
            {
                new Color32(255, 255, 255, 180),
                new Color32(255, 255, 255, 0),
                new Color32(255, 255, 255, 0),
                new Color32(255, 255, 255, 0),
            };
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Repeat;
            t.SetPixels32(px);
            t.Apply(false, true);
            scanlineSprite = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            scanlineSprite.name = "ScreenScanlines";
        }

        RectTransform rt = HudUI.Rect(parent, "Scanlines");
        HudUI.Stretch(rt, 6f, 6f, 6f, 6f);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = scanlineSprite;
        img.type = Image.Type.Tiled;
        img.pixelsPerUnitMultiplier = 1f;
        img.color = new Color(0.55f, 0.90f, 1f, alpha);
        img.raycastTarget = false;
        return img;
    }

    public static void AddTopBar(Transform frame, float frameW, string leftTag, string rightTag, Color leftColor)
    {
        TMP_Text left = HudUI.Text(frame, "TopLeftTag", leftTag, 15, leftColor, TextAlignmentOptions.MidlineLeft, 11f);
        left.fontStyle = FontStyles.Bold;
        left.textWrappingMode = TextWrappingModes.NoWrap;
        TopPlace(left.rectTransform, 28f, -10f, frameW * 0.62f, 28f);

        TMP_Text right = HudUI.Text(frame, "TopRightTag", rightTag, 15, (Color)TextMuted, TextAlignmentOptions.MidlineRight, 11f);
        right.textWrappingMode = TextWrappingModes.NoWrap;
        TopPlace(right.rectTransform, frameW * 0.50f, -10f, frameW * 0.50f - 28f, 28f);

        AddDivider(frame, 20f, -42f, frameW - 40f, (Color)BorderQuiet, 2f);
    }

    public static Image AddDivider(Transform parent, float x, float y, float w, Color color, float h = 2f)
    {
        RectTransform rt = HudUI.Rect(parent, "Divider");
        TopPlace(rt, x, y, w, h);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = HudArt.Solid;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static Image AddInsetCard(Transform parent, string name, Color32 border, Color32 fill, float x, float y, float w, float h)
    {
        Image card = HudUI.Panel(parent, name, border, fill);
        TopPlace(card.rectTransform, x, y, w, h);
        return card;
    }

    public static Image AddArt(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
    {
        RectTransform rt = HudUI.Rect(parent, name);
        TopPlace(rt, x, y, w, h);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    public static Image AddSolid(Transform parent, string name, Color color, float x, float y, float w, float h)
    {
        RectTransform rt = HudUI.Rect(parent, name);
        TopPlace(rt, x, y, w, h);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = HudArt.Solid;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // ------------------------------------------------------------------ özel piksel-art amblemler

    // 32x22: Kara Kutu sinyal kaybı ekranı (kızıl düz çizgi telemetri dalgası)
    private static readonly string[] SignalLostRows =
    {
        "....KKKKKKKKKKKKKKKKKKKKKKKK....",
        "...KSSSSSSSSSSSSSSSSSSSSSSSSK...",
        "..KSSBBBBBBBBBBBBBBBBBBBBBBSSK..",
        "..KSBDDDDDDDDDDDDDDDDDDDDDDBSK..",
        "..KSBD....................DBSK..",
        "..KSBD..RRR...............DBSK..",
        "..KSBD....................DBSK..",
        "..KSBD.......R............DBSK..",
        "..KSBD......R.R...........DBSK..",
        "..KSBD..RRRR...R..........DBSK..",
        "..KSBD..........R.........DBSK..",
        "..KSBD...........R..RRRRRRDBSK..",
        "..KSBD............RR......DBSK..",
        "..KSBD....................DBSK..",
        "..KSBDDDDDDDDDDDDDDDDDDDDDDBSK..",
        "..KSSBBBBBBBBBBBBBBBBBBBBBBSSK..",
        "...KSSSSSSSSSSSSSSRRSSSSSSSK....",
        "....KKKKKKKKKKKKKKKKKKKKKKK.....",
        "...........KSSSSSSK.............",
        ".........KKSSSSSSSSKK...........",
        "........KKKKKKKKKKKKKK..........",
        "................................",
    };

    // 28x26: Yüzeye çıkan çıkış asansörü ve 3 yakıt çekirdeği + veri arşivi
    private static readonly string[] ArchiveAscentRows =
    {
        ".............KK.............",
        "............KLLK............",
        "...........KLWWLK...........",
        "..........KLLWWLLK..........",
        "............KLLK............",
        "......KKKKKKKKKKKKKKKK......",
        ".....KSSSSSSSSSSSSSSSSK.....",
        "....KSSBBBBBBBBBBBBBBSSK....",
        "....KSBDDDDDDDDDDDDDDBSK....",
        "....KSBD....KKKK....DBSK....",
        "....KSBD...KCCCCK...DBSK....",
        "....KSBD..KCWWWWCK..DBSK....",
        "....KSBD..KCWWWWCK..DBSK....",
        "....KSBD...KCCCCK...DBSK....",
        "....KSBD....KKKK....DBSK....",
        "....KSBDDDDDDDDDDDDDDBSK....",
        "....KSSBBBBBBBBBBBBBBSSK....",
        "....KSSKKKKKKKKKKKKKKSSK....",
        "....KSSKLLK.KRRK.KCCKSSK....",
        "....KSSKLLK.KRRK.KCCKSSK....",
        "....KSSKKKKKKKKKKKKKKSSK....",
        ".....KSSSSSSSSSSSSSSSSK.....",
        "......KKKKKKKKKKKKKKKK......",
        ".......KCCK......KCCK.......",
        "........KK........KK........",
        "............................",
    };

    // 26x26: Protocol: Human bellek arşivi mührü
    private static readonly string[] ProtocolCrestRows =
    {
        ".........KKKKKKKK.........",
        ".......KKAAAAAAAAKK.......",
        ".....KKSSKKKKKKKKSSKK.....",
        "....KSSBBBBBBBBBBBBSSK....",
        "...KSSBD..........DBSSK...",
        "..KSSBD....KKKK....DBSSK..",
        "..KSBD....KCCCCK....DBSK..",
        ".KSSBD...KCWWWWCK...DBSSK.",
        ".KSBD...KCWCCCCWCK...DBSK.",
        "KSSBD..KCWCCCCCCWCK..DBSSK",
        "KSBD...KCCWWWWWWCCK...DBSK",
        "KSBD...KCCWWWWWWCCK...DBSK",
        "KSBD...KCCWWWWWWCCK...DBSK",
        "KSBD...KCCWWWWWWCCK...DBSK",
        "KSSBD..KCWCCCCCCWCK..DBSSK",
        ".KSBD...KCWCCCCWCK...DBSK.",
        ".KSSBD...KCWWWWCK...DBSSK.",
        "..KSBD....KCCCCK....DBSK..",
        "..KSSBD....KKKK....DBSSK..",
        "...KSSBD..........DBSSK...",
        "....KSSBBBBBBBBBBBBSSK....",
        ".....KKSSKKKKKKKKSSKK.....",
        ".......KKAAAAAAAAKK.......",
        ".........KKKKKKKK.........",
        "..........................",
        "..........................",
    };

    // 16x16: Chipotle ekip logosu (kızıl-turuncu biber / köz amblemi)
    private static readonly string[] ChipotleMarkRows =
    {
        "..........KK....",
        ".........KLLK...",
        "........KLLK....",
        ".......KKKK.....",
        "......KTTTTK....",
        ".....KTOOOOTK...",
        "....KTOYYYOOTK..",
        "....KTOYOOOTK...",
        "...KTTTOOOOTK...",
        "...KTTTOOOTK....",
        "....KTTTTTK.....",
        "....KTTTTK......",
        ".....KTTK.......",
        "......KK........",
        "................",
        "................",
    };

    // 9x9: Dosya / Protokol ikonu (Ana Menü PROTOCOL butonu için)
    private static readonly string[] DossierRows =
    {
        "KKKKKKK..",
        "KSSSSSKK.",
        "KSCCCSKSK",
        "KSSSSSSSK",
        "KSAASSSSK",
        "KSSSSSSSK",
        "KSCCCSSSK",
        "KSSSSSSSK",
        "KKKKKKKKK",
    };

    public static Sprite DronePortrait => MainDroneSprite;
    public static Sprite SignalLostEmblem => PixelSprite("sa_siglost", SignalLostRows);
    public static Sprite ArchiveAscentEmblem => PixelSprite("sa_ascent", ArchiveAscentRows);
    public static Sprite ProtocolCrest => PixelSprite("sa_crest", ProtocolCrestRows);
    public static Sprite ChipotleMark => PixelSprite("sa_chipotle", ChipotleMarkRows);
    public static Sprite DossierIcon => PixelSprite("sa_dossier", DossierRows);

    private static Sprite PixelSprite(string key, string[] rows)
    {
        if (cache.TryGetValue(key, out Sprite s) && s != null) return s;

        int h = rows.Length;
        int w = rows[0].Length;
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            string row = rows[y];
            int rw = Mathf.Min(w, row.Length);
            for (int x = 0; x < rw; x++)
                px[(h - 1 - y) * w + x] = Pal(row[x]);
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply(false, true);

        s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f / Px);
        s.name = key;
        cache[key] = s;
        return s;
    }

    private static Color32 Pal(char c)
    {
        switch (c)
        {
            case 'K': return HudArt.Outline;
            case 'S': return new Color32(106, 132, 146, 255); // Çelik açık
            case 's': return new Color32(62, 84, 98, 255);    // Çelik gölge
            case 'B': return new Color32(30, 50, 62, 255);    // Koyu çerçeve
            case 'D': return new Color32(11, 22, 30, 255);    // Ekran içi derin zemin
            case 'W': return HudArt.White;
            case 'C': return HudArt.Cyan;
            case 'L': return HudArt.Green;
            case 'R': return HudArt.Red;
            case 'A': return HudArt.Amber;
            case 'T': return new Color32(212, 72, 42, 255);   // Terracotta kızıl
            case 'O': return ChipotleAccent;                  // Sıcak turuncu
            case 'Y': return new Color32(255, 210, 96, 255);  // Altın vurgu
            default: return new Color32(0, 0, 0, 0);
        }
    }
}

/// <summary>
/// Pencereler açılırken tek seferlik 160ms yumuşak yukarı oturma + saydamlık geçişi (Time.unscaledDeltaTime).
/// </summary>
public class UiReveal : MonoBehaviour
{
    private CanvasGroup group;
    private RectTransform rt;
    private Vector2 targetPos;
    private float elapsed;
    private const float Duration = 0.16f;
    private const float OffsetY = 12f;

    public static void Attach(RectTransform target)
    {
        if (target == null) return;
        UiReveal rev = target.gameObject.AddComponent<UiReveal>();
        rev.rt = target;
        rev.targetPos = target.anchoredPosition;
        rev.group = target.GetComponent<CanvasGroup>();
        if (rev.group == null) rev.group = target.gameObject.AddComponent<CanvasGroup>();
        rev.group.alpha = 0f;
        target.anchoredPosition = rev.targetPos - new Vector2(0f, OffsetY);
    }

    private void Update()
    {
        if (rt == null || group == null) { Destroy(this); return; }
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / Duration);
        float ease = 1f - Mathf.Pow(1f - t, 3f);
        group.alpha = ease;
        rt.anchoredPosition = targetPos - new Vector2(0f, OffsetY * (1f - ease));
        if (t >= 1f)
        {
            group.alpha = 1f;
            rt.anchoredPosition = targetPos;
            Destroy(this);
        }
    }
}
