using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kapının görsel renk teması (standart sarı-siyah veya yakıt renkli kapılar).
/// </summary>
public enum DoorColorTheme
{
    Standard = 0,
    Green = 1,
    Red = 2,
    Blue = 3
}

/// <summary>
/// Otomatik sürgülü sci-fi kapılar için çalışma anında üretilen piksel-art sprite'lar.
/// 1 dünya birimi (1 karo) = 32 sanat pikseli, Point filtre (her ölçekte keskin).
/// </summary>
public static class DoorArt
{
    public const int Ppu = 32;

    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    private static readonly Color32 Outline = new Color32(8, 13, 19, 255);
    private static readonly Color32 Recess = new Color32(15, 22, 30, 235);
    private static readonly Color32 TrackGroove = new Color32(24, 34, 44, 240);
    private static readonly Color32 SteelDark = new Color32(34, 46, 58, 255);
    private static readonly Color32 SteelMid = new Color32(54, 70, 86, 255);
    private static readonly Color32 SteelLight = new Color32(88, 108, 126, 255);
    private static readonly Color32 SteelHighlight = new Color32(120, 146, 168, 255);
    private static readonly Color32 JambDark = new Color32(28, 38, 48, 255);
    private static readonly Color32 JambLight = new Color32(74, 92, 108, 255);
    private static readonly Color32 HazardYellow = new Color32(218, 164, 42, 255);
    private static readonly Color32 HazardDark = new Color32(26, 30, 36, 255);
    private static readonly Color32 White = new Color32(255, 255, 255, 255);

    // Renkli kapı şerit/vurguları (enerjili vs enerjisiz)
    private static readonly Color32 GreenBright = new Color32(68, 232, 124, 255);
    private static readonly Color32 GreenDim = new Color32(28, 86, 48, 255);
    private static readonly Color32 RedBright = new Color32(244, 74, 62, 255);
    private static readonly Color32 RedDim = new Color32(96, 32, 28, 255);
    private static readonly Color32 BlueBright = new Color32(78, 196, 255, 255);
    private static readonly Color32 BlueDim = new Color32(30, 74, 108, 255);

    public static readonly Color LedClosedColor = new Color(1f, 0.72f, 0.2f, 1f);
    public static readonly Color LedOpenColor = new Color(0.35f, 0.95f, 1f, 1f);
    public static readonly Color LedLockedColor = new Color(1f, 0.22f, 0.18f, 1f);
    public static readonly Color LedUnpoweredColor = new Color(0.18f, 0.22f, 0.26f, 1f);

    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Color GetThemeAccentColor(DoorColorTheme theme)
    {
        switch (theme)
        {
            case DoorColorTheme.Green: return FuelInventory.GetColor(FuelType.G);
            case DoorColorTheme.Red: return FuelInventory.GetColor(FuelType.K);
            case DoorColorTheme.Blue: return FuelInventory.GetColor(FuelType.E);
            default: return new Color(1f, 0.75f, 0.2f, 1f);
        }
    }

    public static Color GetLedColor(DoorColorTheme theme, bool locked, bool fuseLocked, float openT)
    {
        if (theme == DoorColorTheme.Standard)
        {
            if (fuseLocked) return LedUnpoweredColor;
            return locked ? LedLockedColor : Color.Lerp(LedClosedColor, LedOpenColor, openT);
        }

        Color accent = GetThemeAccentColor(theme);
        if (fuseLocked || locked)
            return Color.Lerp(LedUnpoweredColor, accent, 0.18f);

        return Color.Lerp(accent, Color.Lerp(accent, Color.white, 0.45f), openT);
    }

    private static Color32 GetStripeColor(DoorColorTheme theme, bool powered)
    {
        switch (theme)
        {
            case DoorColorTheme.Green: return powered ? GreenBright : GreenDim;
            case DoorColorTheme.Red: return powered ? RedBright : RedDim;
            case DoorColorTheme.Blue: return powered ? BlueBright : BlueDim;
            default: return HazardYellow;
        }
    }

    /// <summary>Zemin rayı ve iki yandaki zırhlı kapı sövesi (widthInCells x 1 karo).</summary>
    public static Sprite GetTrack(int widthInCells, DoorColorTheme theme = DoorColorTheme.Standard)
    {
        int cells = Mathf.Clamp(widthInCells, 1, 6);
        string key = "track_" + cells + "_" + (int)theme;
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        int w = cells * Ppu;
        int h = Ppu;
        Color32[] px = new Color32[w * h];

        void Set(int x, int y, Color32 c)
        {
            if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c;
        }

        // Ortadaki yatay ray kanalı (y: 4..27)
        for (int y = 4; y <= 27; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (y == 4 || y == 27) Set(x, y, Outline);
                else if (y == 5 || y == 26) Set(x, y, SteelDark);
                else if (y == 6 || y == 25) Set(x, y, SteelMid);
                else if (y == 14 || y == 15 || y == 16 || y == 17) Set(x, y, Outline);
                else Set(x, y, TrackGroove);
            }
        }

        // Ray boyunca ince metal destek çizgileri
        for (int x = 10; x < w - 10; x += 12)
        {
            for (int y = 7; y <= 24; y++)
            {
                if (y >= 13 && y <= 18) continue;
                Set(x, y, SteelDark);
            }
        }

        // İki yandaki zırhlı kapı sövesi / cepleri (sol 0..5, sağ w-6..w-1)
        Color32 jambAccent = theme == DoorColorTheme.Standard ? SteelLight : GetStripeColor(theme, true);
        const int jambW = 6;
        for (int side = 0; side < 2; side++)
        {
            int x0 = side == 0 ? 0 : w - jambW;
            int x1 = x0 + jambW - 1;
            for (int y = 1; y <= h - 2; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    bool edge = x == x0 || x == x1 || y == 1 || y == h - 2;
                    if (edge) Set(x, y, Outline);
                    else if (y == h - 3 || (side == 0 && x == x1 - 1) || (side == 1 && x == x0 + 1)) Set(x, y, JambLight);
                    else if (y == 2) Set(x, y, Recess);
                    else Set(x, y, JambDark);
                }
            }
            // Köşe perçinleri + renkli kapılarda söve üstünde dikey renk göstergesi
            int rx = side == 0 ? 2 : w - 3;
            Set(rx, 4, SteelHighlight);
            Set(rx, h - 5, SteelHighlight);
            if (theme == DoorColorTheme.Standard)
            {
                Set(rx, h / 2, SteelLight);
            }
            else
            {
                for (int y = h / 2 - 4; y <= h / 2 + 4; y++)
                {
                    Set(rx, y, jambAccent);
                    Set(side == 0 ? rx + 1 : rx - 1, y, jambAccent);
                }
            }
        }

        Sprite s = MakeSprite(px, w, h, key);
        cache[key] = s;
        return s;
    }

    /// <summary>Sürgülü kapı kanadı (toplam genişliğin yarısı, isRight = sağ kanat).</summary>
    public static Sprite GetLeaf(int widthInCells, bool isRight, DoorColorTheme theme = DoorColorTheme.Standard, bool powered = true)
    {
        int cells = Mathf.Clamp(widthInCells, 1, 6);
        string key = "leaf_" + cells + (isRight ? "_R_" : "_L_") + (int)theme + (powered ? "_on" : "_off");
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        int w = cells * (Ppu / 2);
        int h = 22;
        Color32[] px = new Color32[w * h];

        void Set(int x, int y, Color32 c)
        {
            if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c;
        }

        Color32 stripeCol = GetStripeColor(theme, powered);
        Color32 panelBandCol = theme == DoorColorTheme.Standard ? SteelDark : GetStripeColor(theme, powered);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1)
                {
                    Set(x, y, Outline);
                    continue;
                }

                // Merkez tarafındaki uyarı / renk şeridi (5 px)
                int distFromCenter = isRight ? x : (w - 1 - x);
                if (distFromCenter >= 2 && distFromCenter <= 6 && y >= 2 && y <= h - 3)
                {
                    bool stripe = ((x + y) / 3) % 2 == 0;
                    Set(x, y, stripe ? stripeCol : HazardDark);
                    continue;
                }

                if (distFromCenter == 1 || distFromCenter == 7)
                {
                    Set(x, y, Outline);
                    continue;
                }

                // Gövde çelik plakası + üst/alt pah
                if (y == h - 2) Set(x, y, SteelHighlight);
                else if (y == h - 3) Set(x, y, SteelLight);
                else if (y == 1) Set(x, y, Recess);
                else if (y == 2) Set(x, y, SteelDark);
                else if (y == h / 2 || y == h / 2 - 1) Set(x, y, panelBandCol); // orta yatay kaburga (renkli kapıda renk şeridi)
                else Set(x, y, SteelMid);
            }
        }

        // Dikey zırh destek kaburgaları ve perçinler
        for (int step = 14; step < w - 5; step += 14)
        {
            int rx = isRight ? step : (w - 1 - step);
            for (int y = 3; y <= h - 4; y++) Set(rx, y, SteelDark);
            int hl = isRight ? rx + 1 : rx - 1;
            if (hl > 1 && hl < w - 2)
            {
                for (int y = 3; y <= h - 4; y++) Set(hl, y, SteelLight);
            }
            Set(rx, 4, SteelHighlight);
            Set(rx, h - 5, SteelHighlight);
        }

        // Dış kenara yakın perçinler
        int outerRivetX = isRight ? w - 4 : 3;
        if (outerRivetX > 1 && outerRivetX < w - 2)
        {
            Set(outerRivetX, 4, SteelHighlight);
            Set(outerRivetX, h - 5, SteelHighlight);
        }

        // Merkez birleşim noktasında kilit yuvası (LED şeridi buraya oturur)
        int lockX = isRight ? 1 : w - 2;
        for (int y = 6; y <= h - 7; y++) Set(lockX, y, Recess);

        Sprite s = MakeSprite(px, w, h, key);
        cache[key] = s;
        return s;
    }

    /// <summary>Kanatların ortasındaki durum LED şeridi (SpriteRenderer.color ile renklendirilir).</summary>
    public static Sprite GetLedStrip()
    {
        const string key = "led_strip";
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        const int w = 2, h = 10;
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = (y == 0 || y == h - 1) ? new Color32(255, 255, 255, 180) : White;

        Sprite s = MakeSprite(px, w, h, key);
        cache[key] = s;
        return s;
    }

    /// <summary>Kanatların söve ceplerinin dışına taşmasını engelleyen SpriteMask dokusu.</summary>
    public static Sprite GetMask(int widthInCells)
    {
        int cells = Mathf.Clamp(widthInCells, 1, 6);
        string key = "mask_" + cells;
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        // Söve kalınlığı (5 px) kadar içeriden keser: kanatlar sövelerin içine kayarak gizlenir.
        int w = Mathf.Max(8, cells * Ppu - 10);
        int h = Ppu;
        Color32[] px = new Color32[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = White;

        Sprite s = MakeSprite(px, w, h, key);
        cache[key] = s;
        return s;
    }

    private static Sprite MakeSprite(Color32[] px, int w, int h, string name)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = "DoorArt_" + name;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply(false);
        Sprite s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Ppu, 0, SpriteMeshType.FullRect);
        s.name = tex.name;
        return s;
    }
}
