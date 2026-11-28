using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Geliş ve Çıkış asansörleri, 3 ayrı yakıt soketi mekanizması ve G / K / E yakıtları için
/// prosedürel endüstriyel piksel-art sprite'lar. (32 px/karo, Point filtre.)
/// </summary>
public static class ElevatorArt
{
    public const int Ppu = 32;

    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    private static readonly Color32 Outline = new Color32(7, 12, 18, 255);
    private static readonly Color32 ShaftDark = new Color32(12, 18, 25, 255);
    private static readonly Color32 DeckDark = new Color32(28, 38, 48, 255);
    private static readonly Color32 DeckMid = new Color32(44, 58, 72, 255);
    private static readonly Color32 DeckLight = new Color32(72, 90, 108, 255);
    private static readonly Color32 DeckHighlight = new Color32(106, 130, 152, 255);
    private static readonly Color32 BrokenDeckMid = new Color32(42, 40, 44, 255);
    private static readonly Color32 BrokenRust = new Color32(96, 56, 36, 255);
    private static readonly Color32 HazardYellow = new Color32(184, 138, 46, 255);
    private static readonly Color32 HazardDark = new Color32(24, 28, 34, 255);
    private static readonly Color32 White = new Color32(255, 255, 255, 255);

    // G Yakıtı (Zümrüt / Yeşil Biyo-Plazma)
    private static readonly Color32 GDark = new Color32(18, 96, 48, 255);
    private static readonly Color32 GMid = new Color32(56, 218, 112, 255);
    private static readonly Color32 GBright = new Color32(160, 255, 192, 255);

    // K Yakıtı (Kızıl / Turuncu Termal Çekirdek)
    private static readonly Color32 KDark = new Color32(122, 28, 22, 255);
    private static readonly Color32 KMid = new Color32(242, 74, 54, 255);
    private static readonly Color32 KBright = new Color32(255, 184, 88, 255);

    // E Yakıtı (Elektrik Mavi / Mor Ark Hücresi)
    private static readonly Color32 EDark = new Color32(42, 46, 128, 255);
    private static readonly Color32 EMid = new Color32(82, 188, 255, 255);
    private static readonly Color32 EAccent = new Color32(162, 104, 255, 255);
    private static readonly Color32 EBright = new Color32(210, 248, 255, 255);

    public static readonly Color BeaconBroken = new Color(1f, 0.3f, 0.25f, 1f);
    public static readonly Color BeaconStandby = new Color(1f, 0.72f, 0.2f, 1f);
    public static readonly Color BeaconReady = new Color(0.35f, 1f, 0.72f, 1f);

    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    /// <summary>Asansör şaft çerçevesi. openTop = true ise ön eşik kuzeyde (alt geliş asansörü).</summary>
    public static Sprite GetShaftFrame(int widthCells, int heightCells, bool openTop = false)
    {
        int wc = Mathf.Clamp(widthCells, 2, 5);
        int hc = Mathf.Clamp(heightCells, 2, 4);
        string key = $"shaft_{wc}_{hc}_{(openTop ? "N" : "S")}";
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        int w = wc * Ppu;
        int h = hc * Ppu;
        Color32[] px = new Color32[w * h];

        void Set(int x, int y, Color32 c)
        {
            if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c;
        }

        for (int y = 0; y < h; y++)
        {
            // Mantıksal y: ly = 0 her zaman giriş eşiği, ly = h-1 her zaman arka duvar tarafı.
            int ly = openTop ? (h - 1 - y) : y;
            for (int x = 0; x < w; x++)
            {
                bool outer = x <= 1 || x >= w - 2 || ly <= 1 || ly >= h - 2;
                bool frame = x < 5 || x >= w - 5 || ly >= h - 6;
                if (outer) Set(x, y, Outline);
                else if (frame) Set(x, y, (x == 4 || x == w - 5 || ly == h - 6) ? DeckLight : DeckDark);
                else if (ly < 6)
                {
                    bool stripe = ((x + ly) / 4) % 2 == 0;
                    Set(x, y, ly == 5 ? Outline : (stripe ? HazardYellow : HazardDark));
                }
                else
                {
                    Set(x, y, ShaftDark);
                }
            }
        }

        for (int side = 0; side < 2; side++)
        {
            int bx = side == 0 ? 2 : w - 6;
            for (int by = 6; by < h - 6; by += 12)
            {
                for (int y = by; y < Mathf.Min(by + 5, h - 6); y++)
                    for (int x = bx; x < bx + 4; x++)
                        Set(x, y, (y == by || y == by + 4) ? Outline : DeckHighlight);
            }
        }

        Sprite s = MakeSprite(px, w, h, key);
        cache[key] = s;
        return s;
    }

    /// <summary>Asansör kabin platformu (openTop = true ise ön eşik kuzeyde).</summary>
    public static Sprite GetCabDeck(int widthCells, int heightCells, bool broken, bool openTop = false)
    {
        int wc = Mathf.Clamp(widthCells, 2, 5);
        int hc = Mathf.Clamp(heightCells, 2, 4);
        string key = $"cab_{wc}_{hc}_{(broken ? "b" : "ok")}_{(openTop ? "N" : "S")}";
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        int w = wc * Ppu - 10;
        int h = hc * Ppu - 10;
        Color32[] px = new Color32[w * h];

        void Set(int x, int y, Color32 c)
        {
            if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c;
        }

        Color32 body = broken ? BrokenDeckMid : DeckMid;
        Color32 accent = broken ? BrokenRust : DeckLight;

        for (int y = 0; y < h; y++)
        {
            int ly = openTop ? (h - 1 - y) : y;
            for (int x = 0; x < w; x++)
            {
                if (x == 0 || ly == 0 || x == w - 1 || ly == h - 1)
                {
                    Set(x, y, Outline);
                    continue;
                }

                if (ly >= h - 11)
                {
                    if (ly == h - 11) Set(x, y, Outline);
                    else if (ly == h - 2) Set(x, y, DeckHighlight);
                    else Set(x, y, DeckDark);
                    continue;
                }

                if (ly <= 4)
                {
                    bool stripe = ((x + ly) / 3) % 2 == 0;
                    Set(x, y, ly == 4 ? Outline : (stripe ? HazardYellow : HazardDark));
                    continue;
                }

                bool gridSeam = (x % 14 == 0) || (ly % 14 == 0);
                bool bevel = (x % 14 == 1) || (ly % 14 == 1);
                if (gridSeam) Set(x, y, DeckDark);
                else if (bevel) Set(x, y, accent);
                else Set(x, y, body);
            }
        }

        int cx = w / 2;
        int cy = h / 2;
        Color32 mark = broken ? new Color32(140, 48, 42, 255) : new Color32(52, 130, 148, 255);
        for (int d = -10; d <= 10; d++) { Set(cx + d, cy + 7, mark); Set(cx + d, cy - 7, mark); }
        for (int d = -7; d <= 7; d++) { Set(cx - 10, cy + d, mark); Set(cx + 10, cy + d, mark); }

        if (broken)
        {
            for (int i = 0; i < 16; i++)
            {
                Set(cx - 14 + i, cy - 4 + (i / 2), Outline);
                Set(cx - 14 + i, cy - 3 + (i / 2), BrokenRust);
                Set(cx + 12 - i, cy + 5 - (i / 3), BrokenRust);
            }
        }

        Sprite s = MakeSprite(px, w, h, key);
        cache[key] = s;
        return s;
    }

    public static Sprite GetGateLeaf(int widthCells, bool isRight, bool broken)
    {
        int wc = Mathf.Clamp(widthCells, 2, 5);
        string key = $"gate_{wc}_{(isRight ? "R" : "L")}_{(broken ? "b" : "ok")}";
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        int w = (wc * Ppu - 10) / 2;
        int h = 14;
        Color32[] px = new Color32[w * h];

        void Set(int x, int y, Color32 c)
        {
            if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c;
        }

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1) { Set(x, y, Outline); continue; }
                int distCenter = isRight ? x : (w - 1 - x);
                if (distCenter >= 1 && distCenter <= 4 && y >= 2 && y <= h - 3)
                {
                    bool stripe = ((x + y) / 2) % 2 == 0;
                    Set(x, y, stripe ? (broken ? BrokenRust : HazardYellow) : HazardDark);
                    continue;
                }
                if (y == h - 2) Set(x, y, DeckHighlight);
                else if (y == 1) Set(x, y, DeckDark);
                else Set(x, y, broken ? BrokenDeckMid : DeckMid);
            }
        }

        Sprite s = MakeSprite(px, w, h, key);
        cache[key] = s;
        return s;
    }

    public static Sprite GetGateMask(int widthCells)
    {
        int wc = Mathf.Clamp(widthCells, 2, 5);
        string key = $"gmask_{wc}";
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        int w = wc * Ppu - 10;
        int h = 18;
        Color32[] px = new Color32[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = White;

        Sprite s = MakeSprite(px, w, h, key);
        cache[key] = s;
        return s;
    }

    /// <summary>Asansör konsolundaki küçük tüp gösterge soketi (G/K/E renkli).</summary>
    public static Sprite GetTubeSocket(FuelType type, bool filled)
    {
        string key = $"sock_{type}_{(filled ? "on" : "off")}";
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        const int w = 10, h = 10;
        Color32[] px = new Color32[w * h];
        Color32 litCore = type == FuelType.G ? GBright : (type == FuelType.K ? KBright : EBright);
        Color32 litRim = type == FuelType.G ? GMid : (type == FuelType.K ? KMid : EMid);
        Color32 offCore = new Color32(36, 22, 24, 255);
        Color32 offRim = new Color32(72, 34, 34, 255);

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool border = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                bool rim = x == 1 || y == 1 || x == w - 2 || y == h - 2;
                Color32 c = border ? Outline : (rim ? DeckLight : ((x >= 3 && x <= 6 && y >= 3 && y <= 6) ? (filled ? litCore : offCore) : (filled ? litRim : offRim)));
                if (filled && x == 3 && y == 6) c = White;
                px[y * w + x] = c;
            }

        Sprite s = MakeSprite(px, w, h, key);
        cache[key] = s;
        return s;
    }

    /// <summary>
    /// 3 ayrı özel yakıt tüpünün her biri için tamamen farklı modelde 24x24 piksel-art sprite:
    /// - G Yakıtı: Çift odacıklı kaburgalı zümrüt plazma silindiri
    /// - K Yakıtı: Ağır sekizgen termal reaktör çekirdeği (soğutma kanatlı)
    /// - E Yakıtı: Çift bobinli elektrik/mor ark bataryası (Tesla halkalı)
    /// </summary>
    public static Sprite GetFuelModel(FuelType type)
    {
        string key = "fuel_model_" + type;
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        string[] rows;
        switch (type)
        {
            case FuelType.G:
                // G Yakıtı: Uzun, kaburgalı, iki hazneli zümrüt biyo-plazma tüpü
                rows = new[]
                {
                    "........KKKKKKKK........",
                    ".......KHHHHHHHHK.......",
                    "......KHDDDDDDDDHK......",
                    ".......KKKKKKKKKK.......",
                    ".....KKHGGGGGGGGHKK.....",
                    "....KHDGWWGGGGGGGDHK....",
                    "....KHDGWGGGGGGGGDHK....",
                    "....KHDGGGGGGWWGGDHK....",
                    "....KHDGDDDDDDDDGDHK....",
                    ".....KKHHHHHHHHHHKK.....",
                    "......KDDDDDDDDDDK......",
                    ".....KKHHHHHHHHHHKK.....",
                    "....KHDGGGGGGGGGGDHK....",
                    "....KHDGWGGGGGGGGDHK....",
                    "....KHDGWWGGWWGGGDHK....",
                    "....KHDGGGGGGGGGGDHK....",
                    ".....KKHGGGGGGGGHKK.....",
                    ".......KKKKKKKKKK.......",
                    "......KHDDDDDDDDHK......",
                    ".......KHHHHHHHHK.......",
                    "........KKKKKKKK........",
                };
                break;

            case FuelType.K:
                // K Yakıtı: Geniş, sekizgen/kanatlı ağır kızıl termal çekirdek hücresi
                rows = new[]
                {
                    "......KKKKKKKKKKKK......",
                    ".....KHHHHHHHHHHHHK.....",
                    "....KDDDDDDDDDDDDDDK....",
                    "..KKHDDDDKKKKKKDDDDHKK..",
                    ".KHHKDDKKBBBBBBKKDDKHHK.",
                    ".KDDKDKBBRRRRRRBBKDKDDK.",
                    "..KKKDKBRRWWWWRRBKDKKK..",
                    ".KHHKDKBRWWBBWWRBKDKHHK.",
                    ".KDDKDKBRWBWWBWRBKDKDDK.",
                    "..KKKDKBRWWBBWWRBKDKHHK.",
                    ".KHHKDKBRRWWWWRRBKDKDDK.",
                    ".KDDKDKBBRRRRRRBBKDKKK..",
                    "..KKKDDKKBBBBBBKKDDKHHK.",
                    ".KHHKDDDDKKKKKKDDDDKDDK.",
                    ".KDDHDDDDDDDDDDDDDDHKK..",
                    "..KKKHHHHHHHHHHHHHHK....",
                    "....KDDDDDDDDDDDDDDK....",
                    ".....KHHHHHHHHHHHHK.....",
                    "......KKKKKKKKKKKK......",
                };
                break;

            default:
                // E Yakıtı: Çift bakır/mor bobinli, ortasında parlak ark sütunu olan elektrik kapsülü
                rows = new[]
                {
                    ".........KKKKKK.........",
                    "........KHHHHHHK........",
                    ".....KKKPPPPPPPPKKK.....",
                    "....KHHPPPPPPPPPPKHK....",
                    ".....KKDDDDDDDDDDKK.....",
                    "......KPPCCCCCCPPK......",
                    ".....KKDCWWWWWWCDKK.....",
                    "....KHHDCWWCCWWCDHHK....",
                    ".....KKDCCCWWCCCDKK.....",
                    "......KDCWWCCWWCDK......",
                    ".....KKDCCCWWCCCDKK.....",
                    "....KHHDCWWCCWWCDHHK....",
                    ".....KKDCWWWWWWCDKK.....",
                    "......KPPCCCCCCPPK......",
                    ".....KKDDDDDDDDDDKK.....",
                    "....KHHPPPPPPPPPPKHK....",
                    ".....KKKPPPPPPPPKKK.....",
                    "........KHHHHHHK........",
                    ".........KKKKKK.........",
                };
                break;
        }

        int h = rows.Length;
        int w = rows[0].Length;
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            string row = rows[h - 1 - y];
            for (int x = 0; x < w; x++)
            {
                Color32 c;
                switch (row[x])
                {
                    case 'K': c = Outline; break;
                    case 'H': c = DeckHighlight; break;
                    case 'D': c = DeckDark; break;
                    case 'G': c = GMid; break;
                    case 'R': c = KMid; break;
                    case 'B': c = KBright; break;
                    case 'C': c = EMid; break;
                    case 'P': c = EAccent; break;
                    case 'W': c = type == FuelType.G ? GBright : (type == FuelType.K ? White : EBright); break;
                    default: c = Clear; break;
                }
                px[y * w + x] = c;
            }
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = "ElevatorArt_" + key;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply(false);
        Sprite s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 22f, 0, SpriteMeshType.FullRect);
        s.name = tex.name;
        cache[key] = s;
        return s;
    }

    /// <summary>
    /// Duvarın içine gömülü 1x1 endüstriyel yakıt/sigorta yuvası (32x32 px).
    /// Dış gövde koyu duvar çelik paneliyle bütünleşir; ortada derin gömülü yakıt haznesi,
    /// yan duvar kablo çıkışları ve üst/alt durum LED şeritleri bulunur.
    /// </summary>
    public static Sprite GetFusePedestal(FuelType type, bool installed)
    {
        string key = $"wall_socket_{type}_{(installed ? "on" : "off")}";
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        const int w = 32, h = 32;
        Color32[] px = new Color32[w * h];
        void Set(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c; }

        Color32 wallSteel = new Color32(22, 30, 38, 255);
        Color32 wallTrim = new Color32(36, 48, 60, 255);
        Color32 accent = type == FuelType.G ? GMid : (type == FuelType.K ? KMid : EMid);
        Color32 accentDark = type == FuelType.G ? GDark : (type == FuelType.K ? KDark : EDark);
        Color32 accentBright = type == FuelType.G ? GBright : (type == FuelType.K ? KBright : EBright);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                // Duvara sıfır oturan dikdörtgen dış çerçeve (1 px koyu oluk)
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1)
                {
                    Set(x, y, Outline);
                    continue;
                }

                // Dış duvar montaj çerçevesi (perçinli koyu çelik)
                if (x <= 2 || x >= w - 3 || y <= 2 || y >= h - 3)
                {
                    Set(x, y, (y == h - 2 || x == 1) ? wallTrim : wallSteel);
                    continue;
                }

                // İç girinti çerçevesi
                if (x == 3 || x == w - 4 || y == 3 || y == h - 4)
                {
                    Set(x, y, Outline);
                    continue;
                }

                // Derin gömülü yakıt haznesi (x: 7..24, y: 7..23)
                if (x >= 7 && x <= 24 && y >= 7 && y <= 23)
                {
                    if (x == 7 || x == 24 || y == 7 || y == 23)
                        Set(x, y, installed ? accent : Outline);
                    else if (installed)
                        Set(x, y, (x >= 10 && x <= 21 && y >= 9 && y <= 21) ? accentDark : ShaftDark);
                    else
                        Set(x, y, ShaftDark);
                    continue;
                }

                // Metal yuva yüzeyi
                if (y == h - 5) Set(x, y, DeckHighlight);
                else if (y == 4) Set(x, y, DeckDark);
                else Set(x, y, DeckMid);
            }
        }

        // 4 köşe montaj vidası
        int[] rx = { 4, w - 5 };
        int[] ry = { 4, h - 5 };
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 2; j++)
                Set(rx[i], ry[j], DeckHighlight);

        // Sol ve sağ duvar kablo bağlantı yuvaları (duvar içinden güç aktarımı)
        for (int y = 14; y <= 17; y++)
        {
            Color32 port = (y == 14 || y == 17) ? Outline : (installed ? accent : DeckLight);
            Set(1, y, port); Set(2, y, port); Set(3, y, port);
            Set(w - 2, y, port); Set(w - 3, y, port); Set(w - 4, y, port);
        }

        // Üst ve alt renkli LED gösterge çubukları
        for (int x = 9; x <= 22; x++)
        {
            Set(x, h - 6, installed ? accentBright : accentDark);
            Set(x, h - 7, installed ? accent : Outline);
            Set(x, 5, installed ? accentBright : accentDark);
        }

        // Sol/sağ mekanik kelepçe tırnakları
        for (int y = 13; y <= 18; y++)
        {
            Set(5, y, DeckHighlight); Set(6, y, DeckLight);
            Set(25, y, DeckLight); Set(26, y, DeckHighlight);
        }

        Sprite s = MakeSprite(px, w, h, key);
        cache[key] = s;
        return s;
    }

    public static Sprite GetBeaconDot()
    {
        const string key = "beacon_dot";
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        const int w = 6, h = 6;
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool corner = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
                bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                px[y * w + x] = corner ? Clear : (edge ? Outline : White);
            }

        Sprite s = MakeSprite(px, w, h, key);
        cache[key] = s;
        return s;
    }

    private static Sprite MakeSprite(Color32[] px, int w, int h, string name)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = "ElevatorArt_" + name;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply(false);
        Sprite s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Ppu, 0, SpriteMeshType.FullRect);
        s.name = tex.name;
        return s;
    }
}
