using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tamir bloğu / Tamir tile'ı için prosedürel 32x32 endüstriyel sci-fi piksel-art çizimleri.
/// - Aktif (hazır): Koyu çelik zırh gövde, 4 köşe yeşil/camgöbeği LED, yan enerji kanalları ve
///   ortada cam hazne içinde parlayan nanit tamir haçı (+).
/// - Sönmüş (kullanılmış): Tüm ışıklar ve enerji kanalları sönmüş, koyu ölü cam çekirdek.
/// </summary>
public static class RepairTileArt
{
    public const int Ppu = 32;

    private static readonly Color32 Outline = new Color32(7, 12, 18, 255);
    private static readonly Color32 WallSteel = new Color32(22, 30, 38, 255);
    private static readonly Color32 WallTrim = new Color32(36, 48, 60, 255);
    private static readonly Color32 SteelDark = new Color32(28, 38, 48, 255);
    private static readonly Color32 SteelMid = new Color32(46, 60, 74, 255);
    private static readonly Color32 SteelLight = new Color32(76, 94, 112, 255);
    private static readonly Color32 SteelHighlight = new Color32(110, 134, 156, 255);
    private static readonly Color32 GlassDark = new Color32(11, 18, 24, 255);
    private static readonly Color32 GlassLitBg = new Color32(14, 42, 34, 255);

    // Aktif nanit tamir yeşili / camgöbeği paleti
    private static readonly Color32 HealDark = new Color32(20, 108, 64, 255);
    private static readonly Color32 HealMid = new Color32(52, 224, 132, 255);
    private static readonly Color32 HealBright = new Color32(158, 255, 204, 255);
    private static readonly Color32 HealCoreWhite = new Color32(232, 255, 242, 255);

    // Sönmüş / kullanılmış ölü tonlar
    private static readonly Color32 DeadLed = new Color32(24, 30, 36, 255);
    private static readonly Color32 DeadCrossDark = new Color32(22, 28, 34, 255);
    private static readonly Color32 DeadCrossMid = new Color32(34, 42, 50, 255);

    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static readonly Color ActiveGlowColor = new Color(0.30f, 0.96f, 0.58f, 1f);

    /// <summary>1x1 karo (32x32 px) Tamir bloğu sprite'ı. active=true parlak hazır, false sönmüş.</summary>
    public static Sprite GetRepairTile(bool active)
    {
        string key = active ? "repair_tile_on" : "repair_tile_off";
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        const int w = 32, h = 32;
        Color32[] px = new Color32[w * h];
        void Set(int x, int y, Color32 c)
        {
            if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c;
        }

        // 1) Dış gövde + çelik plaka + iç sekizgen cam hazne
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                // En dış 1 px oluk
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1)
                {
                    Set(x, y, Outline);
                    continue;
                }

                // Dış montaj çerçevesi (duvar/zeminle bütünleşen koyu çelik)
                if (x <= 2 || x >= w - 3 || y <= 2 || y >= h - 3)
                {
                    Set(x, y, (y == h - 2 || x == 1) ? WallTrim : WallSteel);
                    continue;
                }

                // Çerçeve iç konturu
                if (x == 3 || x == w - 4 || y == 3 || y == h - 4)
                {
                    Set(x, y, Outline);
                    continue;
                }

                // Merkez sekizgen cam hazne (x: 7..24, y: 7..24, köşeleri 2 px kırpık)
                int dx = Mathf.Abs(x * 2 - (w - 1)); // 1..31
                int dy = Mathf.Abs(y * 2 - (h - 1));
                bool inOctagon = dx <= 17 && dy <= 17 && (dx + dy) <= 28;
                bool onOctBorder = inOctagon && (dx >= 15 || dy >= 15 || (dx + dy) >= 26);

                if (inOctagon)
                {
                    if (onOctBorder)
                        Set(x, y, active ? HealDark : Outline);
                    else
                        Set(x, y, active ? GlassLitBg : GlassDark);
                    continue;
                }

                // Ana çelik gövde plakası
                if (y == h - 5) Set(x, y, SteelHighlight);
                else if (y == 4) Set(x, y, SteelDark);
                else if (x == 4) Set(x, y, SteelLight);
                else if (x == w - 5) Set(x, y, SteelDark);
                else Set(x, y, SteelMid);
            }
        }

        // 2) 4 yönde ince enerji kablo kanalları (ortadan kenara)
        for (int i = 14; i <= 17; i++)
        {
            bool edge = (i == 14 || i == 17);
            Color32 ch = edge ? Outline : (active ? HealMid : DeadLed);
            // Alt & üst
            for (int y = 1; y <= 6; y++) Set(i, y, ch);
            for (int y = h - 7; y <= h - 2; y++) Set(i, y, ch);
            // Sol & sağ
            for (int x = 1; x <= 6; x++) Set(x, i, ch);
            for (int x = w - 7; x <= w - 2; x++) Set(x, i, ch);
        }

        // 3) 4 köşede durum LED'leri (2x2) + köşe perçinleri
        int[] ledX = { 5, w - 7 };
        int[] ledY = { 5, h - 7 };
        for (int ix = 0; ix < 2; ix++)
        {
            for (int iy = 0; iy < 2; iy++)
            {
                int lx = ledX[ix];
                int ly = ledY[iy];
                // LED etrafında koyu yuva
                Set(lx - 1, ly - 1, Outline);
                Set(lx + 2, ly - 1, Outline);
                Set(lx - 1, ly + 2, Outline);
                Set(lx + 2, ly + 2, Outline);

                Color32 ledMain = active ? HealMid : DeadLed;
                Color32 ledHi = active ? HealBright : SteelDark;
                Set(lx, ly, ledMain);
                Set(lx + 1, ly, ledMain);
                Set(lx, ly + 1, ledHi);
                Set(lx + 1, ly + 1, ledMain);
            }
        }

        // 4) Hazne içinde tamir haçı (+) — 12x12 piksel, keskin konturlu ve parlak çekirdekli
        //    Yatay kol: x = 10..21, y = 14..17
        //    Dikey kol: x = 14..17, y = 10..21
        for (int y = 9; y <= 22; y++)
        {
            for (int x = 9; x <= 22; x++)
            {
                bool inHorz = (x >= 10 && x <= 21 && y >= 14 && y <= 17);
                bool inVert = (x >= 14 && x <= 17 && y >= 10 && y <= 21);
                bool inCross = inHorz || inVert;

                if (inCross)
                {
                    if (!active)
                    {
                        bool inner = (x >= 11 && x <= 20 && y >= 15 && y <= 16) ||
                                     (x >= 15 && x <= 16 && y >= 11 && y <= 20);
                        Set(x, y, inner ? DeadCrossMid : DeadCrossDark);
                    }
                    else
                    {
                        bool coreCenter = (x >= 15 && x <= 16 && y >= 15 && y <= 16);
                        bool innerStrip = (x >= 11 && x <= 20 && y == 16) ||
                                          (y >= 11 && y <= 20 && x == 15);
                        bool edgeShade = (y == 14 && (x < 14 || x > 17)) ||
                                         (x == 17 && (y < 14 || y > 17)) ||
                                         (y == 10) || (x == 21);

                        if (coreCenter) Set(x, y, HealCoreWhite);
                        else if (innerStrip) Set(x, y, HealBright);
                        else if (edgeShade) Set(x, y, HealDark);
                        else Set(x, y, HealMid);
                    }
                }
                else
                {
                    // Haçın hemen 1 px dışında ince koyu çerçeve (kontrast için)
                    bool adjH = (x >= 9 && x <= 22 && y >= 13 && y <= 18);
                    bool adjV = (x >= 13 && x <= 18 && y >= 9 && y <= 22);
                    if (adjH || adjV)
                        Set(x, y, Outline);
                }
            }
        }

        // Aktifken cam üstünde ufak diyagonal parlama noktası
        if (active)
        {
            Set(10, 21, HealBright);
            Set(11, 21, HealDark);
            Set(10, 20, HealDark);
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = "RepairTileArt_" + key;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply(false);

        Sprite s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Ppu, 0, SpriteMeshType.FullRect);
        s.name = tex.name;
        cache[key] = s;
        return s;
    }
}
