using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ana Menü'deki tüm butonlar (OYNA, AYARLAR, ÇIKIŞ) için birebir aynı piksel-art dilinde
/// (metalik çerçeve, 4 renkli köşe perçini, iki yanda dikey parlak şerit ve aynı 5x7 gölgeli piksel yazı tipi)
/// tek parça sprite üretir. Hem Edit Mode'da hem Play Mode'da hem de build'de sorunsuz çalışır.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class MainMenuExtras : MonoBehaviour
{
    private static readonly Dictionary<MenuButtonType, Sprite> cachedButtons = new Dictionary<MenuButtonType, Sprite>();

    private void OnEnable()
    {
        Apply();
    }

    private void Awake()
    {
        Apply();
    }

    private void Apply()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr == null) return;
        playButton pb = GetComponent<playButton>();
        MenuButtonType type = pb != null ? pb.buttonType : MenuButtonType.Ayarlar;
        sr.sprite = GetButtonSprite(type);
        if (sr.sortingOrder < 1) sr.sortingOrder = 1;
    }

    public static Sprite GetAyarlarButtonSprite() => GetButtonSprite(MenuButtonType.Ayarlar);

    /// <summary>
    /// 134x40 piksel (40 PPU = 3.35 x 1.0 dünya birimi): OYNA, AYARLAR ve ÇIKIŞ butonları için
    /// birebir aynı çerçeve ve aynı keskin piksel yazı tipiyle sprite üretir.
    /// </summary>
    public static Sprite GetButtonSprite(MenuButtonType type)
    {
        if (cachedButtons.TryGetValue(type, out Sprite existing) && existing != null)
            return existing;

        string label;
        Color32 glow, bright, dark;
        switch (type)
        {
            case MenuButtonType.Oyna:
                label = "OYNA";
                glow = new Color32(72, 226, 255, 255);
                bright = new Color32(182, 248, 255, 255);
                dark = new Color32(28, 132, 178, 255);
                break;
            case MenuButtonType.Protocol:
                label = "PROTOCOL";
                glow = new Color32(100, 236, 160, 255);
                bright = new Color32(198, 255, 222, 255);
                dark = new Color32(32, 134, 78, 255);
                break;
            case MenuButtonType.Cikis:
                label = "ÇIKIŞ";
                glow = new Color32(255, 112, 56, 255);
                bright = new Color32(255, 194, 134, 255);
                dark = new Color32(174, 52, 28, 255);
                break;
            default:
                label = "AYARLAR";
                glow = new Color32(255, 184, 51, 255);
                bright = new Color32(255, 232, 132, 255);
                dark = new Color32(176, 108, 22, 255);
                break;
        }

        Sprite created = BuildButtonSprite("Buton_" + type + "_Sprite", label, glow, bright, dark);
        cachedButtons[type] = created;
        return created;
    }

    private static Sprite BuildButtonSprite(string spriteName, string label, Color32 accentGlow, Color32 accentBright, Color32 accentDark)
    {
        const int w = 134, h = 40;
        Color32[] px = new Color32[w * h];

        Color32 clear = new Color32(0, 0, 0, 0);
        Color32 outline = new Color32(9, 13, 18, 255);
        Color32 frameHi = new Color32(84, 98, 114, 255);
        Color32 frameMid = new Color32(52, 62, 74, 255);
        Color32 frameDark = new Color32(30, 38, 48, 255);
        Color32 bodyTop = new Color32(20, 28, 38, 255);
        Color32 bodyBot = new Color32(15, 22, 30, 255);
        Color32 innerShadow = new Color32(11, 16, 22, 255);

        Color32 textWhite = new Color32(238, 246, 252, 255);
        Color32 textShade = new Color32(170, 188, 204, 255);
        Color32 textDrop = new Color32(8, 12, 18, 255);

        void SetTop(int x, int ty, Color32 c)
        {
            if (x < 0 || x >= w || ty < 0 || ty >= h) return;
            px[(h - 1 - ty) * w + x] = c;
        }

        // 1) Dış yuvarlatılmış dikdörtgen gövde
        for (int ty = 0; ty < h; ty++)
        {
            for (int x = 0; x < w; x++)
            {
                bool cutCorner = (x <= 1 || x >= w - 2) && (ty <= 1 || ty >= h - 2);
                if (cutCorner) { SetTop(x, ty, clear); continue; }

                bool outerEdge = x == 0 || x == w - 1 || ty == 0 || ty == h - 1 ||
                                 ((x == 2 || x == w - 3) && (ty <= 1 || ty >= h - 2)) ||
                                 ((ty == 2 || ty == h - 3) && (x <= 1 || x >= w - 2));
                if (outerEdge) { SetTop(x, ty, outline); continue; }

                // Metalik çerçeve (3 px kalınlık)
                if (x <= 3 || x >= w - 4 || ty <= 3 || ty >= h - 4)
                {
                    if (ty == 1 || ty == 2) SetTop(x, ty, frameHi);
                    else if (ty == h - 2 || ty == h - 3) SetTop(x, ty, frameDark);
                    else SetTop(x, ty, frameMid);
                    continue;
                }

                // İç panel oluğu
                if (x == 4 || x == w - 5 || ty == 4 || ty == h - 5)
                {
                    SetTop(x, ty, outline);
                    continue;
                }

                // Koyu iç yüzey
                if (ty == 5) SetTop(x, ty, innerShadow);
                else SetTop(x, ty, ty < h / 2 ? bodyTop : bodyBot);
            }
        }

        // 2) 4 köşede küçük parlak perçin noktaları
        int[] rx = { 6, w - 8 };
        int[] ry = { 6, h - 8 };
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 2; j++)
            {
                SetTop(rx[i], ry[j], accentGlow);
                SetTop(rx[i] + 1, ry[j], accentGlow);
                SetTop(rx[i], ry[j] + 1, accentDark);
                SetTop(rx[i] + 1, ry[j] + 1, accentDark);
            }

        // 3) Sol ve sağda dikey ışıklı barlar
        int[] barX = { 9, w - 13 };
        for (int b = 0; b < 2; b++)
        {
            int bx = barX[b];
            for (int ty = 10; ty <= 29; ty++)
                for (int dx = 0; dx < 4; dx++)
                {
                    bool edge = dx == 0 || dx == 3 || ty == 10 || ty == 29;
                    if (edge) SetTop(bx + dx, ty, outline);
                    else if (ty <= 14) SetTop(bx + dx, ty, accentBright);
                    else if (ty >= 26) SetTop(bx + dx, ty, accentDark);
                    else SetTop(bx + dx, ty, accentGlow);
                }
        }

        // 4) Ortada keskin piksel-art yazı (AYARLAR ile birebir aynı 5x7 glif stili, 2x ölçek, gölgeli)
        string[][] glyphs = new string[label.Length][];
        for (int i = 0; i < label.Length; i++)
            glyphs[i] = GetGlyph(label[i]);

        const int scale = 2;
        const int gap = 2;
        int totalW = 0;
        for (int i = 0; i < glyphs.Length; i++)
            totalW += glyphs[i][0].Length * scale + (i > 0 ? gap : 0);

        // Gövde yüksekliği tüm butonlarda 7*scale = 14px hizalı; Ç/Ş alt çengeli 8. satırda oturur.
        int startX = (w - totalW) / 2;
        int startY = (h - 7 * scale) / 2;

        // Önce koyu düşme gölgesi
        int curX = startX;
        for (int g = 0; g < glyphs.Length; g++)
        {
            string[] rows = glyphs[g];
            int gw = rows[0].Length;
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < gw; c++)
                {
                    if (rows[r][c] != '#') continue;
                    for (int sy = 0; sy < scale; sy++)
                        for (int sx = 0; sx < scale; sx++)
                            SetTop(curX + c * scale + sx + 2, startY + r * scale + sy + 2, textDrop);
                }
            curX += gw * scale + gap;
        }

        // Sonra beyaz harf gövdesi (alt satır hafif metalik gölge)
        curX = startX;
        for (int g = 0; g < glyphs.Length; g++)
        {
            string[] rows = glyphs[g];
            int gw = rows[0].Length;
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < gw; c++)
                {
                    if (rows[r][c] != '#') continue;
                    Color32 col = r >= 5 ? textShade : textWhite;
                    for (int sy = 0; sy < scale; sy++)
                        for (int sx = 0; sx < scale; sx++)
                            SetTop(curX + c * scale + sx, startY + r * scale + sy, col);
                }
            curX += gw * scale + gap;
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = spriteName;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply(false);

        Sprite sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 40f, 0, SpriteMeshType.FullRect);
        sp.name = spriteName;
        return sp;
    }

    private static string[] GetGlyph(char ch)
    {
        switch (ch)
        {
            case 'A':
                return new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
            case 'Y':
                return new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." };
            case 'R':
                return new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" };
            case 'L':
                return new[] { "#...", "#...", "#...", "#...", "#...", "#...", "####" };
            case 'O':
                return new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
            case 'N':
                return new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" };
            case 'Ç':
                return new[] { ".###.", "#...#", "#....", "#....", "#....", "#...#", ".###.", "..#.." };
            case 'I':
                return new[] { "###", ".#.", ".#.", ".#.", ".#.", ".#.", "###" };
            case 'K':
                return new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" };
            case 'Ş':
                return new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####.", "..#.." };
            case 'P':
                return new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." };
            case 'T':
                return new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." };
            case 'C':
                return new[] { ".###.", "#...#", "#....", "#....", "#....", "#...#", ".###." };
            default:
                return new[] { "...", "...", "...", "...", "...", "...", "..." };
        }
    }
}
